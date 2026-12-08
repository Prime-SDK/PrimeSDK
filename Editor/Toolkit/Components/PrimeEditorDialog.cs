using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrimeGames.SDK.Editor {

    internal sealed class PrimeEditorDialog : EditorWindow {

        private static bool modalOpen;
        private static Action deferredNotices;

        internal static void ShowNoticeLater(string title, string message) {
            void ShowNotice() {
                if (modalOpen) {
                    deferredNotices += ShowNotice;
                    return;
                }
                Confirm(title, message, "OK");
            }

            EditorApplication.delayCall += ShowNotice;
        }

        internal static bool Confirm(string title, string message, string confirm, string cancel = null) {
            if (Application.isBatchMode) {
                return cancel == null
                    ? EditorUtility.DisplayDialog(title, message, confirm)
                    : EditorUtility.DisplayDialog(title, message, confirm, cancel);
            }

            var window = CreateDialog(title);
            var root = window.rootVisualElement;
            root.Q<Label>("Message").text = message;
            var acceptButton = root.Q<Button>("Confirm");
            var cancelButton = root.Q<Button>("Cancel");
            acceptButton.text = confirm;
            cancelButton.text = cancel;
            cancelButton.EnableInClassList("prime-dialog-hidden", cancel == null);
            bool accepted = false;
            acceptButton.clicked += () => {
                accepted = true;
                window.Close();
            };
            cancelButton.clicked += window.Close;
            root.RegisterCallback<KeyDownEvent>(evt => {
                if (evt.keyCode == KeyCode.Escape) {
                    evt.StopPropagation();
                    window.Close();
                }
            }, TrickleDown.TrickleDown);
            root.schedule.Execute(() => (cancel == null ? acceptButton : cancelButton).Focus());
            window.ShowDialog();
            return accepted;
        }

        internal static void RunProgress(string title, IEnumerable<(string Message, float Fraction)> work) {
            using var steps = work.GetEnumerator();
            if (Application.isBatchMode) {
                while (steps.MoveNext()) { }
                return;
            }

            var window = CreateDialog(title);
            var root = window.rootVisualElement;
            var message = root.Q<Label>("Message");
            var progress = root.Q<ProgressBar>("Progress");
            message.text = "Preparing…";
            progress.title = "0%";
            root.Q("Actions").AddToClassList("prime-dialog-hidden");
            progress.RemoveFromClassList("prime-dialog-hidden");
            ExceptionDispatchInfo failure = null;
            bool completed = false;

            root.schedule.Execute(() => {
                try {
                    if (steps.MoveNext()) {
                        message.text = steps.Current.Message;
                        progress.value = Mathf.Clamp01(steps.Current.Fraction) * 100f;
                        progress.title = $"{progress.value:0}%";
                        return;
                    }
                    completed = true;
                }
                catch (Exception exception) {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
                window.Close();
            }).StartingIn(50).Every(16);

            window.ShowDialog();
            failure?.Throw();
            if (!completed) throw new OperationCanceledException(title + " canceled.");
        }

        private void ShowDialog() {
            modalOpen = true;
            try {
                ShowModal();
            }
            finally {
                if (this) Close();
                modalOpen = false;
                if (deferredNotices != null) {
                    EditorApplication.delayCall += deferredNotices.Invoke;
                    deferredNotices = null;
                }
            }
        }

        private static PrimeEditorDialog CreateDialog(string title) {
            var template = VisualTreeReference.LoadVisualTree(nameof(PrimeEditorDialog));
            var window = CreateInstance<PrimeEditorDialog>();
            window.titleContent = new GUIContent("PrimeSDK");
            window.minSize = new Vector2(420, 170);
            template.CloneTree(window.rootVisualElement);
            window.rootVisualElement.Q<Label>("Title").text = title;
            return window;
        }
    }
}
