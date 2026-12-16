using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    internal sealed class CafeField : MonoBehaviour
    {
        TMP_InputField field;
        CafeContour contour;
        Outline fallback;
        bool dismiss, active, confirm;
        float visibility;
        internal bool Invalid { get; set; }
        internal System.Action Confirmed { get; set; }
        internal static int ImeHeight { get; private set; }
#if UNITY_ANDROID && !UNITY_EDITOR
        TouchScreenKeyboard keyboard;
        AndroidJavaObject editor;
        bool isChat, hasAction, submitted;
        int position;
        string previous;
#endif

        internal void Bind(TMP_InputField input, bool account, bool advance = false)
        {
            field = input;
            // Route the whole input, including its initial placeholder, to the same
            // target. Hiding a child must not remove the object under the finger.
            field.textComponent.raycastTarget = false;
            if (field.placeholder) field.placeholder.raycastTarget = false;
            field.image.raycastTarget = true;
            contour = CafeContour.Attach(field.image, field.GetComponentInParent<CafeLobby>(true).Surface);
            if (!contour)
            {
                fallback = field.gameObject.AddComponent<Outline>();
                fallback.effectDistance = new Vector2(3, -3);
                fallback.effectColor = DinnerUI.Red;
                fallback.enabled = false;
            }
            field.customCaretColor = true;
            field.caretColor = DinnerUI.Cream;
            field.caretWidth = 3;
            field.selectionColor = new Color(.86f, .14f, .24f, .55f);
            field.restoreOriginalTextOnEscape = false;
            // EndEdit also fires on Tab, a click or loss of focus. Only a genuine
            // Submit can advance a form. A phone's Done may proceed from the
            // welcome screen but never signs in or registers an account by itself.
            field.onSubmit.AddListener(_ =>
            {
                dismiss = true;
#if UNITY_ANDROID && !UNITY_EDITOR
                if (!submitted) return;
#endif
                if (advance || !account || !Application.isMobilePlatform) confirm = true;
            });
            field.onEndEdit.AddListener(_ => dismiss = true);
            field.onSelect.AddListener(_ => SetActive(true));
            field.onDeselect.AddListener(_ => SetActive(false));
#if UNITY_ANDROID && !UNITY_EDITOR
            isChat = !account;
            hasAction = isChat || advance;
            field.shouldHideMobileInput = true;
            field.shouldHideSoftKeyboard = true;
            if (hasAction) field.onFocusSelectAll = false;
            field.onSelect.AddListener(_ => OpenKeyboard());
            field.onDeselect.AddListener(_ => CloseKeyboard());
            field.onEndEdit.AddListener(_ => CloseKeyboard());
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        void OpenKeyboard()
        {
            if (keyboard != null || editor != null || !TouchScreenKeyboard.isSupported) return;
            if (hasAction)
            {
                try
                {
                    editor = new AndroidJavaObject("com.blackstarstudio.cannibalcafe.CafeEditor",
                        field.text, isChat ? field.characterLimit : 254, isChat);
                    position = field.stringPosition = field.text.Length;
                    return;
                }
                catch (AndroidJavaException) { Debug.LogWarning("Using the standard Android keyboard."); }
            }
            OpenStandard();
        }

        void OpenStandard()
        {
            // Username and password remain on Unity's normal secure input path.
            // On this path closing the keyboard never submits a form or a chat.
            TouchScreenKeyboard.hideInput = true;
            previous = field.text;
            keyboard = TouchScreenKeyboard.Open(previous, field.keyboardType, isChat, false,
                field.inputType == TMP_InputField.InputType.Password, false, "", field.characterLimit);
        }

        void CloseKeyboard()
        {
            if (editor != null)
            {
                editor.Call("close");
                editor.Dispose();
                editor = null;
                ImeHeight = 0;
            }
            if (keyboard == null) return;
            keyboard.active = false;
            keyboard = null;
            previous = null;
        }

        void ReadKeyboard()
        {
            if (editor != null)
            {
                using var state = editor.Call<AndroidJavaObject>("read");
                if (state == null)
                {
                    if (field.isFocused && position != field.stringPosition)
                    {
                        position = field.stringPosition;
                        editor.Call("select", position);
                    }
                    return;
                }
                int result = state.Get<int>("result");
                if (result < 0)
                {
                    CloseKeyboard();
                    OpenStandard();
                    return;
                }
                ImeHeight = state.Get<int>("height");
                string text = state.Get<string>("text") ?? "";
                text = text.Replace('\r', ' ').Replace('\n', ' ');
                if (text != field.text) field.text = text;
                position = field.stringPosition = Mathf.Clamp(state.Get<int>("position"), 0, field.text.Length);
                if (result == 0) return;
                CloseKeyboard();
                dismiss = true;
                if (result == 1)
                {
                    submitted = true;
                    field.onSubmit.Invoke(field.text);
                    submitted = false;
                }
                return;
            }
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
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused || (keyboard == null && editor == null)) return;
            CloseKeyboard();
            confirm = false;
            dismiss = true;
        }
#endif

        void SetActive(bool focused)
        {
            if (focused && !confirm) dismiss = false;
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
            // Some keyboards do not map the numeric Enter key to UI/Submit.
            // If TMP already processed the key it will have closed the editor.
            if (CafeNavigation.Desktop && field.isFocused && !confirm && !dismiss &&
                Keyboard.current is Keyboard keys && keys.numpadEnterKey.wasPressedThisFrame &&
                !keys.imeSelected.isPressed)
                confirm = dismiss = true;
            if (dismiss)
            {
                dismiss = false;
                if (field.isFocused) field.DeactivateInputField();
                var events = EventSystem.current;
                if (events && events.currentSelectedGameObject == gameObject && !events.alreadySelecting)
                    events.SetSelectedGameObject(null);
            }
            if (confirm)
            {
                // TMP can send two submit signals in the same frame. Wait for
                // deselection before moving to the next page or re-focusing.
                confirm = false;
                if (field.IsInteractable() && isActiveAndEnabled) Confirmed?.Invoke();
                if (!isActiveAndEnabled) return;
            }
            bool focused = field.isFocused;
            if (active != focused) SetActive(focused);
            float target = active || Invalid ? 1 : 0;
            if (Mathf.Approximately(visibility, target)) return;
            visibility = CafeMotion.Reduced ? target : Mathf.MoveTowards(visibility, target,
                (target > 0 ? 4.2f : 6.5f) * Time.unscaledDeltaTime);
            if (contour) contour.Focus = visibility;
            else if (fallback) fallback.enabled = visibility > 0;
        }

        void OnDisable()
        {
            if (!field) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            CloseKeyboard();
#endif
            dismiss = active = confirm = false;
            visibility = 0;
            if (contour) contour.Focus = 0;
            if (fallback) fallback.enabled = false;
            if (field.placeholder) field.placeholder.gameObject.SetActive(true);
        }
    }
}
