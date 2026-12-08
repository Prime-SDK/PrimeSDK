using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace PrimeGames.SDK.Common {

    public static class AdsContinuePromptView {

        private const int SortingOrder = 32765;
        private static readonly Action EmptyAction = () => { };

        private static AdsContinuePromptBehaviour instance;
        private static bool brandingVisible = true;

        public static void ShowContinuePrompt(Action onContinue = null) {
            ShowContinuePrompt(LanguageType.English, onContinue);
        }

        public static void ShowContinuePrompt(LanguageType language, Action onContinue = null) {
            GetInstance().ShowContinuePrompt(language, onContinue ?? EmptyAction);
        }

        public static void SetBrandingVisible(bool value) {
            brandingVisible = value;
            if (instance != null) {
                instance.SetBrandingVisible(value);
            }
        }
        public static void ShowMessage(string message, Action onContinue = null) {
            GetInstance().ShowMessage(message, onContinue ?? EmptyAction);
        }
        public static void Clear() {
            if (instance == null) {
                return;
            }

            instance.Clear();
        }

        private static AdsContinuePromptBehaviour GetInstance() {
            if (instance != null) {
                return instance;
            }

            GameObject gameObject = new(nameof(AdsContinuePromptView));
            gameObject.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            instance = gameObject.AddComponent<AdsContinuePromptBehaviour>();
            instance.SetBrandingVisible(brandingVisible);
            return instance;
        }

        private class AdsContinuePromptBehaviour : MonoBehaviour {

            private static readonly Color BackgroundColor = new(0.0f, 0.0f, 0.0f, 0.78f);
            private static readonly Color PrimeTextColor = new(1.0f, 0.58f, 0.0f, 1.0f);

            private Action promptContinueAction = EmptyAction;
            private LanguageType language = LanguageType.English;
            private bool visible;
            private string customMessage;
            private bool brandingVisible = true;
            private bool cursorStateSaved;
            private bool previousCursorVisible;
            private CursorLockMode previousCursorLockMode;

            private UIDocument document;
            private PanelSettings panelSettings;
            private VisualElement overlayElement;
            private VisualElement contentElement;
            private Image playIconImage;
            private Label messageLabel;
            private Image watermarkImage;
            private Texture2D playIconTexture;
            private Texture2D watermarkTexture;

            public void SetBrandingVisible(bool value) {
                brandingVisible = value;
                if (watermarkImage != null) {
                    watermarkImage.style.display = brandingVisible ? DisplayStyle.Flex : DisplayStyle.None;
                }
            }
            public void ShowContinuePrompt(LanguageType language, Action onContinue) {
                if (visible && customMessage != null) Clear();
                this.language = language;
                customMessage = null;
                promptContinueAction = onContinue ?? EmptyAction;
                if (visible) RefreshLayout();
                SetVisible(true);
            }

            public void ShowMessage(string message, Action onContinue) {
                customMessage = message;
                promptContinueAction = onContinue ?? EmptyAction;
                if (visible) RefreshLayout();
                SetVisible(true);
            }

            public void Clear() {
                Action onDismiss = visible && customMessage != null ? promptContinueAction : null;
                SetVisible(false);
                onDismiss?.Invoke();
            }

            private void SetVisible(bool value) {
                if (visible == value) {
                    return;
                }

                visible = value;
                if (visible) {
                    EnsureUi();
                    RefreshLayout();
                    SaveCursorState();
                    Cursor.visible = true;
                    Cursor.lockState = CursorLockMode.None;
                    overlayElement.style.display = DisplayStyle.Flex;
                    return;
                }

                if (overlayElement != null) {
                    overlayElement.style.display = DisplayStyle.None;
                }
                promptContinueAction = EmptyAction;
                RestoreCursorState();
            }

            private void EnsureUi() {
                if (document != null) {
                    return;
                }

                GameObject documentPrefab = PrefabReference.Load("PrototypeDocument").Prefab;
                GameObject documentObject = Instantiate(documentPrefab);
                documentObject.name = nameof(AdsContinuePromptView);
                DontDestroyOnLoad(documentObject);

                document = documentObject.GetComponent<UIDocument>();
                if (document.panelSettings != null) {
                    panelSettings = Instantiate(document.panelSettings);
                    panelSettings.name = nameof(AdsContinuePromptView) + "PanelSettings";
                    panelSettings.sortingOrder = SortingOrder;
                    document.panelSettings = panelSettings;
                }
                document.sortingOrder = SortingOrder;
                document.rootVisualElement.Clear();
                document.rootVisualElement.pickingMode = PickingMode.Ignore;

                playIconTexture = CreatePlayIconTexture();
                watermarkTexture = Resources.Load<Texture2D>("PrimeSDK/prime_publishing_watermark");

                overlayElement = new VisualElement {
                    pickingMode = PickingMode.Position
                };
                overlayElement.style.position = Position.Absolute;
                overlayElement.style.left = 0;
                overlayElement.style.top = 0;
                overlayElement.style.right = 0;
                overlayElement.style.bottom = 0;
                overlayElement.style.display = DisplayStyle.None;
                overlayElement.style.flexDirection = FlexDirection.Column;
                overlayElement.style.alignItems = Align.Center;
                overlayElement.style.justifyContent = Justify.Center;
                overlayElement.style.backgroundColor = BackgroundColor;
                overlayElement.RegisterCallback<PointerDownEvent>(OnOverlayPointerDown);

                contentElement = new VisualElement {
                    pickingMode = PickingMode.Ignore
                };
                contentElement.style.width = Length.Percent(100.0f);
                contentElement.style.flexDirection = FlexDirection.Column;
                contentElement.style.alignItems = Align.Center;
                contentElement.style.justifyContent = Justify.Center;

                playIconImage = new Image {
                    image = playIconTexture,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };

                messageLabel = new Label {
                    pickingMode = PickingMode.Ignore
                };
                messageLabel.style.color = PrimeTextColor;
                messageLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                messageLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
                messageLabel.style.whiteSpace = WhiteSpace.Normal;

                watermarkImage = new Image {
                    image = watermarkTexture,
                    scaleMode = ScaleMode.ScaleToFit,
                    pickingMode = PickingMode.Ignore
                };
                watermarkImage.style.position = Position.Absolute;
                watermarkImage.style.left = 34.0f;
                watermarkImage.style.top = 28.0f;

                contentElement.Add(playIconImage);
                contentElement.Add(messageLabel);
                overlayElement.Add(contentElement);
                overlayElement.Add(watermarkImage);
                document.rootVisualElement.Add(overlayElement);
            }

            private void RefreshLayout() {
                float panelWidth = GetPanelSize(document.rootVisualElement.resolvedStyle.width, 600.0f);
                float panelHeight = GetPanelSize(document.rootVisualElement.resolvedStyle.height, 400.0f);

                float iconSize = Mathf.Min(176.0f, Mathf.Max(116.0f, panelHeight * 0.4f));
                float textWidth = Mathf.Max(240.0f, panelWidth - 64.0f);
                float textHeight = Mathf.Min(84.0f, panelHeight * 0.24f);
                float fontSize = Mathf.Max(13.0f, Mathf.Min(20.0f, panelWidth / 34.0f));
                float watermarkWidth = Mathf.Min(170.0f, panelWidth * 0.26f);
                float watermarkHeight = watermarkWidth * 67.0f / 240.0f;

                playIconImage.style.width = iconSize;
                playIconImage.style.height = iconSize;
                playIconImage.style.marginBottom = 14.0f;

                playIconImage.style.display = customMessage == null ? DisplayStyle.Flex : DisplayStyle.None;
                messageLabel.text = customMessage ?? GetMessage(language);
                messageLabel.style.width = textWidth;
                if (customMessage == null) messageLabel.style.height = textHeight;
                else messageLabel.style.height = StyleKeyword.Auto;
                messageLabel.style.fontSize = fontSize;

                watermarkImage.style.width = watermarkWidth;
                watermarkImage.style.height = watermarkHeight;
                watermarkImage.style.display = brandingVisible ? DisplayStyle.Flex : DisplayStyle.None;
            }

            private float GetPanelSize(float value, float fallback) {
                return float.IsNaN(value) || value <= 0.0f ? fallback : value;
            }

            private void OnOverlayPointerDown(PointerDownEvent pointerDownEvent) {
                Action onContinue = promptContinueAction;
                SetVisible(false);
                onContinue.Invoke();
                pointerDownEvent.StopPropagation();
            }

            private void SaveCursorState() {
                if (cursorStateSaved) {
                    return;
                }

                previousCursorVisible = Cursor.visible;
                previousCursorLockMode = Cursor.lockState;
                cursorStateSaved = true;
            }

            private void RestoreCursorState() {
                if (!cursorStateSaved) {
                    return;
                }

                Cursor.visible = previousCursorVisible;
                Cursor.lockState = previousCursorLockMode;
                cursorStateSaved = false;
            }

            private string GetMessage(LanguageType language) {
                return language switch {
                    LanguageType.Russian => "\u0427\u0442\u043e\u0431\u044b \u043f\u0440\u043e\u0434\u043e\u043b\u0436\u0438\u0442\u044c, \u043a\u043b\u0438\u043a\u043d\u0438 \u043f\u043e \u044d\u0442\u043e\u0439 \u043e\u0431\u043b\u0430\u0441\u0442\u0438.",
                    LanguageType.Japanese => "\u7d9a\u3051\u308b\u306b\u306f\u3053\u306e\u30a8\u30ea\u30a2\u3092\u30af\u30ea\u30c3\u30af\u3057\u3066\u304f\u3060\u3055\u3044\u3002",
                    LanguageType.Chinese => "\u70b9\u51fb\u6b64\u533a\u57df\u7ee7\u7eed\u3002",
                    LanguageType.Turkish => "Devam etmek i\u00e7in bu alana t\u0131kla.",
                    LanguageType.Hindi => "\u091c\u093e\u0930\u0940 \u0930\u0916\u0928\u0947 \u0915\u0947 \u0932\u093f\u090f \u0907\u0938 \u0915\u094d\u0937\u0947\u0924\u094d\u0930 \u092a\u0930 \u0915\u094d\u0932\u093f\u0915 \u0915\u0930\u0947\u0902\u0964",
                    LanguageType.Korean => "\uacc4\uc18d\ud558\ub824\uba74 \uc774 \uc601\uc5ed\uc744 \ud074\ub9ad\ud558\uc138\uc694.",
                    LanguageType.Portuguese => "Clique nesta \u00e1rea para continuar.",
                    LanguageType.Indonesian => "Klik area ini untuk melanjutkan.",
                    LanguageType.German => "Klicke auf diesen Bereich, um fortzufahren.",
                    LanguageType.Spanish => "Haz clic en esta \u00e1rea para continuar.",
                    LanguageType.Italian => "Fai clic su quest'area per continuare.",
                    LanguageType.Ukrainian => "\u0429\u043e\u0431 \u043f\u0440\u043e\u0434\u043e\u0432\u0436\u0438\u0442\u0438, \u043a\u043b\u0456\u043a\u043d\u0438 \u043f\u043e \u0446\u0456\u0439 \u043e\u0431\u043b\u0430\u0441\u0442\u0456.",
                    LanguageType.Polish => "Kliknij ten obszar, aby kontynuowa\u0107.",
                    LanguageType.French => "Clique sur cette zone pour continuer.",
                    LanguageType.Danish => "Klik p\u00e5 dette omr\u00e5de for at forts\u00e6tte.",
                    LanguageType.Czech => "Klikni na tuto oblast pro pokra\u010dov\u00e1n\u00ed.",
                    LanguageType.Afrikaans => "Klik op hierdie area om voort te gaan.",
                    LanguageType.Icelandic => "Smelltu \u00e1 \u00feetta sv\u00e6\u00f0i til a\u00f0 halda \u00e1fram.",
                    LanguageType.Norwegian => "Klikk p\u00e5 dette omr\u00e5det for \u00e5 fortsette.",
                    LanguageType.Swedish => "Klicka p\u00e5 det h\u00e4r omr\u00e5det f\u00f6r att forts\u00e4tta.",
                    LanguageType.Dutch => "Klik op dit gebied om door te gaan.",
                    LanguageType.Slovak => "Klikni na t\u00fato oblas\u0165 a pokra\u010duj.",
                    LanguageType.Thai => "\u0e04\u0e25\u0e34\u0e01\u0e1a\u0e23\u0e34\u0e40\u0e27\u0e13\u0e19\u0e35\u0e49\u0e40\u0e1e\u0e37\u0e48\u0e2d\u0e14\u0e33\u0e40\u0e19\u0e34\u0e19\u0e01\u0e32\u0e23\u0e15\u0e48\u0e2d",
                    LanguageType.Vietnamese => "Nh\u1ea5p v\u00e0o khu v\u1ef1c n\u00e0y \u0111\u1ec3 ti\u1ebfp t\u1ee5c.",
                    _ => "Click this area to continue."
                };
            }

            private Texture2D CreatePlayIconTexture() {
                const int width = 256;
                const int height = 256;
                Texture2D texture = new(width, height) {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Bilinear
                };

                ClearTexture(texture);
                DrawPlayShape(texture, 8.0f, -7.0f, true);
                DrawPlayShape(texture, 0.0f, 0.0f, false);

                texture.Apply();
                return texture;
            }

            private void ClearTexture(Texture2D texture) {
                for (int y = 0; y < texture.height; y++) {
                    for (int x = 0; x < texture.width; x++) {
                        texture.SetPixel(x, y, new Color(0.0f, 0.0f, 0.0f, 0.0f));
                    }
                }
            }

            private Color GetPrimeGradientColor(float t) {
                Color top = new(1.0f, 0.74f, 0.0f, 0.98f);
                Color middle = new(1.0f, 0.38f, 0.0f, 0.98f);
                Color bottom = new(1.0f, 0.12f, 0.05f, 0.98f);
                return t < 0.5f
                    ? Color.Lerp(top, middle, t * 2.0f)
                    : Color.Lerp(middle, bottom, (t - 0.5f) * 2.0f);
            }

            private void DrawPlayShape(Texture2D texture, float offsetX, float offsetY, bool shadow) {
                List<UnityEngine.Vector2> points = CreatePlayShapePoints(offsetX, offsetY);
                int minX = texture.width;
                int maxX = 0;
                int minY = texture.height;
                int maxY = 0;

                foreach (UnityEngine.Vector2 point in points) {
                    minX = Mathf.Min(minX, Mathf.FloorToInt(point.x));
                    maxX = Mathf.Max(maxX, Mathf.CeilToInt(point.x));
                    minY = Mathf.Min(minY, Mathf.FloorToInt(point.y));
                    maxY = Mathf.Max(maxY, Mathf.CeilToInt(point.y));
                }

                minX = Mathf.Clamp(minX, 0, texture.width - 1);
                maxX = Mathf.Clamp(maxX, 0, texture.width - 1);
                minY = Mathf.Clamp(minY, 0, texture.height - 1);
                maxY = Mathf.Clamp(maxY, 0, texture.height - 1);

                for (int y = minY; y <= maxY; y++) {
                    for (int x = minX; x <= maxX; x++) {
                        if (!IsInsidePolygon(x + 0.5f, y + 0.5f, points)) {
                            continue;
                        }

                        float t = Mathf.InverseLerp(minY, maxY, y);
                        Color color = shadow
                            ? new Color(0.0f, 0.0f, 0.0f, 0.3f)
                            : GetPrimeGradientColor(1.0f - t);
                        texture.SetPixel(x, y, color);
                    }
                }
            }

            private List<UnityEngine.Vector2> CreatePlayShapePoints(float offsetX, float offsetY) {
                List<UnityEngine.Vector2> points = new();
                points.Add(new UnityEngine.Vector2(92.0f + offsetX, 55.0f + offsetY));
                AddQuadratic(points, 70.0f + offsetX, 42.0f + offsetY, 70.0f + offsetX, 70.0f + offsetY);
                points.Add(new UnityEngine.Vector2(70.0f + offsetX, 186.0f + offsetY));
                AddQuadratic(points, 70.0f + offsetX, 214.0f + offsetY, 94.0f + offsetX, 199.0f + offsetY);
                points.Add(new UnityEngine.Vector2(198.0f + offsetX, 139.0f + offsetY));
                AddQuadratic(points, 218.0f + offsetX, 128.0f + offsetY, 198.0f + offsetX, 117.0f + offsetY);
                points.Add(new UnityEngine.Vector2(92.0f + offsetX, 55.0f + offsetY));
                return points;
            }

            private void AddQuadratic(List<UnityEngine.Vector2> points, float controlX, float controlY, float endX, float endY) {
                UnityEngine.Vector2 start = points[points.Count - 1];
                UnityEngine.Vector2 control = new(controlX, controlY);
                UnityEngine.Vector2 end = new(endX, endY);

                for (int index = 1; index <= 12; index++) {
                    float t = index / 12.0f;
                    float oneMinusT = 1.0f - t;
                    UnityEngine.Vector2 point = oneMinusT * oneMinusT * start
                        + 2.0f * oneMinusT * t * control
                        + t * t * end;
                    points.Add(point);
                }
            }

            private bool IsInsidePolygon(float px, float py, List<UnityEngine.Vector2> points) {
                bool inside = false;
                int previous = points.Count - 1;
                for (int current = 0; current < points.Count; current++) {
                    UnityEngine.Vector2 currentPoint = points[current];
                    UnityEngine.Vector2 previousPoint = points[previous];
                    bool intersects = currentPoint.y > py != previousPoint.y > py
                        && px < (previousPoint.x - currentPoint.x) * (py - currentPoint.y) / (previousPoint.y - currentPoint.y) + currentPoint.x;
                    if (intersects) {
                        inside = !inside;
                    }
                    previous = current;
                }
                return inside;
            }

            private void OnDisable() {
                Clear();
            }

            private void OnDestroy() {
                Clear();
            }

        }

    }

}


