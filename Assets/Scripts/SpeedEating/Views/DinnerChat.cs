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
        DinnerReactions reactions;
        RectTransform typingRow;
        float hideDotsAt, endTypingAt, nextSignal;
        bool signaling;
        int lastSecond;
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
            // The keyboard raises the composer. Keep its backdrop below the shortened message viewport.
            panel.Find("BackgroundGradient").SetAsFirstSibling();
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
            input.contentType = TMP_InputField.ContentType.Standard;
            input.characterValidation = TMP_InputField.CharacterValidation.None;
            input.keyboardType = TouchScreenKeyboardType.Default;
            input.shouldHideSoftKeyboard = false;
            input.shouldHideMobileInput = false;
            input.inputType = TMP_InputField.InputType.AutoCorrect;
            input.richText = false;
            input.textComponent.emojiFallbackSupport = true;
            input.textComponent.richText = false;
            input.textComponent.parseCtrlCharacters = false;
            input.characterLimit = 280;
            input.onFocusSelectAll = false;
            input.lineType = TMP_InputField.LineType.SingleLine;
            var editor = input.gameObject.AddComponent<CafeField>();
            editor.Bind(input, false);
            editor.Confirmed = Submit;
            input.onValueChanged.AddListener(Changed);
            input.onDeselect.AddListener(_ => StopTyping());
            reactions = new DinnerReactions(input);
            view.Emoji.Bind(input.textComponent);
            send = At<Button>(panel, "SendButton");
            send.onClick.AddListener(Submit);
            typingRow = (RectTransform)Instantiate(received, panel).transform;
            typingRow.name = "Typing";
            typingRow.gameObject.SetActive(false);
            var bubble = At<RectTransform>(typingRow, "Background");
            bubble.Find("Text").gameObject.SetActive(false);
            var dots = new GameObject("Dots", typeof(RectTransform), typeof(CafeTyping)).GetComponent<CafeTyping>();
            dots.rectTransform.SetParent(bubble, false);
            dots.raycastTarget = false;
        }

        void Changed(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) { StopTyping(); return; }
            if (!input.interactable || !isActiveAndEnabled || reading) return;
            endTypingAt = Time.unscaledTime + 2.2f;
            if (signaling && Time.unscaledTime < nextSignal) return;
            signaling = true;
            nextSignal = Time.unscaledTime + 1.15f;
            view.Typing?.Invoke(true);
        }

        void StopTyping()
        {
            if (signaling) view.Typing?.Invoke(false);
            signaling = false;
        }

        internal void Indicate(bool writing)
        {
            if (!typingRow) return;
            if (writing) hideDotsAt = Time.unscaledTime + 3.8f;
            if (typingRow.gameObject.activeSelf == writing) return;
#if CANNIBALCAFE_TEST_PLAYER
            if (writing) Debug.Log("DINNER PROBE typing");
#endif
            typingRow.gameObject.SetActive(writing);
            typingRow.SetParent(writing ? scroll.content : panel, false);
            if (writing)
            {
                CafeMotion.Rise(typingRow, 0, 0, .88f, .22f);
                CafeMotion.Sound(Cue.Key, .43f);
            }
            follow = true;
        }

        internal void Display(DatingProfile character, bool reveal)
        {
            StopAllCoroutines();
            closing = false;
            bool next = reveal || partner == null || partner.index != character.index;
            partner = character;
            reading = reveal;
            Timer(reveal ? DinnerMatch.RevealSeconds : DinnerMatch.ChatSeconds, reveal);
            if (next)
            {
                signaling = false;
                Indicate(false);
                reactions.Close();
                Clear(scroll.content);
                scroll.StopMovement();
                dragging = follow = false;
                resumeAt = 0;
                input.SetTextWithoutNotify("");
                Portrait(open.transform, partner, thumbnail: true);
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
            if (!reading) CafeMotion.Sound(Cue.Paper);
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
            CafeMotion.Sound(Cue.Page, .72f);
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
            CafeMotion.Rise(open.transform, 0, 22, .97f);
            CafeMotion.Rise(input.transform, 0, -22, .98f);
            CafeMotion.Pop(send.transform);
        }

        void Select(int value)
        {
            vote = vote == value ? 0 : value;
            UpdateButtons();
            CafeMotion.Pop((value > 0 ? like : dislike).transform, .55f);
            CafeMotion.Sound(vote == 0 ? Cue.Tap : vote == 1 ? Cue.Like : Cue.Pass);
            view.Vote?.Invoke(vote);
        }

        void UpdateButtons()
        {
            bool writing = !reading && !cover.gameObject.activeSelf;
            like.image.sprite = vote == 1 ? liked : heart;
            dislike.image.sprite = vote == -1 ? disliked : broken;
            like.interactable = writing && vote >= 0;
            dislike.interactable = writing && vote <= 0;
            like.gameObject.SetActive(vote >= 0);
            dislike.gameObject.SetActive(vote <= 0);
            input.interactable = send.interactable = open.interactable = writing;
            reactions.Enable(writing);
        }

        internal void Timer(float secondsLeft, bool reveal)
        {
            float remaining = Mathf.Clamp01(secondsLeft / (reveal ? DinnerMatch.RevealSeconds : DinnerMatch.ChatSeconds));
            revealTime.SetValueWithoutNotify(remaining);
            // The profile overlay is dark. Keep its slider legible even at the start of a chat.
            revealFill.color = Red;
            if (reveal) return;
            chatTime.SetValueWithoutNotify(remaining);
            Color tint = Color.Lerp(new Color32(144, 1, 34, 255), Ink, remaining);
            int whole = Mathf.CeilToInt(secondsLeft);
            if (whole != lastSecond && whole > 0 && whole <= 3) CafeMotion.Sound(Cue.Time, .55f);
            lastSecond = whole;
            float beat = !CafeMotion.Reduced && secondsLeft < 12 ?
                Mathf.Pow(Mathf.Max(0, Mathf.Cos(secondsLeft * 2 * Mathf.PI)), 4) : 0;
            chatFill.color = Color.Lerp(tint, Red, beat);
        }

        void Submit()
        {
            if (!input.interactable || !isActiveAndEnabled) return;
            GetComponentInParent<CafeNavigation>().Focus(input);
            string message = input.text.Trim();
            // A native keyboard can truncate a surrogate pair at the character limit.
            if (message.Length > 0 && char.IsHighSurrogate(message[message.Length - 1]))
                message = message.Substring(0, message.Length - 1).TrimEnd();
            if (message.Length == 0) return;
            StopTyping();
            reactions.Close();
            // The service notice or a network pause can arrive between typing
            // and Submit. Keep the draft if this client can't dispatch yet.
            if (view.Send?.Invoke(message) == true) input.SetTextWithoutNotify("");
        }

        internal void Back()
        {
            if (reading || closing) return;
            if (cover.gameObject.activeSelf) { Close(); return; }
            reactions.Close();
            input.DeactivateInputField();
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject == input.gameObject)
                EventSystem.current.SetSelectedGameObject(null);
            StopTyping();
        }

        internal void Restore(ChatNote[] notes, int selected)
        {
            Indicate(false);
            vote = selected;
            UpdateButtons();
            Clear(scroll.content);
            if (notes != null)
                foreach (var note in notes) Message(note.text, note.sent, true);
        }

        internal void Message(string text, bool outgoing, bool restoring = false)
        {
            if (!isActiveAndEnabled || partner == null || string.IsNullOrWhiteSpace(text)) return;
#if CANNIBALCAFE_TEST_PLAYER
            Debug.Log($"DINNER PROBE bubble sent={outgoing} sync={restoring} length={text.Length}");
#endif
            if (!outgoing) Indicate(false);
            var row = (RectTransform)Instantiate(outgoing ? sent : received, scroll.content).transform;
            CafeContour.Bind(row);
            if (typingRow.gameObject.activeSelf) typingRow.SetAsLastSibling();
            var background = (RectTransform)row.Find("Background");
            var label = At<TMP_Text>(background, "Text");
            label.richText = false;
            label.emojiFallbackSupport = true;
            label.parseCtrlCharacters = false;
            text = view.Emoji.Prepare(label, text);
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
            if (!restoring)
            {
                CafeMotion.Rise(background, 0, -25, .92f, .265f, outgoing ? 34 : -34, true);
                CafeMotion.Sound(outgoing ? Cue.Sent : Cue.Received);
            }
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
            if (!input) return;
            reactions.Track();
            if (signaling && Time.unscaledTime >= endTypingAt) StopTyping();
            if (typingRow.gameObject.activeSelf && Time.unscaledTime >= hideDotsAt) Indicate(false);
            if (input.isFocused && (TouchScreenKeyboard.visible || CafeField.ImeHeight > 0))
            {
                float height = CafeField.ImeHeight > 0 ? CafeField.ImeHeight : KeyboardHeight();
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
            signaling = false;
            Indicate(false);
            reactions?.Close();
            partner = null;
            input.DeactivateInputField();
            panel.offsetMin = Vector2.zero;
            Clear(scroll.content);
        }
    }
}
