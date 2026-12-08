using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

class RuntimeChecks {
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static void Check(bool value, string name) { if (!value) throw new Exception(name); }
    static void Set(object value, string field, object data) { value.GetType().GetField(field, Fields).SetValue(value, data); }
    static object Call(object value, string method, params object[] args) => value.GetType().GetMethod(method, Fields).Invoke(value, args);
    static int Main(string[] args) {
        try {
            AssemblyLoadContext.Default.Resolving += (context, name) => {
                foreach (var folder in new[] { args[0], Path.Combine(args[1], "Managed/UnityEngine"), Path.Combine(args[1], "Managed"), args[2] }) {
                    string file = Path.Combine(folder, name.Name + ".dll");
                    if (File.Exists(file)) return context.LoadFromAssemblyPath(Path.GetFullPath(file));
                }
                return null;
            };
            var integration = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(args[0], "PrimeGames.SDK.Viverse.dll")));
            var sdk = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(args[0], "PrimeGames.SDK.dll")));
            var mapping = sdk.GetType("PrimeGames.SDK.SourceGenerator.Mapping", true);
            var configurations = (IDictionary)mapping.GetField("Configurations").GetValue(null);
            Check(!configurations.Contains("ViverseConfiguration"), "Viverse must not be a separate configuration");
            var web = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(args[0], "PrimeGames.SDK.PrimeWeb.dll")));
            var webConfiguration = Activator.CreateInstance(web.GetType("PrimeGames.SDK.PrimeWeb.PrimeWebConfiguration", true));
            var groups = (Type[])webConfiguration.GetType().GetProperty("PropertyGroups").GetValue(webConfiguration);
            Check(Array.Exists(groups, type => type.Name == "Viverse_PropertyGroup"), "Viverse tab must belong to PrimeWeb");
            var providers = (IDictionary)mapping.GetField("ProviderToInterface").GetValue(null);
            foreach (string provider in new[] { "ViverseAds", "ViverseData", "ViversePlayerAccount", "ViverseAchievements", "ViverseGameplayReporter", "ViversePayments" }) {
                var type = integration.GetType("PrimeGames.SDK.Viverse." + provider, true);
                Check(!providers.Contains(type), "Viverse implementation must not appear in provider selectors: " + provider);
                var contract = type.GetInterface("I" + provider.Substring("Viverse".Length));
                var selector = webConfiguration.GetType().GetMethod("GetViverseProvider");
                Check((Type)selector.Invoke(null, new object[] { contract, "PrimeWeb" + contract.Name.Substring(1) }) == type, "standard and overridden PrimeWeb module must route to Viverse");
                Check(selector.Invoke(null, new object[] { contract, "CustomProvider" }) == null, "explicit custom provider must remain selected");
            }
            var selectorMethod = webConfiguration.GetType().GetMethod("GetViverseProvider");
            var platformInfo = web.GetType("PrimeGames.SDK.PrimeWeb.PrimeWebPlatformInfo", true);
            var platformContract = platformInfo.GetInterface("IPlatformInfo");
            Check((Type)selectorMethod.Invoke(null, new object[] { platformContract, "PrimeWebPlatformInfo" }) == platformInfo, "Viverse must use the common PrimeWebPlatformInfo");
            Check((Type)selectorMethod.Invoke(null, new object[] { platformContract, "ViversePlatformInfo" }) == platformInfo, "legacy platform selection must resolve to PrimeWebPlatformInfo");
            Check(integration.GetType("PrimeGames.SDK.Viverse.ViversePlatformInfo") == null, "separate ViversePlatformInfo must be removed");
            var adsAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(Path.Combine(args[0], "Viverse.Ads.dll")));
            var adsType = integration.GetType("PrimeGames.SDK.Viverse.ViverseAds");
            var requestType = adsType.GetNestedType("Request", BindingFlags.NonPublic);
            var formatType = adsAssembly.GetType("ViverseAdSDK.FullscreenAdFormat");
            var handleType = adsAssembly.GetType("ViverseAdSDK.FullscreenAdHandle");
            int opened = 0, closed = 0; bool rewarded = false;
            var ads = RuntimeHelpers.GetUninitializedObject(adsType);
            Set(ads, "finishedIds", new HashSet<string>());
            object Request(string id, string format) {
                var request = Activator.CreateInstance(requestType, true);
                Set(request, "Id", id); Set(request, "Format", Enum.Parse(formatType, format));
                Set(request, "Rewarded", format.StartsWith("Reward"));
                Set(request, "Open", (Action)(() => opened++));
                Set(request, "Close", (Action<bool>)(result => { closed++; rewarded = result; }));
                Set(ads, "active", request);
                return request;
            }
            object Handle(string id, string format) {
                var handle = Activator.CreateInstance(handleType);
                handleType.GetField("RequestId").SetValue(handle, id);
                handleType.GetField("Format").SetValue(handle, Enum.Parse(formatType, format));
                return handle;
            }
            var first = Request("one", "RewardVideo"); var h = Handle("one", "RewardVideo");
            Call(ads, "OnStart", h); Call(ads, "OnStart", h);
            Call(ads, "OnReward", h, 1f, "coin"); Call(ads, "OnReward", h, 1f, "coin");
            Check(closed == 0, "reward event must not close a playing ad");
            Call(ads, "OnEnd", h, true); Call(ads, "OnEnd", h, true);
            Check(opened == 1 && closed == 1 && rewarded, "deduplicate open/reward/end; preserve platform grant on skip");
            Request("free", "RewardVideo"); var free = Handle("free", "RewardVideo");
            Call(ads, "OnReward", free, 1f, "free"); Call(ads, "OnEnd", free, false);
            Check(opened == 1 && closed == 2 && rewarded, "AD FREE grants without break start");
            var second = Request(null, "RewardVideo");
            Check(!(bool)Call(ads, "Match", h), "late event from finished request cannot claim a new request");
            Set(second, "Id", "skipped"); var skipped = Handle("skipped", "RewardVideo");
            Call(ads, "OnEnd", skipped, false);
            Check(closed == 3 && !rewarded, "end without reward is not a successful rewarded ad");
            var third = Request("granted", "RewardVideo"); var granted = Handle("granted", "RewardVideo");
            Call(ads, "OnReward", granted, 1f, "coin"); Call(ads, "Finish", third, false);
            Check(closed == 4 && rewarded, "later playback failure cannot revoke a platform grant");
            var dataType = integration.GetType("PrimeGames.SDK.Viverse.ViverseData");
            var validate = dataType.GetMethod("Validate", BindingFlags.NonPublic | BindingFlags.Static);
            validate.Invoke(null, new object[] { "{}" });
            validate.Invoke(null, new object[] { "{\"boolValues\":[],\"intValues\":[],\"floatValues\":[],\"stringValues\":[]}" });
            bool rejected = false;
            try { validate.Invoke(null, new object[] { "{\"level\":10}" }); } catch (TargetInvocationException) { rejected = true; }
            Check(rejected, "unknown legacy schema must not be silently replaced");
            validate.Invoke(null, new object[] { "{\"intValues\":[{\"key\":\"score\",\"value\":42}]}" });
            foreach (string invalid in new[] {
                "{} trailing", "{\"intValues\":[{\"key\":\"score\",\"value\":1.5}]}",
                "{\"boolValues\":[{\"key\":\"flag\",\"value\":1}]}",
                "{\"stringValues\":[{\"key\":\"a\",\"value\":\"x\"},{\"key\":\"a\",\"value\":\"y\"}]}"
            }) {
                rejected = false;
                try { validate.Invoke(null, new object[] { invalid }); } catch (TargetInvocationException) { rejected = true; }
                Check(rejected, "malformed or incorrectly typed save must be rejected");
            }
            dataType.GetProperty("LegacySaveConverter").SetValue(null, (Func<string, string>)(_ => null));
            rejected = false;
            try { dataType.GetMethod("ConvertLegacy", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { "{}" }); }
            catch (TargetInvocationException) { rejected = true; }
            Check(rejected, "empty conversion must not replace legacy data");
            var paymentType = integration.GetType("PrimeGames.SDK.Viverse.ViversePayments", true);
            var payment = RuntimeHelpers.GetUninitializedObject(paymentType);
            Check(Call(payment, "GetProductDataImpl", "starter_pack") == null, "unsupported catalog must return the existing unavailable default without throwing");
            int purchased = 0, purchaseErrors = 0;
            Call(payment, "PurchaseImpl", "starter_pack", (Action)(() => purchased++), (Action)(() => purchaseErrors++));
            Check(purchased == 0 && purchaseErrors == 1, "unavailable purchase must fail exactly once and never grant");
            Console.WriteLine("Viverse runtime checks passed: request identity, duplicate events, AD FREE, reward retention and save validation.");
            return 0;
        } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}
