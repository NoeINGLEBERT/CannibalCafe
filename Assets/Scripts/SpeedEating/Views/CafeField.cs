using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    internal sealed class CafeField : MonoBehaviour
    {
        TMP_InputField field;
        Outline border;
        bool dismiss, active;
        float visibility;
        internal bool Invalid { get; set; }
#if UNITY_ANDROID && !UNITY_EDITOR
        TouchScreenKeyboard keyboard;
        bool isChat;
        string previous;
#endif

        internal void Bind(TMP_InputField input, bool account)
        {
            field = input;
            // Route the whole input, including its initial placeholder, to the same
            // target. Hiding a child must not remove the object under the finger.
            field.textComponent.raycastTarget = false;
            if (field.placeholder) field.placeholder.raycastTarget = false;
            field.image.raycastTarget = true;
            border = field.gameObject.AddComponent<Outline>();
            border.effectDistance = new Vector2(3.5f, -3.5f);
            border.effectColor = DinnerUI.Red;
            border.enabled = false;
            field.customCaretColor = true;
            field.caretColor = DinnerUI.Cream;
            field.caretWidth = 3;
            field.selectionColor = new Color(.86f, .14f, .24f, .55f);
            if (account)
            {
                // Both Done on Android and Return on desktop can emit submit. Never
                // run a form action here, and release selection outside TMP callbacks.
                field.onSubmit.AddListener(_ => dismiss = true);
                field.onEndEdit.AddListener(_ => dismiss = true);
            }
            field.onSelect.AddListener(_ => SetActive(true));
            field.onDeselect.AddListener(_ => SetActive(false));
#if UNITY_ANDROID && !UNITY_EDITOR
            // With a real or emulated hardware keyboard TMP can skip opening the
            // IME, then end editing on the very next frame because it has no IME.
            // Own that keyboard explicitly when Android advertises in-place editing.
            isChat = !account;
            field.shouldHideMobileInput = true;
            field.onSelect.AddListener(_ => OpenKeyboard());
            field.onDeselect.AddListener(_ => CloseKeyboard());
            field.onEndEdit.AddListener(_ => CloseKeyboard());
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void OpenKeyboard()
        {
            if (keyboard != null || !TouchScreenKeyboard.isSupported) return;
            field.shouldHideSoftKeyboard = TouchScreenKeyboard.isInPlaceEditingAllowed;
            if (!field.shouldHideSoftKeyboard) return;
            TouchScreenKeyboard.hideInput = true;
            previous = field.text;
            keyboard = TouchScreenKeyboard.Open(previous, field.keyboardType, isChat, false,
                field.inputType == TMP_InputField.InputType.Password, false, "", field.characterLimit);
        }

        void CloseKeyboard()
        {
            if (keyboard == null) return;
            keyboard.active = false;
            keyboard = null;
            previous = null;
        }

        void ReadKeyboard()
        {
            if (keyboard == null) return;
            var status = keyboard.status;
            var value = keyboard.text ?? "";
            if (previous != value)
            {
                previous = value;
                field.text = value;
                field.stringPosition = keyboard.canGetSelection
                    ? Mathf.Clamp(keyboard.selection.end, 0, value.Length) : value.Length;
            }
            if (status == TouchScreenKeyboard.Status.Visible) return;
            CloseKeyboard();
            dismiss = true;
            if (isChat && status == TouchScreenKeyboard.Status.Done) field.onSubmit.Invoke(field.text);
        }
#endif

        void SetActive(bool focused)
        {
            if (focused && !active) CafeMotion.Sound(Cue.Tap, .55f);
            active = focused;
            // TMP itself toggles Graphic.enabled every time the string changes.
            if (field.placeholder) field.placeholder.gameObject.SetActive(!focused);
        }

        void LateUpdate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            ReadKeyboard();
#endif
            if (dismiss)
            {
                dismiss = false;
                if (field.isFocused) field.DeactivateInputField();
                var events = EventSystem.current;
                if (events && events.currentSelectedGameObject == gameObject && !events.alreadySelecting)
                    events.SetSelectedGameObject(null);
            }
            bool focused = field.isFocused;
            if (active != focused) SetActive(focused);
            float target = active || Invalid ? 1 : 0;
            if (Mathf.Approximately(visibility, target)) return;
            visibility = Mathf.MoveTowards(visibility, target, 11 * Time.unscaledDeltaTime);
            var tint = DinnerUI.Red;
            tint.a = visibility;
            border.effectColor = tint;
            border.enabled = visibility > 0;
        }

        void OnDisable()
        {
            if (!field) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            CloseKeyboard();
#endif
            dismiss = active = false;
            visibility = 0;
            if (border) border.enabled = false;
            if (field.placeholder) field.placeholder.gameObject.SetActive(true);
        }
    }
}
