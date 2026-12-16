using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static CannibalCafe.SpeedEating.DinnerUI;

namespace CannibalCafe.SpeedEating
{
    // Lives on the existing ScrollRect so manual scrolling and touch drags can pause follow mode.
    internal sealed class DinnerChat : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IScrollHandler
    {
        DinnerView view;
        DinnerProfile profile;
        RectTransform panel;
        ScrollRect scroll;
        TMP_InputField input;
        GameObject sent, received;
        Button like, dislike, open, close, send;
        Sprite heart, broken, liked, disliked;
        Slider chatTime, revealTime;
        Image chatFill, revealFill;
        CanvasGroup cover;
        DatingProfile partner;
        int vote;
        bool reading, closing, dragging, follow;
        float resumeAt;
#if UNITY_ANDROID && !UNITY_EDITOR
        float androidHeight, refreshAt;
#endif

        internal void Initialize(DinnerView view, DinnerProfile profile, GameObject sent, GameObject received,
            Sprite liked, Sprite disliked)
        {
            this.view = view;
            this.profile = profile;
            this.sent = sent;
            this.received = received;
            this.liked = liked;
            this.disliked = disliked;
            panel = (RectTransform)transform.parent;
            scroll = GetComponent<ScrollRect>();
            chatTime = At<Slider>(panel, "TimeSlider");
            revealTime = At<Slider>(panel, "RevealPanel/TimeSlider");
            chatFill = chatTime.fillRect.GetComponent<Image>();
            revealFill = revealTime.fillRect.GetComponent<Image>();
            like = At<Button>(panel, "LikePanel/LikeButton");
            dislike = At<Button>(panel, "LikePanel/DislikeButton");
            heart = like.image.sprite;
            broken = dislike.image.sprite;
            like.onClick.AddListener(() => Select(1));
            dislike.onClick.AddListener(() => Select(-1));

            cover = Group(panel.Find("RevealPanel"));
            // Hide the chat header behind the separate profile timer.
            cover.GetComponent<Image>().color = Ink;
            close = cover.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(Close);
            open = At<Button>(panel, "ProfileButton");
            open.onClick.AddListener(Open);

            input = At<TMP_InputField>(panel, "MessageInput");
            input.richText = false;
            input.textComponent.parseCtrlCharacters = false;
            input.characterLimit = 280;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.onSubmit.AddListener(_ => Submit());
            send = At<Button>(panel, "SendButton");
            send.onClick.AddListener(Submit);
        }

        internal void Display(DatingProfile character, bool reveal)
        {
            StopAllCoroutines();
            closing = false;
            bool next = reveal || partner == null || partner.index != character.index;
            partner = character;
            reading = reveal;
            Timer(reveal ? 30 : 120, reveal);
            if (next)
            {
                Clear(scroll.content);
                scroll.StopMovement();
                dragging = follow = false;
                resumeAt = 0;
                input.SetTextWithoutNotify("");
                Portrait(open.transform, partner);
                Label(open.transform, "NameText", partner.name + "\n" + partner.surname);
                vote = 0;
                UpdateButtons();
            }

            if (reading) Open();
            else if (!next && cover.gameObject.activeSelf) Close();
            else Uncover();
        }

        void Open()
        {
            if (closing || partner == null) return;
            input.DeactivateInputField();
            panel.offsetMin = Vector2.zero;
            cover.gameObject.SetActive(true);
            cover.alpha = 1;
            close.interactable = !reading;
            profile.Show(partner);
            UpdateButtons();
        }

        void Close()
        {
            if (reading || closing) return;
            closing = true;
            StartCoroutine(Fade());
        }

        IEnumerator Fade()
        {
            yield return Tween(.35f, t =>
            {
                cover.alpha = 1 - t;
                profile.SetAlpha(1 - t);
            });
            Uncover();
        }

        void Uncover()
        {
            closing = false;
            profile.Hide();
            cover.gameObject.SetActive(false);
            UpdateButtons();
        }

        void Select(int value)
        {
            vote = vote == value ? 0 : value;
            UpdateButtons();
            view.Vote?.Invoke(vote);
        }

        void UpdateButtons()
        {
            bool writing = !reading && !cover.gameObject.activeSelf;
            like.image.sprite = vote == 1 ? liked : heart;
            dislike.image.sprite = vote == -1 ? disliked : broken;
            like.interactable = writing && vote >= 0;
            dislike.interactable = writing && vote <= 0;
            input.interactable = send.interactable = open.interactable = writing;
        }

        internal void Timer(float secondsLeft, bool reveal)
        {
            float remaining = Mathf.Clamp01(secondsLeft / (reveal ? 30f : 120f));
            revealTime.SetValueWithoutNotify(remaining);
            // The profile overlay is dark. Keep its slider legible even at the start of a chat.
            revealFill.color = Red;
            if (reveal) return;
            chatTime.SetValueWithoutNotify(remaining);
            Color tint = Color.Lerp(new Color32(144, 1, 34, 255), Ink, remaining);
            float beat = secondsLeft < 30 ? Mathf.Pow(Mathf.Max(0, Mathf.Cos(secondsLeft * 8)), 4) : 0;
            chatFill.color = Color.Lerp(tint, Red, beat);
        }

        void Submit()
        {
            if (!input.interactable || !isActiveAndEnabled) return;
            string message = input.text.Trim();
            // A native keyboard can truncate a surrogate pair at the character limit.
            if (message.Length > 0 && char.IsHighSurrogate(message[message.Length - 1]))
                message = message.Substring(0, message.Length - 1).TrimEnd();
            if (message.Length == 0) return;
            input.SetTextWithoutNotify("");
            view.Send?.Invoke(message);
        }

        internal void Message(string text, bool outgoing)
        {
            if (!isActiveAndEnabled || partner == null || string.IsNullOrWhiteSpace(text)) return;
            var row = (RectTransform)Instantiate(outgoing ? sent : received, scroll.content).transform;
            var background = (RectTransform)row.Find("Background");
            var label = At<TMP_Text>(background, "Text");
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.text = text;
            label.alignment = TextAlignmentOptions.TopLeft;

            // Both prefabs are 630 units wide, with 45 units reserved for the text insets.
            float width = label.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity).x;
            float offset = Mathf.Clamp(row.rect.width - Mathf.Ceil(width) - 46, 100, 500);
            if (outgoing) background.offsetMin = new Vector2(offset, background.offsetMin.y);
            else background.offsetMax = new Vector2(-offset, background.offsetMax.y);

            var face = label.font.faceInfo;
            label.lineSpacing = 100f * (40f / label.fontSize - face.lineHeight / face.pointSize);
            label.ForceMeshUpdate();
            int extraLines = Mathf.Max(0, label.textInfo.lineCount - 1);
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 115 + 40 * extraLines);
            label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 50 + 40 * extraLines);
            follow = true;
        }

        public void OnBeginDrag(PointerEventData data) => dragging = true;

        public void OnEndDrag(PointerEventData data)
        {
            dragging = false;
            resumeAt = Time.unscaledTime + 1.25f;
            follow = true;
        }

        public void OnScroll(PointerEventData data)
        {
            resumeAt = Time.unscaledTime + 1.25f;
            follow = true;
        }

        void LateUpdate()
        {
            if (input.isFocused && TouchScreenKeyboard.visible)
            {
                float height = KeyboardHeight();
                RectTransform parent = (RectTransform)panel.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, new Vector2(0, height), null, out var point);
                float bottom = Mathf.Clamp(point.y - parent.rect.yMin, 0, Mathf.Max(0, parent.rect.height - 600));
                if (!Mathf.Approximately(panel.offsetMin.y, bottom))
                {
                    panel.offsetMin = new Vector2(0, bottom);
                    follow = true;
                }
            }
            // Tapping Send blurs the input before PointerUp. Moving the button at that
            // point would cancel the click that should deliver the message.
            else if (panel.offsetMin.y != 0 && Pointer.current?.press.isPressed != true)
                panel.offsetMin = Vector2.zero;

            if (!follow || dragging || Time.unscaledTime < resumeAt) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 0;
            follow = false;
        }

        float KeyboardHeight()
        {
            float height = TouchScreenKeyboard.area.yMax;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Some Android keyboards report an empty area even while covering the Unity player.
            if (height <= 0)
            {
                if (Time.unscaledTime < refreshAt) return androidHeight;
                refreshAt = Time.unscaledTime + .12f;
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var window = activity.Call<AndroidJavaObject>("getWindow");
                    using var decor = window.Call<AndroidJavaObject>("getDecorView");
                    using var rect = new AndroidJavaObject("android.graphics.Rect");
                    decor.Call("getWindowVisibleDisplayFrame", rect);
                    height = androidHeight = Mathf.Max(0, Screen.height - rect.Get<int>("bottom"));
                }
                catch (AndroidJavaException)
                {
                    androidHeight = 0;
                    refreshAt = Time.unscaledTime + 2;
                }
            }
#endif
            return height;
        }

        void OnDisable()
        {
            if (!panel) return;
            partner = null;
            input.DeactivateInputField();
            panel.offsetMin = Vector2.zero;
            Clear(scroll.content);
        }
    }
}
