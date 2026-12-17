using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // Keep keyboard navigation in the active panel. TMP and the EventSystem
    // own Submit, so Return never also fires the button on the next page.
    [DefaultExecutionOrder(500)]
    internal sealed class CafeNavigation : MonoBehaviour
    {
        readonly List<Selectable> stops = new();
        readonly Vector3[] corners = new Vector3[4];
        TMP_InputField focus;
        RectTransform ring;
        Selectable marked;
        Transform connection, join, order, reactions;
        float keyboardUntil;

        internal event Action Back;
        internal Action OpenCheck;
        internal Selectable[] FormOrder;
        internal static bool Desktop => !Application.isMobilePlatform;

        internal void Focus(TMP_InputField field)
        {
            if (Desktop) focus = field;
        }

        static bool Active(Transform target) => target && target.gameObject.activeInHierarchy;
        static bool Enabled(Selectable item) => item && item.isActiveAndEnabled && item.IsInteractable();

        void FindPanels()
        {
            if (!connection) connection = transform.Find("Connection notice");
            if (!join) join = transform.Find("MainMenuPanel/JoinPanel");
            if (!order) order = transform.Find("SpeedEatingPanel/OrderPanel/OrderPopUp");
            if (!reactions) reactions = transform.Find("SpeedEatingPanel/ChatPanel/EmojiTray");
        }

        void Start() => FindPanels();

        Transform Modal() => Active(connection) ? connection : Active(join) ? join :
            Active(order) ? order : Active(reactions) ? reactions : null;

        void LateUpdate()
        {
            var events = EventSystem.current;
            if (!events) return;
            var keys = Keyboard.current;
            if (!Desktop)
            {
                // Android may deliver the same Back press to the IME and Unity.
                // Closing the keyboard must not discard the current form.
                if (TouchScreenKeyboard.visible || CafeField.ImeHeight > 0) keyboardUntil = Time.unscaledTime + .25f;
                if (keys != null && keys.escapeKey.wasPressedThisFrame &&
                    Time.unscaledTime > keyboardUntil && !Active(connection)) Back?.Invoke();
                return;
            }
            // A card can remain selected behind a newly opened confirmation.
            // Release it before the next Enter can reach a covered button.
            Transform modal = Modal();
            if (modal && events.currentSelectedGameObject &&
                !events.currentSelectedGameObject.transform.IsChildOf(modal) && !events.alreadySelecting)
                events.SetSelectedGameObject(null);
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                focus = null;
                if (!Active(connection)) Back?.Invoke();
            }
            else if (keys != null && keys.tabKey.wasPressedThisFrame)
            {
                focus = null;
                Cycle(events, keys.shiftKey.isPressed);
            }
            else if (keys != null && (keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) &&
                     events.currentSelectedGameObject &&
                     events.currentSelectedGameObject.TryGetComponent<Button>(out var action) && Enabled(action))
                ExecuteEvents.Execute(action.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            else if (focus)
            {
                var field = focus;
                focus = null;
                if (Enabled(field) && !Active(connection)) Select(events, field);
            }
            else if (keys != null && keys.leftArrowKey.wasPressedThisFrame && !Active(connection))
                OpenCheck?.Invoke();

            if (!ring) return;
            bool show = Enabled(marked) && events.currentSelectedGameObject == marked.gameObject;
            if (!show || Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                marked = null;
                ring.gameObject.SetActive(false);
                return;
            }
            var canvas = (RectTransform)transform;
            ((RectTransform)marked.transform).GetWorldCorners(corners);
            Vector2 min = canvas.InverseTransformPoint(corners[0]), max = canvas.InverseTransformPoint(corners[2]);
            ring.localPosition = (min + max) / 2;
            ring.sizeDelta = max - min + Vector2.one * 17;
        }

        void Cycle(EventSystem events, bool reverse)
        {
            FindPanels();
            stops.Clear();
            var scope = Modal();
            if (!scope && FormOrder != null)
                foreach (var target in FormOrder)
                    if (Enabled(target)) stops.Add(target);
            if (stops.Count == 0)
            {
                if (!scope) scope = transform;
                foreach (var target in scope.GetComponentsInChildren<Selectable>())
                    if ((target is Button || target is TMP_InputField || target is CafeVolumeSlider) && Enabled(target))
                        stops.Add(target);
                stops.Sort((a, b) =>
                {
                    Vector2 pa = a.transform.position, pb = b.transform.position;
                    int row = Mathf.RoundToInt(pb.y).CompareTo(Mathf.RoundToInt(pa.y));
                    return row != 0 ? row : pa.x.CompareTo(pb.x);
                });
            }
            if (stops.Count == 0) return;
            int at = stops.FindIndex(x => x.gameObject == events.currentSelectedGameObject);
            if (at < 0 && reverse) at = 0;
            Select(events, stops[(at + (reverse ? -1 : 1) + stops.Count) % stops.Count]);
        }

        void Select(EventSystem events, Selectable target)
        {
            events.SetSelectedGameObject(target.gameObject);
            if (target is TMP_InputField field) field.ActivateInputField();
            marked = target is TMP_InputField ? null : target;
            if (!marked) return;
            // Tab through long lists without letting the focus leave the viewport.
            var scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll && scroll.vertical && scroll.viewport && scroll.content)
            {
                var viewport = scroll.viewport;
                ((RectTransform)target.transform).GetWorldCorners(corners);
                float lower = viewport.InverseTransformPoint(corners[0]).y;
                float upper = viewport.InverseTransformPoint(corners[2]).y;
                float distance = Mathf.Max(0, viewport.rect.yMin - lower) +
                                 Mathf.Min(0, viewport.rect.yMax - upper);
                scroll.StopMovement();
                scroll.content.anchoredPosition += Vector2.up * distance;
            }
            if (!ring)
            {
                ring = CafeMotion.Paper(transform, "Keyboard focus", DinnerUI.Red);
                ring.anchorMin = ring.anchorMax = Vector2.one * .5f;
                ring.gameObject.AddComponent<CafeContour>();
            }
            var surface = GetComponent<CafeLobby>().Surface;
            if (!surface) { ring.gameObject.SetActive(false); return; }
            float radius = marked.TryGetComponent(out CafeContour shape) ? shape.Radius + 8.5f : 18;
            ring.GetComponent<CafeContour>().Outline(surface, radius);
            ring.SetAsLastSibling();
            ring.gameObject.SetActive(true);
            CafeMotion.Rise(ring, 0, 0, .985f, .16f);
        }
    }
}
