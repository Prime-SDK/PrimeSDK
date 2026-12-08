using PrimeGames.SDK.Common;
using UnityEngine;
using Logger = PrimeGames.SDK.Common.Logger;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PrimeGames.SDK {

    internal sealed class PrimeSDKWaitingHandler : MonoBehaviour {

        private const string LogoResourcePath = "PrimeSDK/prime_logo_horizontal_alpha";
        private const int TargetSceneBuildIndex = 1;
        private bool sceneLoadRequested;
        private Image logoElement;
        private Texture2D logoTexture;

        private void Awake() {
            CreateView();
            PrimeSDK.WaitForProviders(LoadTargetScene);
        }

        private void LoadTargetScene() {
            if (sceneLoadRequested) {
                return;
            }
            if (SceneManager.sceneCountInBuildSettings <= TargetSceneBuildIndex) {
                Logger.CreateError(nameof(PrimeSDKWaitingHandler), "Target scene with build index", TargetSceneBuildIndex, "was not found");
                return;
            }

            sceneLoadRequested = true;
            SceneManager.LoadScene(TargetSceneBuildIndex, LoadSceneMode.Single);
        }

        private void CreateView() {
            GameObject documentObject = new(nameof(PrimeSDKWaitingHandler));
            documentObject.transform.SetParent(transform, false);

            UIDocument document = documentObject.AddComponent<UIDocument>();
            PanelSettings panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = "PrimeSDKWaitingScenePanelSettings";
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.sortingOrder = short.MaxValue;
            document.panelSettings = panelSettings;

            VisualElement root = document.rootVisualElement;
            root.name = "PrimeSDKWaitingSceneRoot";
            root.style.position = Position.Absolute;
            root.style.left = 0;
            root.style.right = 0;
            root.style.top = 0;
            root.style.bottom = 0;
            root.style.backgroundColor = Color.black;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;

            logoTexture = Resources.Load<Texture2D>(LogoResourcePath);
            if (logoTexture == null) {
                Logger.CreateWarning(nameof(PrimeSDKWaitingHandler), LogoResourcePath, "not found");
                return;
            }

            logoElement = new Image {
                name = "PrimeSDKWaitingSceneLogo",
                image = logoTexture,
                scaleMode = ScaleMode.ScaleToFit
            };
            logoElement.style.width = Length.Percent(70);
            logoElement.style.maxWidth = 900;
            logoElement.style.maxHeight = 260;
            logoElement.style.flexShrink = 0;
            root.Add(logoElement);
            root.RegisterCallback<GeometryChangedEvent>(_ => UpdateLogoSize(root));
            UpdateLogoSize(root);
        }

        private void UpdateLogoSize(VisualElement root) {
            if (logoElement == null || logoTexture == null) {
                return;
            }

            float availableWidth = Mathf.Max(1.0f, root.resolvedStyle.width * 0.7f);
            float availableHeight = Mathf.Max(1.0f, root.resolvedStyle.height * 0.35f);
            float aspect = logoTexture.width / (float)logoTexture.height;
            float width = Mathf.Min(availableWidth, 900.0f);
            float height = width / aspect;
            if (height > availableHeight) {
                height = availableHeight;
                width = height * aspect;
            }

            logoElement.style.width = width;
            logoElement.style.height = height;
        }

    }

}



