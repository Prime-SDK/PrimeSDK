using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using PrimeGames.SDK.Common;
using PrimeGames.SDK.SourceGenerator;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PrimeGames.SDK.Editor {
    internal sealed class YouTubePlayablesBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport {
        public int callbackOrder => 900;
        private const string SdkUrl = "https://www.youtube.com/game_api/v1";
        internal static bool UsesYouTubeConfiguration() => PreferencesEditor.CreateEditor().GetBuildConfigurationName() == "PrimeYouTubeConfiguration";
        private static bool UsesPrimeWeb() {
            var reader = PreferencesEditor.CreateEditor();
            var configuration = ExternalMapping.CreateConfigurationInstance(reader.GetBuildConfigurationName());
            return configuration?.BootstrapProviderName == "PrimeWebBootstrap";
        }
        internal static bool IsYouTubeForced() {
            if (UsesYouTubeConfiguration()) return true;
            var reader = PreferencesEditor.CreateEditor();
            var configuration = ExternalMapping.CreateConfigurationInstance(reader.GetBuildConfigurationName());
            if (configuration?.BootstrapProviderName != "PrimeWebBootstrap") return false;
            var frameworkType = configuration.PropertyGroups.FirstOrDefault(type => type.Name == "Framework_PropertyGroup");
            if (frameworkType == null) return false;
            object framework = Read(reader, frameworkType);
            string forced = (string)frameworkType.GetField("forcePlatformType").GetValue(framework);
            return string.Equals((forced ?? "").Replace(" ", ""), "YouTubePlayables", StringComparison.OrdinalIgnoreCase);
        }
        private static object Read(PreferencesReader reader, Type type) {
            if (!reader.IsOverrideModuleEnabled("PrimeWebConfiguration", type.Name)) return Activator.CreateInstance(type);
            string json = reader.GetPreferenceGroup("PrimeWebConfiguration").GetString(type.Name, "{}");
            return JsonUtility.FromJson(json, type) ?? Activator.CreateInstance(type);
        }
        public void OnPreprocessBuild(BuildReport report) {
            if (report.summary.platform == BuildTarget.WebGL) YouTubePlayablesBuildSettings.Apply();
        }
        public void OnPostprocessBuild(BuildReport report) {
            if (report.summary.platform != BuildTarget.WebGL || !UsesPrimeWeb()) return;
            string root = Path.GetFullPath(report.summary.outputPath);
            string index = Path.Combine(root, "index.html");
            if (!File.Exists(index)) throw new BuildFailedException("YouTube Playables requires index.html in the build output.");
            string bootstrapPath = Path.Combine(PackageFiles.RelativePackageDatabasePath, "Editor/YouTubePlayables/youtube-playables-bootstrap.js.txt").NormalizePath();
            TextAsset bootstrap = AssetDatabase.LoadAssetAtPath<TextAsset>(bootstrapPath);
            if (bootstrap == null) throw new BuildFailedException("YouTube Playables early bootstrap asset is missing.");
            string loaderPath = Path.Combine(PackageFiles.RelativePackageDatabasePath, "Editor/YouTubePlayables/youtube-playables-loader.js.txt").NormalizePath();
            TextAsset loader = AssetDatabase.LoadAssetAtPath<TextAsset>(loaderPath);
            if (loader == null) throw new BuildFailedException("YouTube Playables automatic loader asset is missing.");
            string html = File.ReadAllText(index);
            if (IsYouTubeForced()) foreach (Match reference in Regex.Matches(html, "\\b(?:src|href)\\s*=\\s*[\"'](?<url>[^\"']+)[\"']", RegexOptions.IgnoreCase)) {
                string url = reference.Groups["url"].Value;
                if (url == SdkUrl || url == SdkUrl + "/") continue;
                if (url.StartsWith("/", StringComparison.Ordinal) || url.StartsWith("http:", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https:", StringComparison.OrdinalIgnoreCase))
                    throw new BuildFailedException("YouTube Playables requires bundled resources and relative paths. Remove the absolute or external HTML reference: " + url);
            }
            html = Regex.Replace(html, "<script\\b[^>]*\\bsrc\\s*=\\s*[\"']https://www\\.youtube\\.com/game_api/v[01]/?[\"'][^>]*>\\s*</script\\s*>", "", RegexOptions.IgnoreCase);
            html = Regex.Replace(html, "<script\\b[^>]*\\bsrc\\s*=\\s*[\"'](?:\\./)?prime-youtube-bootstrap\\.js[\"'][^>]*>\\s*</script\\s*>", "", RegexOptions.IgnoreCase);
            html = Regex.Replace(html, "<script\\b[^>]*\\bsrc\\s*=\\s*[\"'](?:\\./)?prime-youtube-loader\\.js[\"'][^>]*>\\s*</script\\s*>", "", RegexOptions.IgnoreCase);
            var head = Regex.Match(html, "<head\\b[^>]*>", RegexOptions.IgnoreCase);
            var firstScript = Regex.Match(html, "<script\\b", RegexOptions.IgnoreCase);
            if (!head.Success || firstScript.Success && firstScript.Index < head.Index)
                throw new BuildFailedException("YouTube Playables could not prepare this HTML: it must have a head element before game scripts.");
            html = Regex.Replace(html, "\\s+data-prime-youtube(?=\\s|>)", "", RegexOptions.IgnoreCase);
            head = Regex.Match(html, "<head\\b[^>]*>", RegexOptions.IgnoreCase);
            html = html.Insert(head.Index + head.Length, EntryScripts(UsesYouTubeConfiguration(), IsYouTubeForced()));
            html = Regex.Replace(html, "(?:var|let|const)\\s+(?<variable>[a-zA-Z_$][a-zA-Z0-9_$]*)\\s*=\\s*document\\.createElement\\(\\s*[\"']script[\"']\\s*\\)\\s*;", match => match.Value + "\n" + match.Groups["variable"].Value + ".nonce = document.querySelector('script[nonce]')?.nonce || '';", RegexOptions.IgnoreCase);
            File.WriteAllText(Path.Combine(root, "prime-youtube-bootstrap.js"), bootstrap.text, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(root, "prime-youtube-loader.js"), loader.text, new UTF8Encoding(false));
            File.WriteAllText(index, html, new UTF8Encoding(false));
            if (IsYouTubeForced()) ReportBundle(root);
        }
        internal static string EntryScripts(bool directSdk, bool forced) => directSdk
            ? "\n<script src=\"" + SdkUrl + "\"></script>\n<script src=\"prime-youtube-bootstrap.js\" data-force-youtube=\"true\"></script>\n"
            : "\n<script src=\"prime-youtube-loader.js\"" + (forced ? " data-force-youtube=\"true\"" : "") + "></script>\n";
        private static void ReportBundle(string root) {
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(path => new FileInfo(path)).ToArray();
            var issues = new List<string>();
            foreach (var file in files.Where(file => file.Length >= 30L * 1024 * 1024))
                issues.Add($"{file.FullName.Substring(root.Length + 1)}: {file.Length / 1048576d:F2} MiB (limit: less than 30 MiB)");
            long total = files.Sum(file => file.Length);
            long initialEstimate = files.Where(file => new[] { ".html", ".js", ".css", ".wasm", ".data" }.Contains(file.Extension.ToLowerInvariant())).Sum(file => file.Length);
            if (initialEstimate >= 30L * 1024 * 1024)
                issues.Add($"Uncompressed HTML/JS/CSS/WASM/DATA estimate: {initialEstimate / 1048576d:F2} MiB. Measure the actual compressed initial download in YouTube; it must be less than 30 MiB.");
            if (total >= 250L * 1024 * 1024) issues.Add($"Total bundle: {total / 1048576d:F2} MiB (limit: less than 250 MiB)");
            if (files.Length > 8000) issues.Add($"File count: {files.Length} (limit: 8000)");
            foreach (var file in files.Where(file => !Regex.IsMatch(file.Name, "^[a-zA-Z0-9_.-]+$")))
                issues.Add("Unsupported file name: " + file.Name);
            if (issues.Count == 0) return;
            string message = string.Join("\n", issues.Take(25));
            if (issues.Count > 25) message += $"\nAnd {issues.Count - 25} more issues. See the Console.";
            Debug.LogWarning("YouTube Playables bundle warnings:\n" + string.Join("\n", issues));
            if (!Application.isBatchMode) PrimeEditorDialog.ShowNoticeLater("YouTube Playables — предупреждение", message + "\n\nСборка завершена. Исправьте ограничения перед публикацией.");
        }
    }
}
