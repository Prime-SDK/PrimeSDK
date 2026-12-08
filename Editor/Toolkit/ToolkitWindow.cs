using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor
{

    internal class ToolkitWindow : EditorWindow
    {

        private const string NavigationElementName = "navigation";
        private const string InspectorElementName = "inspector";
        private const string ViewportElementName = "viewport";

        private const string WaitOverlay = "WaitOverlay";

        internal static Action OnConfigurationChanged;

        [MenuItem(Naming.PrimeSDK + "/Open Toolkit")]
        public static void Open()
        {
            ToolkitWindow window = GetWindow<ToolkitWindow>();
            window.titleContent.text = $"{Naming.PrimeSDK}";
            window.titleContent.image = null;
            window.ApplyMinimumSize();
        }

        private Label PrimeSDKInfo => rootVisualElement.Q<Label>("PrimeSDKInfo");
        private Label DebugInfo => rootVisualElement.Q<Label>("DebugInfo");
        private VisualElement UpdatesAvailable => rootVisualElement.Q<VisualElement>("UpdatesAvailable");

        private IEventAggregator eventAggregator;

        private void OnEnable()
        {
            eventAggregator = new EventAggregator();

            rootVisualElement.Clear();
            VisualTreeReference.LoadVisualTree("ToolkitWindowBase").CloneTree(rootVisualElement);
            UpdatesAvailable.RegisterCallback<ClickEvent>(OpenBacklogFromFooter);

            OnConfigurationChanged += UpdateDebugInfo;
            UpdateDebugInfo();

            InitializeToolkitWaitOverlay();
            InitializeToolkitNavigation();
            InitializeToolkitInspector();
            InitializeToolkitViewport();
            InitializeAdaptiveLayout();
            RestoreNavigationState();
        }

        private void UpdateDebugInfo()
        {
            BuildTarget buildTarget = EditorUserBuildSettings.activeBuildTarget;
            string unityVersion = Application.unityVersion;
            string systemInfo = SystemInfo.operatingSystem;
            PreferencesEditor preferencesEditor = PreferencesEditor.CreateEditor();
            string configurationName = preferencesEditor.GetBuildConfigurationName();
            if (string.IsNullOrEmpty(configurationName))
            {
                configurationName = "Missing preferences";
            }
            UpdatesAvailable.parent.RemoveFromClassList("prime-footer-has-update");
            PrimeSDKInfo.text = $"{nameof(PrimeSDK)} {PrimeSDK.Version}";
            DebugInfo.text = $"| {buildTarget} | {configurationName} | Unity {unityVersion} | {systemInfo}";
            RefreshUpdatesAvailability();
        }

        private async void RefreshUpdatesAvailability()
        {
            PackageInfo packageInfo = await PrimeSDKUpdateService.GetLatestPackageInfo();
            if (packageInfo == null || UpdatesAvailable == null) {
                return;
            }
            bool updateAvailable = PrimeSDKUpdateService.IsUpdateAvailable(PrimeSDK.Version, packageInfo.version);
            UpdatesAvailable.parent.EnableInClassList("prime-footer-has-update", updateAvailable);
            UpdatesAvailable.tooltip = updateAvailable ? $"PrimeSDK {packageInfo.version} is available" : string.Empty;
        }

        private void OpenBacklogFromFooter(ClickEvent clickEvent)
        {
            PrimeSDKBacklogWindow.Open();
        }

        private void OnDisable()
        {
            OnConfigurationChanged -= UpdateDebugInfo;
            EditorEventListener.OnCompilationStarted -= ShowWaitOverlay;
            EditorEventListener.OnCompilationFinished -= HideWaitOverlay;
            eventAggregator.Dispose();
        }

        private VisualElement waitOverlay;
        private void InitializeToolkitWaitOverlay()
        {
            waitOverlay = rootVisualElement.Q<VisualElement>(WaitOverlay);
            EditorEventListener.OnCompilationStarted += ShowWaitOverlay;
            EditorEventListener.OnCompilationFinished += HideWaitOverlay;
        }

        private void ShowWaitOverlay()
        {
            waitOverlay.AddToClassList("prime-wait-overlay-visible");
        }

        private void HideWaitOverlay()
        {
            waitOverlay.RemoveFromClassList("prime-wait-overlay-visible");
        }

        #region Navigation

        private enum NavigationItem
        {
            Configurations,
            PackageManager,
            BuildOptimizer,
            SDKAnalyzer,
            APIAnalyzer,
            SDKSettings
        }

        private static NavigationItem CurrentNavigationItem
        {
            get
            {
                string itemName = CurrentNavigationItemName;
                if (Enum.TryParse(itemName, out NavigationItem parsedItem)) {
                    return parsedItem;
                }
                int itemId = EditorPrefs.GetInt($"{PackageTools.ProjectId}.{nameof(CurrentNavigationItem)}", 0);
                int minItemId = 0;
                int maxItemId = Enum.GetNames(typeof(NavigationItem)).Length - 1;
                return (NavigationItem)Mathf.Clamp(itemId, minItemId, maxItemId);
            }
            set {
                EditorPrefs.SetInt($"{PackageTools.ProjectId}.{nameof(CurrentNavigationItem)}", (int)value);
                CurrentNavigationItemName = value.ToString();
            }
        }

        private static string CurrentNavigationItemName {
            get => EditorPrefs.GetString($"{PackageTools.ProjectId}.{nameof(CurrentNavigationItemName)}", nameof(NavigationItem.Configurations));
            set => EditorPrefs.SetString($"{PackageTools.ProjectId}.{nameof(CurrentNavigationItemName)}", value);
        }

        private NavigationList toolkitNavigation;

        private void InitializeToolkitNavigation()
        {
            toolkitNavigation = rootVisualElement.Q<NavigationList>("NavigationList");
        }

        private void RestoreNavigationState()
        {
            toolkitNavigation.Clear();
            List<string> navigationItemNames = GetNavigationItemNames();
            for (int x = 0; x < navigationItemNames.Count; x++)
            {
                string navigationItemName = navigationItemNames[x];
                toolkitNavigation.RegisterItem(navigationItemName, GetNavigationIcon(navigationItemName), OnNavigationItemClick);
                toolkitNavigation.Q(navigationItemName).tooltip = navigationItemName.InsertSpacing();
            }
            string navigationItem = CurrentNavigationItemName;
            if (navigationItemNames.Contains(navigationItem) == false) {
                navigationItem = CurrentNavigationItem.ToString();
            }
            toolkitNavigation.HighlightItem(navigationItem);
            ShowViewport(navigationItem);
        }

        private static List<string> GetNavigationItemNames() {
            List<string> navigationItemNames = Enum.GetNames(typeof(NavigationItem)).ToList();
            navigationItemNames.AddRange(ToolkitExtensions.AvailableNavigationExtensions.Select(extension => extension.NavigationItemName));
            return navigationItemNames;
        }

        private static Texture2D GetNavigationIcon(string navigationItemName)
        {
            if (navigationItemName == nameof(NavigationItem.BuildOptimizer))
            {
                return EditorGUIUtility.IconContent("d_PreMatCube").image as Texture2D;
            }
            if (navigationItemName == nameof(NavigationItem.SDKAnalyzer))
            {
                return EditorGUIUtility.IconContent("d_Search Icon").image as Texture2D;
            }
            if (navigationItemName == nameof(NavigationItem.APIAnalyzer))
            {
                return EditorGUIUtility.IconContent("d_cs Script Icon").image as Texture2D;
            }
            IToolkitExtension extension = ToolkitExtensions.GetNavigationExtension(navigationItemName);
            if (extension != null)
            {
                return EditorGUIUtility.IconContent(extension.NavigationIconName).image as Texture2D;
            }

            string iconName = navigationItemName switch
            {
                nameof(NavigationItem.Configurations) => "d_Settings",
                nameof(NavigationItem.PackageManager) => "d_Package Manager",
                _ => "d_Settings"
            };
            return EditorGUIUtility.IconContent(iconName).image as Texture2D;
        }

        private void OnNavigationItemClick(ClickEvent clickEvent)
        {
            VisualElement element = (VisualElement)clickEvent.currentTarget;
            string elementName = element.name;
            toolkitNavigation.HighlightItem(elementName);
            CurrentNavigationItemName = elementName;
            if (Enum.TryParse(elementName, out NavigationItem navigationItem)) {
                CurrentNavigationItem = navigationItem;
            }
            ShowViewport(elementName);
        }

        private void ShowViewport(string itemName) {
            if (Enum.TryParse(itemName, out NavigationItem navigationItem)) {
                ShowViewport(navigationItem);
                return;
            }
            IToolkitExtension extension = ToolkitExtensions.GetNavigationExtension(itemName);
            SetInspectorVisible(extension?.HideInspector != true);
            ResetInspector();
            toolkitInspector.HeaderText = itemName;
            ResetViewport();
            if (extension != null) {
                ShowExtensionView(extension);
            }
        }

        private void ShowViewport(NavigationItem item)
        {
            SetInspectorVisible(item != NavigationItem.SDKSettings);
            ResetInspector();
            toolkitInspector.HeaderText = item.ToReadableString();
            ResetViewport();
            switch (item)
            {
                case NavigationItem.Configurations:
                {
                    ShowConfigurations();
                    break;
                }
                case NavigationItem.PackageManager:
                {
                    ShowPackageManager();
                    break;
                }
                case NavigationItem.BuildOptimizer:
                {
                    ShowBuildOptimizer();
                    break;
                }
                case NavigationItem.SDKAnalyzer:
                {
                    ShowSDKAnalyzer();
                    break;
                }
                case NavigationItem.APIAnalyzer:
                {
                    ShowAPIAnalyzer();
                    break;
                }
                case NavigationItem.SDKSettings:
                    ShowSdkSettings();
                    break;
            }
        }

        #endregion

        #region Toolkit Inspector

        private Inspector toolkitInspector;
        private VisualElement toolkitInspectorElement;

        private void InitializeToolkitInspector()
        {
            toolkitInspectorElement = rootVisualElement.Q<VisualElement>(InspectorElementName);
            toolkitInspector = toolkitInspectorElement.Q<Inspector>("ToolkitInspector");
            toolkitInspector.Clear();
        }

        private void ResetInspector()
        {
            toolkitInspector.Clear();
            toolkitInspector.FooterVisible = false;
            toolkitInspector.FooterContainer.Clear();
        }

        private void SetInspectorVisible(bool visible)
        {
            if (toolkitInspectorElement == null) { return; }
            inspectorAvailable = visible;
            inspectorOverlayOpen = false;
            ApplyAdaptiveLayout();
        }

        #endregion

        #region Toolkit Viewport

        private VisualElement toolkitViewport;

        private void InitializeToolkitViewport()
        {
            toolkitViewport = rootVisualElement.Q<VisualElement>(ViewportElementName);
            toolkitViewport.Clear();
        }

        private void ResetViewport()
        {
            toolkitViewport.Clear();
        }

        #endregion

        #region Configurations

        private ConfigurationsView configurationsView;
        private ConfigurationInspector configurationInspector;

        private void ShowConfigurations()
        {
            configurationInspector ??= new ConfigurationInspector();
            configurationsView ??= new ConfigurationsView(configurationInspector);
            toolkitViewport.Add(configurationsView);
            toolkitInspector.Add(configurationInspector);
        }

        #endregion

        #region Package Manager

        private PackageManagerView packageManagerView;
        private PackageManagerInspector packageManagerInspector;

        private void ShowPackageManager()
        {
            packageManagerInspector ??= new PackageManagerInspector();
            packageManagerView ??= new PackageManagerView(packageManagerInspector);
            toolkitViewport.Add(packageManagerView);
            toolkitInspector.Add(packageManagerInspector);
        }

        #endregion

        #region Build Automation

        private BuildOptimizerView buildOptimizerView;
        private BuildAutomationView buildOptimizerSettingsView;
        private SDKAnalyzerView sdkAnalyzerView;
        private SDKAnalyzerInspector sdkAnalyzerInspector;
        private APIAnalyzerView apiAnalyzerView;
        private readonly Dictionary<string, VisualElement> extensionViews = new();

        private void ShowBuildOptimizer()
        {
            buildOptimizerView ??= new BuildOptimizerView();
            buildOptimizerSettingsView ??= new BuildAutomationView(showBuildActions: false);
            toolkitViewport.Add(buildOptimizerView);
            toolkitInspector.Add(buildOptimizerSettingsView);
        }

        private void ShowSDKAnalyzer()
        {
            sdkAnalyzerInspector ??= new SDKAnalyzerInspector();
            sdkAnalyzerView ??= new SDKAnalyzerView(sdkAnalyzerInspector);
            toolkitViewport.Add(sdkAnalyzerView);
            toolkitInspector.Add(sdkAnalyzerInspector);
        }

        private void ShowAPIAnalyzer()
        {
            apiAnalyzerView ??= new APIAnalyzerView();
            toolkitViewport.Add(apiAnalyzerView);
        }

        private const float DefaultNavigationWidth = 260;
        private const float DefaultInspectorWidth = 390;
        private const float CompactNavigationWidth = 52;
        private const float MinimumContentWidth = 320;
        private const float MinimumInspectorWidth = 250;
        private const float DividerWidth = 5;
        private VisualElement layoutBody;
        private VisualElement navigationPane;
        private VisualElement navigationDivider;
        private VisualElement inspectorDivider;
        private Button inspectorToggle;
        private bool inspectorAvailable;
        private bool inspectorOverlayOpen;
        private float navigationWidth;
        private float inspectorWidth;
        internal static event Action LayoutPreferencesChanged;
        internal static string LayoutKey(string setting) => $"{PackageTools.ProjectId}.PrimeSDK.Layout.{setting}";
        internal static bool AdaptiveLayout => EditorPrefs.GetBool(LayoutKey("Enabled"), true);

        private void ApplyMinimumSize() => minSize = AdaptiveLayout ? new Vector2(420, 320) : new Vector2(1200, 600);

        private void InitializeAdaptiveLayout()
        {
            ApplyMinimumSize();
            layoutBody = rootVisualElement.Q("body");
            navigationPane = rootVisualElement.Q(NavigationElementName);
            navigationDivider = rootVisualElement.Q("NavigationDivider");
            inspectorDivider = rootVisualElement.Q("InspectorDivider");
            inspectorToggle = rootVisualElement.Q<Button>("InspectorToggle");
            navigationWidth = EditorPrefs.GetFloat(LayoutKey("Navigation"), DefaultNavigationWidth);
            inspectorWidth = EditorPrefs.GetFloat(LayoutKey("Inspector"), DefaultInspectorWidth);
            inspectorToggle.clicked += () => {
                inspectorOverlayOpen = !inspectorOverlayOpen;
                ApplyAdaptiveLayout();
            };
            layoutBody.RegisterCallback<GeometryChangedEvent>(_ => ApplyAdaptiveLayout());
            toolkitViewport.RegisterCallback<GeometryChangedEvent>(evt =>
                toolkitViewport.EnableInClassList("prime-narrow-content", AdaptiveLayout && evt.newRect.width < 570));
            RegisterDivider(navigationDivider, true);
            RegisterDivider(inspectorDivider, false);
        }

        private void RegisterDivider(VisualElement divider, bool navigation)
        {
            float startWidth = 0;
            BindHorizontalDivider(divider, () => {
                startWidth = (navigation ? navigationPane : toolkitInspectorElement).resolvedStyle.width;
            }, offset => {
                if (navigation) {
                    float remaining = layoutBody.layout.width - MinimumContentWidth - DividerWidth;
                    if (inspectorAvailable && inspectorDivider.resolvedStyle.display == DisplayStyle.Flex)
                        remaining -= toolkitInspectorElement.resolvedStyle.width + DividerWidth;
                    navigationWidth = Mathf.Clamp(startWidth + offset, 140, Mathf.Max(140, remaining));
                }
                else {
                    float remaining = layoutBody.layout.width - navigationPane.resolvedStyle.width - MinimumContentWidth - 2 * DividerWidth;
                    inspectorWidth = Mathf.Clamp(startWidth - offset, MinimumInspectorWidth, Mathf.Max(MinimumInspectorWidth, remaining));
                }
                ApplyAdaptiveLayout();
            }, () => EditorPrefs.SetFloat(LayoutKey(navigation ? "Navigation" : "Inspector"), navigation ? navigationWidth : inspectorWidth));
        }

        internal static void BindHorizontalDivider(VisualElement divider, Action begin, Action<float> drag, Action end)
        {
            int pointer = -1;
            float startX = 0;
            divider.RegisterCallback<PointerDownEvent>(evt => {
                if (evt.button != 0 || pointer >= 0) return;
                pointer = evt.pointerId;
                startX = evt.position.x;
                begin();
                divider.CapturePointer(pointer);
                divider.AddToClassList("prime-divider--dragging");
                evt.StopPropagation();
            });
            divider.RegisterCallback<PointerMoveEvent>(evt => {
                if (evt.pointerId == pointer) drag(evt.position.x - startX);
            });
            divider.RegisterCallback<PointerUpEvent>(evt => {
                if (evt.pointerId == pointer) divider.ReleasePointer(pointer);
            });
            divider.RegisterCallback<PointerCaptureOutEvent>(_ => {
                pointer = -1;
                divider.RemoveFromClassList("prime-divider--dragging");
                end();
            });
        }

        private void ApplyAdaptiveLayout()
        {
            if (layoutBody == null) return;
            bool adaptive = AdaptiveLayout;
            float width = layoutBody.layout.width;
            if (float.IsNaN(width)) return;
            bool compact = adaptive && width < 900;
            float left = compact ? CompactNavigationWidth : Mathf.Clamp(navigationWidth, 140, Mathf.Max(140, width - MinimumContentWidth - 2 * DividerWidth - (inspectorAvailable ? MinimumInspectorWidth : 0)));
            bool overlay = adaptive && inspectorAvailable && width - left < MinimumInspectorWidth + MinimumContentWidth + 2 * DividerWidth;
            float right = overlay ? Mathf.Min(inspectorWidth, width - left) :
                Mathf.Clamp(inspectorWidth, MinimumInspectorWidth, Mathf.Max(MinimumInspectorWidth, width - left - MinimumContentWidth - 2 * DividerWidth));
            navigationPane.style.width = adaptive ? left : DefaultNavigationWidth;
            navigationPane.EnableInClassList("prime-compact-navigation", compact);
            navigationDivider.EnableInClassList("prime-panel-control-visible", adaptive && !compact);
            inspectorDivider.EnableInClassList("prime-panel-control-visible", adaptive && inspectorAvailable && !overlay);
            inspectorToggle.EnableInClassList("prime-panel-control-visible", overlay);
            toolkitInspectorElement.EnableInClassList("prime-overlay-inspector", overlay);
            toolkitInspectorElement.EnableInClassList("prime-narrow-inspector", adaptive && right < 350);
            toolkitInspectorElement.style.width = adaptive ? right : DefaultInspectorWidth;
            toolkitInspectorElement.EnableInClassList("prime-inspector-hidden", !inspectorAvailable || (overlay && !inspectorOverlayOpen));
            toolkitViewport.EnableInClassList("prime-narrow-content", adaptive && toolkitViewport.layout.width < 570);
        }

        private void ShowSdkSettings()
        {
            VisualTreeReference.LoadVisualTree("PrimeSDKSettings").CloneTree(toolkitViewport);
            var toggle = toolkitViewport.Q<Toggle>("AdaptiveLayout");
            toggle.SetValueWithoutNotify(AdaptiveLayout);
            toggle.RegisterValueChangedCallback(evt => {
                EditorPrefs.SetBool(LayoutKey("Enabled"), evt.newValue);
                inspectorOverlayOpen = false;
                ApplyMinimumSize();
                ApplyAdaptiveLayout();
                LayoutPreferencesChanged?.Invoke();
            });
            toolkitViewport.Q<Button>("ResetLayout").clicked += () => {
                EditorPrefs.DeleteKey(LayoutKey("Navigation"));
                EditorPrefs.DeleteKey(LayoutKey("Inspector"));
                EditorPrefs.DeleteKey(LayoutKey("Backlog"));
                navigationWidth = DefaultNavigationWidth;
                inspectorWidth = DefaultInspectorWidth;
                inspectorOverlayOpen = false;
                ApplyAdaptiveLayout();
                LayoutPreferencesChanged?.Invoke();
            };
        }

        private void ShowExtensionView(IToolkitExtension extension)
        {
            if (extensionViews.TryGetValue(extension.NavigationItemName, out VisualElement view) == false) {
                view = CreateExtensionView(extension);
                extensionViews[extension.NavigationItemName] = view;
            }
            toolkitViewport.Add(view);
        }

        private static VisualElement CreateExtensionView(IToolkitExtension extension)
        {
            Type viewType = FindType(extension.ViewTypeName);
            if (viewType == null) {
                return CreateViewError($"{extension.NavigationItemName} editor view was not found.");
            }
            if (Activator.CreateInstance(viewType, true) is VisualElement view) {
                view.style.flexGrow = 1.0f;
                return view;
            }
            return CreateViewError($"{extension.NavigationItemName} editor view is not a VisualElement.");
        }

        private static VisualElement CreateViewError(string message)
        {
            var view = VisualTreeReference.LoadVisualTree("PrimeToolkitViewError").CloneTree();
            view.Q<Label>("Message").text = message;
            return view;
        }

        private static Type FindType(string typeName)
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies()) {
                Type type = assembly.GetType(typeName);
                if (type != null) {
                    return type;
                }
            }
            return null;
        }

        #endregion

    }

}



