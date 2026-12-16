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
        readonly TMP_Text loginAddress, createAddress, loginPasswordHeader;
        readonly TMP_InputField email, loginPassword, username, createPassword;
        readonly CafeNavigation navigation;
        readonly Button mailButton, otherButton, cancelGoogle, loginButton, createButton;
        readonly Selectable[] welcomeOrder, loginOrder, createOrder;
        readonly GameObject divider;
        UnityAction cancelAction;
        readonly TMP_Text linkTemplate;
        TMP_Text title;
        string heading;

        public Page Current { get; private set; }
        public string Email => email.text.Trim();
        public string Username => username.text.Trim();
        public string Password => Current == Page.Login ? loginPassword.text : createPassword.text;

        public AccountView(Transform canvas, UnityAction<bool> next, UnityAction google, UnityAction submit)
        {
            navigation = canvas.GetComponent<CafeNavigation>();
            navigation.Back += Back;
            loading = canvas.Find("LoadingPanel").GetComponent<Image>();
            var root = canvas.Find("AccountPanel");
            forms = root.gameObject.AddComponent<CanvasGroup>();
            welcome = root.Find("WelcomePanel");
            login = root.Find("LoginPanel");
            create = root.Find("CreateAccountPanel");
            email = Input(welcome, "EmailInput");
            email.keyboardType = TouchScreenKeyboardType.EmailAddress;
            loginPassword = Input(login, "PasswordInput");
            createPassword = Input(create, "PasswordInput");
            username = Input(create, "UsernameInput");
            usernameHeader = create.Find("UsernameHeader").GetComponent<TMP_Text>();
            passwordHeader = create.Find("PasswordHeader").GetComponent<TMP_Text>();
            // Once auto-focus hides the placeholder, the password still needs
            // a visible label. Keep the current address visible on both pages.
            loginPasswordHeader = Object.Instantiate(passwordHeader, login, false);
            loginPasswordHeader.name = "PasswordHeader";
            loginAddress = Address(login);
            createAddress = Address(create);
            Position(loginPasswordHeader.transform, 262);
            Position(loginPassword.transform, 336);
            Position(usernameHeader.transform, 262);
            Position(username.transform, 336);
            Position(passwordHeader.transform, 418);
            Position(createPassword.transform, 492);
            Position(create.Find("PasswordRules"), 583);

            mailButton = welcome.Find("ContinueEmailButton").GetComponent<Button>();
            otherButton = welcome.Find("ContinueGoogleButton").GetComponent<Button>();
            divider = welcome.Find("SeparationLine").gameObject;
            loginButton = login.Find("LogInButton").GetComponent<Button>();
            createButton = create.Find("CreateAccountButton").GetComponent<Button>();
            var terms = welcome.Find("UserConditionsText").GetComponent<TMP_Text>();
            terms.text = "By joining Cannibal Café, you agree that chats with simulated dates are processed by " +
                "Mater-IA to generate their replies. Chats between players stay out of the AI service.\n\n" +
                "In the event of an unexpected disappearance, our staff will be happy to help, " +
                "provided the missing guest has not already been served. Bon appétit!";
            // Clone only the artwork, before adding any form listeners.
            cancelGoogle = Object.Instantiate(mailButton, welcome);
            cancelGoogle.name = "CancelGoogleButton";
            cancelGoogle.GetComponentInChildren<TMP_Text>(true).text = "Cancel sign-in";
            cancelGoogle.onClick.AddListener(() => cancelAction?.Invoke());
            cancelGoogle.gameObject.SetActive(false);
            if (google == null)
            {
                otherButton.gameObject.SetActive(false);
                var alternate = Object.Instantiate(mailButton, welcome);
                alternate.name = "CreateByEmailButton";
                alternate.image.color = Ink;
                ((RectTransform)alternate.transform).anchoredPosition = ((RectTransform)otherButton.transform).anchoredPosition;
                alternate.GetComponentInChildren<TMP_Text>(true).text = "Create an account";
                alternate.onClick.AddListener(() => next(true));
                otherButton = alternate;
            }
            else otherButton.onClick.AddListener(google);
            mailButton.GetComponentInChildren<TMP_Text>(true).text = google == null
                ? "Log in with e-mail" : "Continue with e-mail address";
            mailButton.onClick.AddListener(() => next(false));
            loginButton.onClick.AddListener(submit);
            createButton.onClick.AddListener(submit);
            void Press(Button button)
            {
                if (!button.isActiveAndEnabled || !button.IsInteractable()) return;
                CafeMotion.Sound(Cue.Tap, .72f);
                CafeMotion.Pop(button.transform, .955f);
                button.onClick.Invoke();
            }
            email.GetComponent<CafeField>().Confirmed = () => Press(mailButton);
            username.GetComponent<CafeField>().Confirmed = () =>
            {
                if (AccountRules.ValidUsername(Username)) navigation.Focus(createPassword);
                else Error("Use a username of 3-20 characters", badName: true);
            };
            loginPassword.GetComponent<CafeField>().Confirmed = () => Press(loginButton);
            createPassword.GetComponent<CafeField>().Confirmed = () => Press(createButton);

            // MainLobby has no visibility or return controls. Reuse its TMP button style.
            linkTemplate = login.Find("LogInButton/ButtonText").GetComponent<TMP_Text>();
            loginToggle = PasswordToggle(loginPassword);
            createToggle = PasswordToggle(createPassword);
            var signup = Link(login, "Create an account", 258, () => Show(Page.Create));
            var existing = Link(create, "Already registered? Log in", 258, () => Show(Page.Login));
            var backLogin = Link(login, "Change e-mail address", 50, Back);
            var backCreate = Link(create, "Change e-mail address", 50, Back);
            welcomeOrder = new Selectable[] { email, mailButton, otherButton };
            loginOrder = new Selectable[] { loginPassword, loginButton, loginToggle.GetComponent<Button>(),
                signup.GetComponent<Button>(), backLogin.GetComponent<Button>() };
            createOrder = new Selectable[] { username, createPassword, createButton, createToggle.GetComponent<Button>(),
                existing.GetComponent<Button>(), backCreate.GetComponent<Button>() };
        }

        static void Position(Transform item, float down)
        {
            var rect = (RectTransform)item;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -down);
        }

        TMP_Text Address(Transform parent)
        {
            var label = Object.Instantiate(usernameHeader, parent, false);
            label.name = "Account address";
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.raycastTarget = false;
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.color = new Color32(93, 65, 81, 255);
            label.fontSize = 42;
            label.rectTransform.sizeDelta = new Vector2(710, 64);
            Position(label.transform, 165);
            return label;
        }

        void Back()
        {
            if (!forms.gameObject.activeInHierarchy || !forms.interactable) return;
            if (cancelAction != null) { cancelAction(); return; }
            if (Current != Page.Welcome) Show(Page.Welcome);
        }

        public void WaitingForGoogle(UnityAction cancel)
        {
            cancelAction = cancel;
            bool waiting = cancel != null;
            email.gameObject.SetActive(!waiting);
            mailButton.gameObject.SetActive(!waiting);
            divider.SetActive(!waiting);
            otherButton.gameObject.SetActive(!waiting);
            cancelGoogle.gameObject.SetActive(waiting);
            navigation.FormOrder = waiting ? new Selectable[] { cancelGoogle } : welcomeOrder;
            Message(waiting ? (CafeNavigation.Desktop ? "Continue in your browser" : "Choose a Google account") : heading, false);
            if (waiting) CafeMotion.Rise(cancelGoogle.transform);
        }

        TMP_InputField Input(Transform panel, string path)
        {
            var field = panel.Find(path).GetComponent<TMP_InputField>();
            field.richText = false;
            field.textComponent.richText = false;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.gameObject.AddComponent<CafeField>().Bind(field, true, advance: panel == welcome);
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
            field.onFocusSelectAll = false;
            TMP_Text text = null;
            text = Link(field.transform, "Show", 0, () =>
            {
                Mask(field, text, field.inputType != TMP_InputField.InputType.Password);
                field.stringPosition = field.text.Length;
                navigation.Focus(field);
            });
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
            navigation.FormOrder = null;
            loading.gameObject.SetActive(false);
            forms.gameObject.SetActive(false);
            email.SetTextWithoutNotify("");
            username.SetTextWithoutNotify("");
            loginAddress.text = createAddress.text = "";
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
            bool back = forms.gameObject.activeSelf && page == Page.Welcome;
            bool change = !forms.gameObject.activeSelf || Current != page;
            Current = page;
            ClearPasswords();
            loading.gameObject.SetActive(false);
            welcome.gameObject.SetActive(page == Page.Welcome);
            login.gameObject.SetActive(page == Page.Login);
            create.gameObject.SetActive(page == Page.Create);
            forms.gameObject.SetActive(true);
            forms.interactable = true;
            navigation.FormOrder = page == Page.Welcome ? welcomeOrder : page == Page.Login ? loginOrder : createOrder;
            var panel = page == Page.Welcome ? welcome : page == Page.Login ? login : create;
            title = panel.Find(page == Page.Welcome ? "WelcomeText" : "HeaderText").GetComponent<TMP_Text>();
            title.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 90);
            title.enableAutoSizing = true;
            title.fontSizeMax = 68;
            title.fontSizeMin = 28;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            heading = page == Page.Welcome ? "Welcome to Cannibal Café" :
                page == Page.Login ? "Welcome back" : "Create your account";
            if (page != Page.Welcome) (page == Page.Login ? loginAddress : createAddress).text = Email;
            Message(heading, false);
            Mark(email, false);
            Mark(loginPassword, false);
            Mark(username, false);
            Mark(createPassword, false);
            if (!change) return;
            if (page != Page.Welcome || back)
                navigation.Focus(page == Page.Create ? username : page == Page.Login ? loginPassword : email);
            CafeMotion.Turn(back ? -1 : 1);
            if (page != Page.Welcome)
            {
                CafeMotion.Rise(title.transform, .08f);
                CafeMotion.Rise((page == Page.Login ? loginAddress : createAddress).transform, .1f, -18, 1);
                CafeMotion.Rise((page == Page.Login ? loginPasswordHeader : usernameHeader).transform, .12f, -18, 1);
                if (page == Page.Create) CafeMotion.Rise(passwordHeader.transform, .16f, -18, 1);
            }
            CafeMotion.Rise(page == Page.Welcome ? email.transform : page == Page.Login ?
                loginPassword.transform : username.transform, .125f);
            if (page == Page.Create) CafeMotion.Rise(createPassword.transform, .16f);
            var action = panel.Find(page == Page.Welcome ? "ContinueEmailButton" :
                page == Page.Login ? "LogInButton" : "CreateAccountButton");
            CafeMotion.Rise(action, .19f);
            if (page == Page.Welcome)
            {
                CafeMotion.Rise(otherButton.transform, .225f);
                CafeMotion.Rise(welcome.Find("UserConditionsText"), .25f, -16, 1);
            }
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
            CafeMotion.Sound(Cue.Pass, .65f);
            if (Current != Page.Welcome) CafeMotion.Pop(title.transform, .94f);
            Mark(email, badEmail);
            Mark(username, badName);
            Mark(Current == Page.Login ? loginPassword : createPassword, badPassword);
            if (badEmail || badName || badPassword)
                navigation.Focus(badEmail ? email : badName ? username :
                    Current == Page.Login ? loginPassword : createPassword);
        }

        void Message(string message, bool invalid)
        {
            if (title == null) return;
            title.text = message;
            title.color = invalid ? Invalid : Ink;
        }

        void Mark(TMP_InputField field, bool invalid)
        {
            field.GetComponent<CafeField>().Invalid = invalid;
            // Do not put red type on the red selection highlight.
            field.textComponent.color = Paper;
            if (field == username) usernameHeader.color = invalid ? Invalid : Ink;
            if (field == loginPassword) loginPasswordHeader.color = invalid ? Invalid : Ink;
            if (field == createPassword) passwordHeader.color = invalid ? Invalid : Ink;
        }
    }
}
