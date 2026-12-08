using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Common {

    public class NavigationList : VisualElement {

        public new class UxmlFactory : UxmlFactory<NavigationList, UxmlTraits> { }

        private const string ITEM_SELECTED_ACTIVE = "item-selected-active";
        private const string ITEM_SELECTED_INACTIVE = "item-selected-inactive";
        private const string ITEM_ICON_ELEMENT = "item-icon";

        public NavigationList() {
            VisualTreeAsset navigationItemTree = VisualTreeReference.LoadVisualTree("NavigationItem");
            this.navigationItemTree = navigationItemTree;
            style.flexGrow = 1;
            // Make the navigation list focusable.
            focusable = true;
            // Register focus events.
            RegisterCallback<FocusInEvent>(OnFocusIn);
            RegisterCallback<FocusOutEvent>(OnFocusOut);
        }

        private bool isFocused;
        private string selectedItem;
        private readonly VisualTreeAsset navigationItemTree;
        private readonly Dictionary<string, Action<ClickEvent>> itemClickEvents = new();

        public void RegisterItem(string name, float paddingLeft, Action<ClickEvent> onItemClick) {
            RegisterItem(name, null, paddingLeft, onItemClick);
        }

        public void RegisterItem(string name, Texture2D icon, float paddingLeft, Action<ClickEvent> onItemClick) {
            RegisterItemCore(name, icon, paddingLeft, onItemClick);
        }

        public void RegisterItem(string name, Texture2D icon, Action<ClickEvent> onItemClick) {
            RegisterItemCore(name, icon, null, onItemClick);
        }

        private void RegisterItemCore(string name, Texture2D icon, float? paddingLeft, Action<ClickEvent> onItemClick) {
            VisualElement itemElement = navigationItemTree.CloneTree();
            itemElement.name = name;
            itemElement.AddToClassList("navigation-list-item");
            // Item element text.
            Label itemLabel = itemElement.Q<Label>();
            itemLabel.text = name.InsertSpacing();
            // Item element icon.
            VisualElement imageElement = itemElement.Q<VisualElement>(ITEM_ICON_ELEMENT);
            if (icon != null) {
                imageElement.style.backgroundImage = icon;
            }
            else {
                imageElement.style.display = DisplayStyle.None;
            }
            if (paddingLeft.HasValue) {
                itemElement.style.paddingLeft = paddingLeft.Value;
            }
            // Register item click event.
            itemClickEvents.Add(name, onItemClick);
            itemElement.RegisterCallback<ClickEvent>(OnItemClick);
            // Add item to the base.
            hierarchy.Add(itemElement);
        }

        public void HighlightItem(int index) {
            VisualElement element = this[index];
            HighlightItem(element.name);
        }

        public void HighlightItem(string name) {
            // Unhighlight previous item.
            if (string.IsNullOrEmpty(selectedItem) == false) {
                VisualElement selectedItemElement = this.Q<VisualElement>(selectedItem);
                selectedItemElement.RemoveFromClassList(ITEM_SELECTED_ACTIVE);
                selectedItemElement.RemoveFromClassList(ITEM_SELECTED_INACTIVE);
            }
            // Highlight new item.
            if (string.IsNullOrEmpty(name) == true) return;
            VisualElement newSelectedItem = this.Q<VisualElement>(name);
            newSelectedItem.AddToClassList(isFocused ? ITEM_SELECTED_ACTIVE : ITEM_SELECTED_INACTIVE);
            selectedItem = name;
        }

        private void OnItemClick(ClickEvent clickEvent) {
            VisualElement element = (VisualElement)clickEvent.currentTarget;
            string elementName = element.name;
            // Highlight clicked item.
            HighlightItem(elementName);
            // Invoke set event considering selection has changed.
            itemClickEvents[elementName]?.Invoke(clickEvent);
        }

        private void OnFocusIn(FocusInEvent focusEvent) {
            isFocused = true;
            HighlightItem(selectedItem);
        }

        private void OnFocusOut(FocusOutEvent focusEvent) {
            isFocused = false;
            HighlightItem(selectedItem);
        }

    }

}
