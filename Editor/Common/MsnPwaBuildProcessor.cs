using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PrimeGames.SDK.Editor {
    internal sealed class MsnPwaBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport {
        public int callbackOrder => 1000;
        internal static object Field(object settings, string name) => settings.GetType().GetField(name)?.GetValue(settings);
        internal static void SetField(object settings, string name, object value) => settings.GetType().GetField(name).SetValue(settings, value);

        private static object ReadGroup(PreferencesReader reader, Type type) {
            const string configuration = "PrimeWebConfiguration";
            if (reader.IsOverrideModuleEnabled(configuration, type.Name)) {
                string json = reader.GetPreferenceGroup(configuration).GetString(type.Name, "{}");
                return JsonUtility.FromJson(json, type) ?? Activator.CreateInstance(type);
            }
            return Activator.CreateInstance(type);
        }
        private static object GetMsnSettings(BuildReport report) {
            if (report.summary.platform != BuildTarget.WebGL) return null;
            if (YouTubePlayablesBuildProcessor.IsYouTubeForced()) return null;
            PreferencesReader reader = PreferencesEditor.CreateEditor();
            Configuration config = ExternalMapping.CreateConfigurationInstance(reader.GetBuildConfigurationName());
            if (config?.BootstrapProviderName != "PrimeWebBootstrap") return null;
            Type msnType = config.PropertyGroups.FirstOrDefault(type => type.Name == "MSN_PropertyGroup");
            Type frameworkType = config.PropertyGroups.FirstOrDefault(type => type.Name == "Framework_PropertyGroup");
            if (msnType == null || frameworkType == null) return null;
            object msn = ReadGroup(reader, msnType);
            string force = (string)Field(ReadGroup(reader, frameworkType), "forcePlatformType");
            if (!string.IsNullOrWhiteSpace(force) && !string.Equals(force, "MSN", StringComparison.OrdinalIgnoreCase)) return null;
            return string.Equals(force, "MSN", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace((string)Field(msn, "gameId")) ? msn : null;
        }
        internal static Texture2D GetIcon(object settings) {
            string path = AssetDatabase.GUIDToAssetPath((string)Field(settings, "gameIconGuid"));
            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (icon == null) icon = PlayerSettings.GetIconsForTargetGroup(BuildTargetGroup.Unknown).FirstOrDefault(value => value != null);
            return icon;
        }
        private static void Validate(object settings) {
            Texture2D icon = GetIcon(settings);
            if (icon == null || icon.width < 192 || icon.height < 192)
                throw new BuildFailedException("MSN requires a Game Icon of at least 192 x 192 pixels. Assign it in the MSN settings or Player Settings.");
            if (icon.width != icon.height) throw new BuildFailedException("MSN Game Icon must be square.");
            Compose(settings, PlayerSettings.productName, "prime-msn-icon.png", icon.width);
        }
        public void OnPreprocessBuild(BuildReport report) {
            object settings = GetMsnSettings(report); if (settings != null) Validate(settings);
        }
        public void OnPostprocessBuild(BuildReport report) {
            object settings = GetMsnSettings(report); if (settings == null) return;
            Validate(settings);
            string output = Path.GetFullPath(report.summary.outputPath);
            if (!Directory.Exists(output)) throw new BuildFailedException("MSN WebGL output directory is missing.");
            Texture2D icon = GetIcon(settings);
            string json = Compose(settings, PlayerSettings.productName, "prime-msn-icon.png", icon.width);
            RenderTexture target = RenderTexture.GetTemporary(icon.width, icon.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            try {
                Graphics.Blit(icon, target); RenderTexture.active = target;
                copy = new Texture2D(icon.width, icon.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, icon.width, icon.height), 0, 0); copy.Apply();
                File.WriteAllBytes(Path.Combine(output, "prime-msn-icon.png"), copy.EncodeToPNG());
            } finally {
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
            }
            File.WriteAllText(Path.Combine(output, "manifest.webmanifest"), json, new UTF8Encoding(false));
            string indexPath = Path.Combine(output, "index.html");
            string html = File.ReadAllText(indexPath);
            File.WriteAllText(indexPath, LinkManifest(html), new UTF8Encoding(false));
            Debug.Log("PrimeSDK MSN: manifest.webmanifest and game icon generated.");
        }
        internal static string LinkManifest(string html) {
            html = Regex.Replace(html, @"<link\b[^>]*>[ \t]*(?:\r?\n)?", match => {
                Match rel = Regex.Match(match.Value, @"\brel\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)'|(?<value>[^\s>]+))", RegexOptions.IgnoreCase);
                return rel.Success && Regex.IsMatch(rel.Groups["value"].Value, @"(?:^|\s)manifest(?:\s|$)", RegexOptions.IgnoreCase) ? "" : match.Value;
            }, RegexOptions.IgnoreCase);
            var head = new Regex("</head\\s*>", RegexOptions.IgnoreCase);
            if (!head.IsMatch(html)) throw new BuildFailedException("WebGL index.html has no closing head element.");
            return head.Replace(html, "<link rel=\"manifest\" href=\"manifest.webmanifest\">\n</head>", 1);
        }
        internal static string Compose(object settings, string gameName, string iconPath, int iconSize) {
            var manifest = MsnManifestJson.ParseObject((string)Field(settings, "manifestOverrides") ?? "{}");
            Default(manifest, "name", gameName); Default(manifest, "short_name", gameName);
            Default(manifest, "start_url", "index.html"); Default(manifest, "scope", "./"); Default(manifest, "display", "fullscreen");
            Default(manifest, "background_color", "#000000"); Default(manifest, "theme_color", "#000000");
            var icons = manifest.TryGetValue("icons", out object iconValue) && iconValue is List<object> list ? list : new List<object>();
            icons.RemoveAll(item => item is Dictionary<string, object> map && map.TryGetValue("src", out object src) && Equals(src, iconPath));
            icons.Insert(0, new Dictionary<string, object> { { "src", iconPath }, { "sizes", $"{iconSize}x{iconSize}" }, { "type", "image/png" }, { "purpose", "any" } });
            manifest["icons"] = icons;
            if (!manifest.TryGetValue("_msstart", out object extension)) extension = new Dictionary<string, object>();
            var msn = extension as Dictionary<string, object> ?? throw new FormatException("_msstart must be an object.");
            if (!msn.TryGetValue("leaderboards", out object boardValue)) boardValue = new Dictionary<string, object>();
            var boards = boardValue as Dictionary<string, object> ?? throw new FormatException("_msstart.leaderboards must be an object.");
            int mode = Convert.ToInt32(Field(settings, "leaderboardMode"));
            int decimals = Convert.ToInt32(Field(settings, "leaderboardDecimalPlaces"));
            if (decimals < 0) throw new FormatException("Leaderboard Decimal Places cannot be negative.");
            var board = boards.TryGetValue("default", out object defaultValue) && defaultValue is Dictionary<string, object> existing ? existing : new Dictionary<string, object>();
            board["enabled"] = mode != 0;
            board["score_type"] = mode == 2 ? "Duration" : "Numeric";
            board["score_order_by"] = Field(settings, "leaderboardSortOrder").ToString();
            board["score_decimal_places"] = mode == 1 ? decimals : 0;
            boards["default"] = board; msn["leaderboards"] = boards; manifest["_msstart"] = msn;
            return MsnManifestJson.Serialize(manifest);
        }
        private static void Default(Dictionary<string, object> manifest, string key, string value) { if (!manifest.ContainsKey(key)) manifest[key] = value; }
    }
}
