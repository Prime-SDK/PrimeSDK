using PrimeGames.SDK.Common;
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {

    public class SettingsFoldout : VisualElement {

        public new class UxmlFactory : UxmlFactory<SettingsFoldout, UxmlTraits> { }

        private const string CONTENT_CONTAINER_NAME = "foldout-content";
        private const string VIEW_BUTTON_NAME = "foldout-view-button";
        private const string TOGGLE_NAME = "foldout-override-toggle";
        private const string LABEL_NAME = "foldout-label";
        private const string ICON_NAME = "foldout-icon";
        private const string STATUS_LABEL_NAME = "foldout-status";
        private const string CollapsedClass = "foldout-collapsed";

        public SettingsFoldout() : this(false, null, false) { }

        public SettingsFoldout(bool overrideValue, Action<bool> overrideSetter, bool contentVisible) {
            VisualTreeAsset settingsFoldoutTree = VisualTreeReference.LoadVisualTree(nameof(OverrideFoldout));
            settingsFoldoutTree.CloneTree(this);

            this.overrideSetter = overrideSetter;
            ContentVisible = contentVisible;
            OverrideValue = overrideValue;

            // Show or hide the content when clicking on the view button.
            ViewButton.RegisterCallback<ClickEvent>(callback => {
                // Make sure that click event is not triggered when clicking on the toggle.
                if (callback.target == ViewButton) {
                    ContentVisible = !ContentVisible;
                }
            });

            // Bind the toggle value to the override value.
            Toggle.RegisterValueChangedCallback(callback => {
                OverrideValue = callback.newValue;
            });
        }

        private readonly Action<bool> overrideSetter;

        private VisualElement ViewButton => this.Q<VisualElement>(VIEW_BUTTON_NAME);
        private Toggle Toggle => this.Q<Toggle>(TOGGLE_NAME);
        private Label Label => this.Q<Label>(LABEL_NAME);
        private Label StatusLabel => this.Q<Label>(STATUS_LABEL_NAME);

        public override VisualElement contentContainer {
            get => this.Q<VisualElement>(CONTENT_CONTAINER_NAME);
        }

        public void HideOverrideToggle() {
            AddToClassList("foldout-override-hidden");
        }

        public void HideStatusLabel() {
            AddToClassList("foldout-status-hidden");
        }

        public void SetMuted() {
            AddToClassList("foldout-muted");
        }

        public void SetIcon(Texture2D texture, bool muted = false) {
            if (texture.IsNullOrDestroyed()) {
                return;
            }
            VisualElement icon = ViewButton.Q<VisualElement>(ICON_NAME);
            icon.AddToClassList("foldout-icon-visible");
            icon.style.backgroundImage = new StyleBackground(texture);
            icon.EnableInClassList("foldout-icon-muted", muted);
        }

        public string Text {
            get => Label.text;
            set => Label.text = value;
        }

        public bool ContentVisible {
            get => !ClassListContains(CollapsedClass);
            set => EnableInClassList(CollapsedClass, !value);
        }

        public bool OverrideValue {
            get => Toggle.@value;
            set {
                Toggle.@value = value;

                // Make content grayed out when override is enabled.
                EnableInClassList("foldout-content-disabled", !value);

                // Make content unclickable when override is disabled.
                contentContainer.SetEnabled(value);

                // Change status label based on the override value.
                StatusLabel.text = value ? "(custom)" : "";

                // Save the override value.
                overrideSetter?.Invoke(value);
            }
        }

        public event Action OnContentVisibleChange {
            add => ViewButton.RegisterCallback<ClickEvent>(callback => value.Invoke());
            remove => ViewButton.UnregisterCallback<ClickEvent>(callback => value.Invoke());
        }

        public event Action OnOverrideValueChange {
            add => Toggle.RegisterValueChangedCallback(callback => value.Invoke());
            remove => Toggle.UnregisterValueChangedCallback(callback => value.Invoke());
        }

    }

}
