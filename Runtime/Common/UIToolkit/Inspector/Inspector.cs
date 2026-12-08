using UnityEngine.UIElements;

namespace PrimeGames.SDK.Common {

    public class Inspector : VisualElement {

        public new class UxmlFactory : UxmlFactory<Inspector, UxmlTraits> { }

        private const string INSPECTOR_CONTENT_ELEMENT = "inspector-content";
        private const string FOOTER_CONTENT_ELEMENT = "footer-content";

        public Inspector() {
            VisualTreeAsset inspectorTree = VisualTreeReference.LoadVisualTree(nameof(Inspector));
            inspectorTree.CloneTree(this);
            style.flexGrow = 1;
            HeaderText = string.Empty;
            FooterVisible = false;
        }

        public override VisualElement contentContainer {
            get => this.Q<VisualElement>(INSPECTOR_CONTENT_ELEMENT);
        }

        public VisualElement FooterContainer {
            get => this.Q<VisualElement>(FOOTER_CONTENT_ELEMENT);
        }

        public bool FooterVisible {
            get => FooterContainer.visible;
            set => FooterContainer.visible = value;
        }

        public string HeaderText {
            get => this.Q<Label>().text;
            set => this.Q<Label>().text = value.InsertSpacing();
        }

    }

}
