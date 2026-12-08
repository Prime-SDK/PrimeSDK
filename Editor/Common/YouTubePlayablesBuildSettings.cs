using System;
using UnityEditor;
using UnityEngine;

namespace PrimeGames.SDK.Editor {
    [InitializeOnLoad]
    internal static class YouTubePlayablesBuildSettings {
        private const string SavedKey = "YouTubePlayables.SavedWebGLSettings";
        [Serializable]
        private sealed class WebGLSettings {
            public WebGLCompressionFormat compression;
            public bool fallback;
            public bool caching;
            public bool hashes;
        }
        static YouTubePlayablesBuildSettings() {
            EditorApplication.delayCall += Apply;
            ToolkitWindow.OnConfigurationChanged += Apply;
        }
        internal static void Apply() {
            string saved = PackageTools.GetPrefsString(SavedKey, "");
            if (YouTubePlayablesBuildProcessor.UsesYouTubeConfiguration()) {
                if (string.IsNullOrEmpty(saved)) PackageTools.SetPrefsString(SavedKey, JsonUtility.ToJson(new WebGLSettings {
                    compression = PlayerSettings.WebGL.compressionFormat,
                    fallback = PlayerSettings.WebGL.decompressionFallback,
                    caching = PlayerSettings.WebGL.dataCaching,
                    hashes = PlayerSettings.WebGL.nameFilesAsHashes
                }));
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.WebGL.dataCaching = false;
                PlayerSettings.WebGL.nameFilesAsHashes = true;
            } else if (!string.IsNullOrEmpty(saved)) {
                var previous = JsonUtility.FromJson<WebGLSettings>(saved);
                PlayerSettings.WebGL.compressionFormat = previous.compression;
                PlayerSettings.WebGL.decompressionFallback = previous.fallback;
                PlayerSettings.WebGL.dataCaching = previous.caching;
                PlayerSettings.WebGL.nameFilesAsHashes = previous.hashes;
                PackageTools.SetPrefsString(SavedKey, "");
            }
        }
    }
}
