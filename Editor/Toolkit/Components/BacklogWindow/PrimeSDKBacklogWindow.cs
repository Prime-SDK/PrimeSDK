using PrimeGames.SDK.Common;
using System;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {

    internal sealed class PrimeSDKBacklogWindow : EditorWindow {

        private const string DocumentationUrl = "https://prime-publisher.com/sdk/";

        private ReleaseNote[] releaseNotes = Array.Empty<ReleaseNote>();
        private Label statusLabel;
        private Label installedVersionLabel;
        private Label availableVersionLabel;
        private Button updateButton;
        private PackageInfo latestPackageInfo;
        private VisualElement layout;
        private float languageRatio;

        [MenuItem(Naming.PrimeSDK + "/Backlog")]
        public static void Open() {
            Open(null);
        }

        public static void Open(PackageInfo packageInfo) {
            PrimeSDKBacklogWindow window = GetWindow<PrimeSDKBacklogWindow>();
            window.titleContent = new GUIContent("PrimeSDK Backlog");
            window.latestPackageInfo = packageInfo;
            window.Show();
            window.RefreshState();
        }

        private void OnEnable() {
            ToolkitWindow.LayoutPreferencesChanged += ReloadLayoutPreferences;
            PrimeSDKBacklog localBacklog = PrimeSDKUpdateService.GetLocalBacklog();
            SetReleaseNotes(localBacklog);
            BuildView();
            RefreshState();
            RefreshBacklog(localBacklog);
        }

        private void OnDisable() => ToolkitWindow.LayoutPreferencesChanged -= ReloadLayoutPreferences;

        private void BuildView() {
            rootVisualElement.Clear();
            VisualTreeReference.LoadVisualTree("PrimeBacklogLayout").CloneTree(rootVisualElement);
            var view = rootVisualElement;
            layout = view.Q(className: "prime-backlog");
            layout.RegisterCallback<GeometryChangedEvent>(_ => ApplyBacklogLayout());

            installedVersionLabel = view.Q<Label>("Installed");
            availableVersionLabel = view.Q<Label>("Available");
            statusLabel = view.Q<Label>("Status");
            updateButton = view.Q<Button>("Update");
            updateButton.SetEnabled(false);
            updateButton.clicked += UpdatePrimeSDK;
            view.Q<Button>("Documentation").clicked += OpenDocumentation;
            view.Q<Button>("Copy").clicked += CopyBacklogText;
            view.Q<Button>("Close").clicked += Close;

            var notes = view.Q<ScrollView>("ReleaseNotes");
            notes.Q("Empty").style.display = releaseNotes.Length == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var template = VisualTreeReference.LoadVisualTree("PrimeBacklogRelease");
            var changeTemplate = VisualTreeReference.LoadVisualTree("PrimeBacklogChange");
            foreach (ReleaseNote releaseNote in releaseNotes) {
                var card = template.CloneTree();
                card.Q<Label>("Title").text = $"PrimeSDK {releaseNote.Version} | {releaseNote.Title}";
                AddChanges(card.Q("Russian"), releaseNote.RuChanges, changeTemplate);
                AddChanges(card.Q("English"), releaseNote.EnChanges, changeTemplate);
                var divider = card.Q("LanguageDivider");
                float startRatio = 0.5f;
                ToolkitWindow.BindHorizontalDivider(divider, () => startRatio = languageRatio, offset => {
                    languageRatio = Mathf.Clamp(startRatio + offset / Mathf.Max(1f, divider.parent.layout.width), 0.25f, 0.75f);
                    ApplyBacklogLayout();
                }, () => EditorPrefs.SetFloat(ToolkitWindow.LayoutKey("Backlog"), languageRatio));
                notes.Add(card);
            }
            ReloadLayoutPreferences();
        }

        private void ReloadLayoutPreferences() {
            languageRatio = EditorPrefs.GetFloat(ToolkitWindow.LayoutKey("Backlog"), 0.5f);
            minSize = ToolkitWindow.AdaptiveLayout ? new Vector2(340, 300) : new Vector2(760, 560);
            ApplyBacklogLayout();
        }

        private void ApplyBacklogLayout() {
            if (layout == null) return;
            bool adaptive = ToolkitWindow.AdaptiveLayout;
            bool compact = adaptive && layout.layout.width < 660;
            bool resizable = adaptive && !compact;
            layout.EnableInClassList("prime-backlog--compact", compact);
            layout.EnableInClassList("prime-backlog--resizable", resizable);
            layout.Query<VisualElement>("Russian").ForEach(column =>
                column.style.flexBasis = resizable ? new StyleLength(Length.Percent(languageRatio * 100f)) : new StyleLength(StyleKeyword.Null));
        }

        private static void AddChanges(VisualElement column, string[] changes, VisualTreeAsset template) {
            foreach (string change in changes) {
                var label = template.CloneTree().Q<Label>("Change");
                label.text = "- " + change;
                column.Add(label);
            }
        }

        private async void RefreshState() {
            if (statusLabel == null) {
                return;
            }
            installedVersionLabel.text = $"Installed: {PrimeSDK.Version}";
            statusLabel.text = "Checking for updates...";
            updateButton.SetEnabled(false);

            latestPackageInfo ??= await PrimeSDKUpdateService.GetLatestPackageInfo();
            string availableVersion = latestPackageInfo?.version ?? PrimeSDK.Version;
            int versionComparison = latestPackageInfo == null ? 0 : PrimeSDKUpdateService.CompareVersions(PrimeSDK.Version, availableVersion);
            bool updateAvailable = versionComparison < 0;

            availableVersionLabel.text = $"Available: {availableVersion}";
            updateButton.SetEnabled(updateAvailable);
            updateButton.text = updateAvailable ? "Обновить" : "Up to date";
            if (updateAvailable) {
                statusLabel.text = $"PrimeSDK {availableVersion} is available. Review the changes and update when ready.";
            }
            else if (versionComparison > 0) {
                statusLabel.text = "Installed PrimeSDK is newer than the public version currently available.";
            }
            else {
                statusLabel.text = "PrimeSDK is already updated to the latest available version.";
            }
        }

        private void CopyBacklogText() {
            EditorGUIUtility.systemCopyBuffer = BuildBacklogText();
            statusLabel.text = "Backlog text copied to clipboard.";
        }

        private void OpenDocumentation() {
            Application.OpenURL(DocumentationUrl);
        }

        private string BuildBacklogText() {
            System.Text.StringBuilder builder = new();
            builder.AppendLine("PrimeSDK Backlog");
            builder.AppendLine();
            foreach (ReleaseNote releaseNote in releaseNotes) {
                builder.AppendLine($"PrimeSDK {releaseNote.Version} | {releaseNote.Title}");
                builder.AppendLine("RU:");
                foreach (string change in releaseNote.RuChanges) {
                    builder.AppendLine($"- {change}");
                }
                builder.AppendLine("EN:");
                foreach (string change in releaseNote.EnChanges) {
                    builder.AppendLine($"- {change}");
                }
                builder.AppendLine();
            }
            return builder.ToString().TrimEnd();
        }

        private async void RefreshBacklog(PrimeSDKBacklog localBacklog) {
            PrimeSDKBacklog publishedBacklog = await PrimeSDKUpdateService.GetLatestBacklog();
            if (publishedBacklog?.Releases == null || publishedBacklog.Releases.Length == 0) {
                return;
            }
            if (!SetReleaseNotes(PrimeSDKUpdateService.MergeBacklogs(localBacklog, publishedBacklog))) {
                return;
            }
            BuildView();
            RefreshState();
        }

        private bool SetReleaseNotes(PrimeSDKBacklog backlog) {
            if (backlog?.Releases == null || backlog.Releases.Length == 0) {
                return false;
            }

            ReleaseNote[] remoteReleaseNotes = new ReleaseNote[backlog.Releases.Length];
            for (int i = 0; i < backlog.Releases.Length; i++) {
                PrimeSDKReleaseNoteInfo release = backlog.Releases[i];
                remoteReleaseNotes[i] = new ReleaseNote(
                    release.Version,
                    release.Title,
                    release.Ru ?? Array.Empty<string>(),
                    release.En ?? Array.Empty<string>()
                );
            }
            releaseNotes = remoteReleaseNotes;
            return true;
        }

        private async void UpdatePrimeSDK() {
            updateButton.SetEnabled(false);
            updateButton.text = "Обновление...";
            statusLabel.text = "Updating PrimeSDK through Unity Package Manager...";

            bool success = await PrimeSDKUpdateService.UpdatePrimeSDK(latestPackageInfo);
            statusLabel.text = success
                ? "Update request completed. Unity may reload assemblies to finish installation."
                : "Update failed. Check the Unity Console for details.";
            updateButton.text = "Обновить";
            await Task.Delay(200);
            RefreshState();
        }

        private readonly struct ReleaseNote {

            public ReleaseNote(string version, string title, string[] ruChanges, string[] enChanges) {
                Version = version;
                Title = title;
                RuChanges = ruChanges;
                EnChanges = enChanges;
            }

            public string Version { get; }
            public string Title { get; }
            public string[] RuChanges { get; }
            public string[] EnChanges { get; }

        }

    }

}
