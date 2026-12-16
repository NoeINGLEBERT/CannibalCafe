using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Do not change hit areas or the Button's normal navigation/selection behaviour.
    internal sealed class CafePress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler,
        ISubmitHandler
    {
        Button button;
        bool pressed;
        void Awake() => button = GetComponent<Button>();

        public void OnPointerDown(PointerEventData e)
        {
            if (!button || !button.IsInteractable() || e.button != PointerEventData.InputButton.Left) return;
            pressed = true;
            Feedback();
        }

        public void OnSubmit(BaseEventData e)
        {
            if (button && button.IsInteractable() && isActiveAndEnabled) Feedback();
        }

        void Feedback()
        {
            if (name != "SendButton" && name != "LikeButton" && name != "DislikeButton")
                CafeMotion.Sound(Cue.Tap, .72f);
            CafeMotion.Pop(transform, .955f);
        }

        void Release()
        {
            if (!pressed) return;
            pressed = false;
            CafeMotion.Pop(transform, .975f);
        }

        public void OnPointerUp(PointerEventData e) => Release();
        public void OnPointerExit(PointerEventData e) => Release();
        void OnDisable() => pressed = false;
    }
}
