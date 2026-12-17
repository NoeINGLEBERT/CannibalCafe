using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Let the player hear the effect once at the chosen level, not on every drag event.
    internal sealed class CafeVolumeSlider : Slider
    {
        internal bool previewEffect;

        public override void OnPointerUp(PointerEventData data)
        {
            base.OnPointerUp(data);
            if (previewEffect && data.button == PointerEventData.InputButton.Left)
                CafeMotion.Sound(Cue.Confirm);
        }

        public override void OnMove(AxisEventData data)
        {
            float previous = value;
            base.OnMove(data);
            if (previewEffect && value != previous) CafeMotion.Sound(Cue.Tap);
        }
    }
}
