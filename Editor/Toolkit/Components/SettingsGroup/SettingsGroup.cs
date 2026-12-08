using PrimeGames.SDK.Common;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {

    public class SettingsGroup : VisualElement {

        public new class UxmlFactory : UxmlFactory<SettingsGroup, UxmlTraits> { }

        public SettingsGroup() {
            VisualTreeAsset settingsFoldoutTree = VisualTreeReference.LoadVisualTree(nameof(SettingsGroup));
            settingsFoldoutTree.CloneTree(this);
        }

        public override VisualElement contentContainer => this.Q<VisualElement>(Naming.ContentContainer);

    }

}
