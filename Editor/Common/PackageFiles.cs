using PrimeGames.SDK.Common;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {

    internal static class PackageFiles {

        public static readonly string AbsoluteResourcesPath = GetAbsoluteResourcesPath();
        public static readonly string RelativeResourcesPath = GetRelativeResourcesPath();
        public static readonly string RelativePackageDatabasePath = GetRelativePackageDatabasePath();
        private static readonly Dictionary<string, Texture2D> platformTextureCache = new();

        private static string GetAbsoluteResourcesPath() {
            return Path.Combine(Application.dataPath, Naming.Resources, Naming.PrimeSDK).NormalizePath();
        }

        private static string GetRelativeResourcesPath() {
            return Path.Combine(Naming.Assets, Naming.Resources, Naming.PrimeSDK).NormalizePath();
        }

        private static string GetRelativePackageDatabasePath() {
            return Path.Combine(Naming.Packages, Naming.PackageName).NormalizePath();
        }

        public static Texture2D FindTextureAsset(string name) {
            if (string.IsNullOrEmpty(name)) return null;
            string texturePath = Path.Combine(RelativePackageDatabasePath, Naming.Editor, Naming.Toolkit, "Textures", $"{name}.png").NormalizePath();
            Texture2D exactTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (exactTexture != null) return exactTexture;
            string[] searchPaths = new string[] { RelativePackageDatabasePath };
            string[] guids = AssetDatabase.FindAssets($"t:Texture2D {name}", searchPaths);
            foreach (string guid in guids) {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.Equals(Path.GetFileNameWithoutExtension(assetPath), name, System.StringComparison.OrdinalIgnoreCase)) continue;
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (texture != null) {
                    return texture;
                }
            }
            return null;
        }

        public static Texture2D FindPlatformTextureAsset(string name) {
            if (string.IsNullOrEmpty(name)) return null;
            string assetPath = Path.Combine(RelativePackageDatabasePath, Naming.Editor, Naming.Toolkit, "Textures", "Platform", $"{name}.png").NormalizePath();
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (texture != null) return texture;
            if (platformTextureCache.TryGetValue(name, out texture) && texture != null) return texture;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            string filePath = Path.Combine(package?.resolvedPath ?? RelativePackageDatabasePath,
                Naming.Editor, Naming.Toolkit, "Textures", "Platform", $"{name}.png");
            if (File.Exists(filePath)) {
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) {
                    name = name,
                    hideFlags = HideFlags.HideAndDontSave
                };
                if (ImageConversion.LoadImage(texture, File.ReadAllBytes(filePath))) {
                    platformTextureCache[name] = texture;
                    return texture;
                }
                Object.DestroyImmediate(texture);
            }
            return FindTextureAsset(name);
        }

        public static VisualTreeAsset[] FindVisualTreeAssets() {
            string[] searchPaths = new string[] { Path.Combine(RelativePackageDatabasePath, "Runtime").NormalizePath() };
            string[] guids = AssetDatabase.FindAssets("t:VisualTreeAsset", searchPaths);
            HashSet<VisualTreeAsset> visualTreeAssets = new();
            foreach (string guid in guids) {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                VisualTreeAsset visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(assetPath);
                if (visualTreeAsset != null) {
                    visualTreeAssets.Add(visualTreeAsset);
                }
            }
            return visualTreeAssets.ToArray();
        }

        public static GameObject[] FindPrefabs() {
            string[] searchPaths = new string[] { RelativePackageDatabasePath };
            string[] guids = AssetDatabase.FindAssets("t:Prefab", searchPaths);
            HashSet<GameObject> prefabs = new();
            foreach (string guid in guids) {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab != null) {
                    prefabs.Add(prefab);
                }
            }
            return prefabs.ToArray();
        }

    }

}
