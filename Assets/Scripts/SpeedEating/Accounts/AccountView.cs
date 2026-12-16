using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // All coordinates are in the existing MainLobby canvas, relative to the form or input.
    internal sealed class AccountView
    {
        internal enum Page { Welcome, Login, Create }
        static readonly Color Ink = new Color32(33, 1, 36, 255);
        static readonly Color Invalid = new Color32(217, 42, 64, 255);
        static readonly Color Paper = new Color32(242, 242, 230, 255);
        readonly Image loading;
        readonly CanvasGroup forms;
        readonly Transform welcome, login, create;
        readonly TMP_Text usernameHeader, passwordHeader, loginToggle, createToggle;
        readonly TMP_InputField email, loginPassword, username, createPassword;
        readonly TMP_Text linkTemplate;
        TMP_Text title;
        string heading;

        public Page Current { get; private set; }
        public string Email => email.text.Trim();
        public string Username => username.text.Trim();
        public string Password => Current == Page.Login ? loginPassword.text : createPassword.text;

        public AccountView(Transform canvas, UnityAction next, UnityAction google, UnityAction submit)
        {
            loading = canvas.Find("LoadingPanel").GetComponent<Image>();
            var root = canvas.Find("AccountPanel");
            forms = root.gameObject.AddComponent<CanvasGroup>();
            welcome = root.Find("WelcomePanel");
            login = root.Find("LoginPanel");
            create = root.Find("CreateAccountPanel");
            email = Input(welcome, "EmailInput", next);
            email.keyboardType = TouchScreenKeyboardType.EmailAddress;
            loginPassword = Input(login, "PasswordInput", submit);
            createPassword = Input(create, "PasswordInput", submit);
            username = Input(create, "UsernameInput", createPassword.ActivateInputField);
            usernameHeader = create.Find("UsernameHeader").GetComponent<TMP_Text>();
            passwordHeader = create.Find("PasswordHeader").GetComponent<TMP_Text>();

            var mailButton = welcome.Find("ContinueEmailButton");
            mailButton.Find("ButtonText").GetComponent<TMP_Text>().text = "Continue with e-mail address";
            mailButton.GetComponent<Button>().onClick.AddListener(next);
            welcome.Find("ContinueGoogleButton").GetComponent<Button>().onClick.AddListener(google);
            login.Find("LogInButton").GetComponent<Button>().onClick.AddListener(submit);
            create.Find("CreateAccountButton").GetComponent<Button>().onClick.AddListener(submit);

            // MainLobby has no visibility or return controls. Reuse its TMP button style.
            linkTemplate = login.Find("LogInButton/ButtonText").GetComponent<TMP_Text>();
            loginToggle = PasswordToggle(loginPassword);
            createToggle = PasswordToggle(createPassword);
            Link(login, "Create an account", 258, () => Show(Page.Create));
            Link(create, "Already registered? Log in", 258, () => Show(Page.Login));
            Link(login, "Change e-mail address", 50, () => Show(Page.Welcome));
            Link(create, "Change e-mail address", 50, () => Show(Page.Welcome));
        }

        TMP_InputField Input(Transform panel, string path, UnityAction submit)
        {
            var field = panel.Find(path).GetComponent<TMP_InputField>();
            field.richText = false;
            field.textComponent.richText = false;
            field.onSubmit.AddListener(_ => submit());
            field.onValueChanged.AddListener(_ =>
            {
                if (!forms.interactable) return;
                Mark(field, false);
                Message(heading, false);
            });
            return field;
        }

        TMP_Text Link(Transform parent, string label, float bottom, UnityAction action)
        {
            var text = Object.Instantiate(linkTemplate, parent, false);
            text.name = label;
            text.text = label;
            text.color = Ink;
            text.fontSize = 36;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = true;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.sizeDelta = new Vector2(700, 84);
            rect.anchoredPosition = new Vector2(0, bottom);
            var button = text.gameObject.AddComponent<Button>();
            button.targetGraphic = text;
            button.onClick.AddListener(action);
            return text;
        }

        TMP_Text PasswordToggle(TMP_InputField field)
        {
            TMP_Text text = null;
            text = Link(field.transform, "Show", 0, () =>
                Mask(field, text, field.inputType != TMP_InputField.InputType.Password));
            text.color = Paper;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, .5f);
            rect.anchoredPosition = new Vector2(-68, 0);
            rect.sizeDelta = new Vector2(136, 80);
            field.textViewport.offsetMax -= new Vector2(120, 0);
            return text;
        }

        static void Mask(TMP_InputField field, TMP_Text toggle, bool hide)
        {
            field.inputType = hide ? TMP_InputField.InputType.Password : TMP_InputField.InputType.Standard;
            toggle.text = hide ? "Show" : "Hide";
            field.ForceLabelUpdate();
        }

        public void Loading(bool restoring)
        {
            forms.gameObject.SetActive(false);
            loading.color = restoring ? Ink : new Color32(16, 0, 18, 255);
            loading.gameObject.SetActive(true);
        }

        public void Hide()
        {
            loading.gameObject.SetActive(false);
            forms.gameObject.SetActive(false);
            email.SetTextWithoutNotify("");
            username.SetTextWithoutNotify("");
            ClearPasswords();
        }

        void ClearPasswords()
        {
            loginPassword.SetTextWithoutNotify("");
            createPassword.SetTextWithoutNotify("");
            Mask(loginPassword, loginToggle, true);
            Mask(createPassword, createToggle, true);
        }

        public void Show(Page page)
        {
            Current = page;
            ClearPasswords();
            loading.gameObject.SetActive(false);
            welcome.gameObject.SetActive(page == Page.Welcome);
            login.gameObject.SetActive(page == Page.Login);
            create.gameObject.SetActive(page == Page.Create);
            forms.gameObject.SetActive(true);
            forms.interactable = true;
            var panel = page == Page.Welcome ? welcome : page == Page.Login ? login : create;
            title = panel.Find(page == Page.Welcome ? "WelcomeText" : "HeaderText").GetComponent<TMP_Text>();
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 90);
            title.enableAutoSizing = true;
            title.fontSizeMax = 68;
            title.fontSizeMin = 28;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            heading = page == Page.Welcome ? "Welcome to Cannibal Café" :
                page == Page.Login ? "Log in with e-mail address" : "Sign up with e-mail address";
            Message(heading, false);
            Mark(email, false);
            Mark(loginPassword, false);
            Mark(username, false);
            Mark(createPassword, false);
        }

        public void Busy()
        {
            forms.interactable = false;
            Message("Please wait...", false);
        }

        public void Error(string message, bool badName = false, bool badPassword = false, bool badEmail = false)
        {
            forms.interactable = true;
            Message(message, true);
            Mark(email, badEmail);
            Mark(username, badName);
            Mark(Current == Page.Login ? loginPassword : createPassword, badPassword);
        }

        void Message(string message, bool invalid)
        {
            if (title == null) return;
            title.text = message;
            title.color = invalid ? Invalid : Ink;
        }

        void Mark(TMP_InputField field, bool invalid)
        {
            field.textComponent.color = invalid ? Invalid : Paper;
            if (field == username) usernameHeader.color = invalid ? Invalid : Ink;
            if (field == createPassword) passwordHeader.color = invalid ? Invalid : Ink;
        }
    }
}
