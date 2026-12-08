using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PrimeGames.SDK.Common;
using UnityEngine;
using ViverseSDK;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.Viverse {
    [UnityEngine.Scripting.Preserve]
    public sealed class ViverseData : CommonData {
        private static ViverseData instance;
        private readonly ViverseContext context;
        private readonly SemaphoreSlim gate = new(1, 1);
        private readonly Task initialization;
        private string account = "";
        private string accountToken = "";
        private string pending;
        private bool cloudReadSucceeded;
        private bool retrying;
        public static Func<string, string> LegacySaveConverter { get; set; }
        private string LocalKey => $"PrimeSDK.Viverse.{context.Settings.appId}.{(account == "" ? "guest" : account)}.{ContainerName}";
        [UnityEngine.Scripting.Preserve]
        public ViverseData(PreferencesReader preferences, IEventDispatcher dispatcher) : base(dispatcher) {
            instance = this;
            context = ViverseContext.Get(preferences);
            initialization = Initialize();
            context.AccountChanged = ReloadAsync;
        }

        private async Task Initialize() {
            await context.AuthReady;
            await Load();
        }

        private async Task Load() {
            await gate.WaitAsync();
            try {
                string guest = account == "" ? PlayerPrefs.GetString(LocalKey, "") : "";
                account = context.AccountId;
                accountToken = context.Token;
                cloudReadSucceeded = false;
                string local = PlayerPrefs.GetString(LocalKey, "");
                string json = local;
                if (account != "") {
                    try {
                        var result = await ViverseContext.Within(context.Cloud.GetPlayerData(ContainerName, accountToken), "Viverse save read");
                        if (!result.success) throw new InvalidOperationException(result.error);
                        bool empty = string.IsNullOrEmpty(result.data) || result.data == "null";
                        json = empty ? local : result.data;
                        if (empty) {
                            var legacy = await ViverseContext.Within(context.Cloud.GetPlayerData("GameData", accountToken), "Viverse legacy save read");
                            if (!legacy.success) throw new InvalidOperationException(legacy.error);
                            if (!string.IsNullOrEmpty(legacy.data) && legacy.data != "null") {
                                PlayerPrefs.SetString(LocalKey + ".legacy", legacy.data);
                                if (LegacySaveConverter == null) throw new InvalidOperationException("Legacy GameData needs ViverseData.LegacySaveConverter; cloud writes are blocked");
                                json = ConvertLegacy(legacy.data);
                            } else if (string.IsNullOrEmpty(json)) json = guest;
                        }
                        Validate(json);
                        cloudReadSucceeded = true;
                    }
                    catch (Exception error) { Logger.CreateWarning("Viverse save read", error.Message); json = local; }
                }
                if (string.IsNullOrEmpty(json)) json = "{}";
                try {
                    if (json == "{}" && LegacySaveConverter != null && PlayerPrefs.HasKey("GameData_MO"))
                        json = ConvertLegacy(PlayerPrefs.GetString("GameData_MO"));
                    Validate(json);
                    ParseContainers(json);
                    PlayerPrefs.SetString(LocalKey, json);
                    PlayerPrefs.Save();
                    if (cloudReadSucceeded) Save();
                }
                catch (Exception error) { Logger.CreateWarning("Viverse save cache", error.Message); ParseContainers("{}"); cloudReadSucceeded = false; }
            }
            finally { gate.Release(); }
        }

        private static string ConvertLegacy(string source) {
            string converted = LegacySaveConverter(source);
            if (string.IsNullOrWhiteSpace(converted) || converted == "null") throw new FormatException("Legacy converter returned an empty save");
            Validate(converted);
            return converted;
        }

        private static void Validate(string json) {
            if (string.IsNullOrEmpty(json) || json == "null") return;
            var value = ViverseJson.ParseObject(json);
            foreach (var entry in value) {
                if (entry.Key != "boolValues" && entry.Key != "intValues" && entry.Key != "floatValues" && entry.Key != "stringValues")
                    throw new InvalidOperationException("Save requires a legacy migration converter");
                if (entry.Value is not List<object> pairs) throw new FormatException("Invalid save container");
                var keys = new HashSet<string>();
                foreach (var pair in pairs) {
                    if (pair is not Dictionary<string, object> fields || fields.Count != 2 ||
                        !fields.TryGetValue("key", out var key) || key is not string name || !keys.Add(name) ||
                        !fields.TryGetValue("value", out var item)) throw new FormatException("Invalid or duplicate save key");
                    if (entry.Key == "boolValues" && item is not bool) throw new FormatException("Invalid saved boolean");
                    if (entry.Key == "stringValues" && item != null && item is not string) throw new FormatException("Invalid saved string");
                    if (entry.Key == "intValues" || entry.Key == "floatValues") {
                        if (item is not double number || double.IsNaN(number) || double.IsInfinity(number)) throw new FormatException("Invalid saved number");
                        if (entry.Key == "intValues" && (number != Math.Truncate(number) || number < int.MinValue || number > int.MaxValue))
                            throw new FormatException("Saved integer is outside range");
                        if (entry.Key == "floatValues" && (number < -float.MaxValue || number > float.MaxValue))
                            throw new FormatException("Saved float is outside range");
                    }
                }
            }
        }

        protected override void ReadJson(Action<string> callback) {
            callback(JsonUtility.ToJson(ConvertDictionariesToContainer()));
        }

        protected override void WriteJson(string json) {
            pending = json;
            PlayerPrefs.SetString(LocalKey, json);
            PlayerPrefs.Save();
            if (!retrying) _ = RetryWrites();
        }

        private async Task RetryWrites() {
            retrying = true;
            try {
                while (pending != null) {
                    try { await Flush(); }
                    catch (Exception error) {
                        Logger.CreateWarning("Viverse save pending", error.Message);
                        await Task.Delay(30000);
                    }
                    if (account != "" && !cloudReadSucceeded) break;
                }
            }
            finally { retrying = false; }
        }

        private async Task Flush() {
            await gate.WaitAsync();
            try {
                string json = pending;
                if (json == null) return;
                if (account != "") {
                    if (!cloudReadSucceeded) throw new InvalidOperationException("Cloud was not loaded; refusing to overwrite it");
                    var result = await context.Cloud.SetPlayerData(ContainerName, json, accountToken);
                    if (!result.success) throw new InvalidOperationException(result.error);
                }
                if (pending == json) pending = null;
            }
            finally { gate.Release(); }
        }

        public static async Task CheckpointAsync() {
            if (instance == null) return;
            await instance.initialization;
            instance.WriteJson(JsonUtility.ToJson(instance.ConvertDictionariesToContainer()));
            while (instance.pending != null) await instance.Flush();
        }

        public static async Task ReloadAsync() {
            if (instance == null) return;
            await instance.initialization;
            if (instance.account == instance.context.AccountId) return;
            await CheckpointAsync();
            await instance.Load();
        }
    }
}
