using System;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Common {

    public class BoolField : VisualElement {

        public new class UxmlFactory : UxmlFactory<BoolField, UxmlTraits> { }

        public BoolField() {
            VisualTreeAsset rootAsset = VisualTreeReference.LoadVisualTree(nameof(BoolField));
            rootAsset.CloneTree(this);
            Toggle.RegisterCallback<ClickEvent>(callback => OnToggleClick?.Invoke());
        }

        public string Name {
            get => Toggle.label;
            set => Toggle.label = value;
        }

        public bool Value {
            get => Toggle.value;
            set => Toggle.value = value;
        }

        public event Action OnToggleClick;

        private Toggle Toggle => this.Q<Toggle>();

    }

}
