using System;
using System.Collections;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;
using UnityEngine.Scripting;
using Page = CannibalCafe.SpeedEating.AccountView.Page;

namespace CannibalCafe.SpeedEating
{
    public sealed class AccountFlow : MonoBehaviour
    {
        AccountView view;
        Action<string, string> signedIn;
        PlayFabClientInstanceAPI pending;
        GoogleIdentity google;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        GoogleDesktop desktop;
#endif
        string googleRequest;
        float deadline;
        bool restoring;

        public void Initialize(Transform canvas, Action<string, string> signedIn)
        {
            this.signedIn = signedIn;
            google = GoogleIdentity.Load();
            view = new AccountView(canvas, ContinueEmail, google == null ? null : ContinueGoogle, Submit);
            StartCoroutine(Restore());
        }

        IEnumerator Restore()
        {
            var ticket = SessionTicketStore.Load();
            view.Loading(!string.IsNullOrEmpty(ticket));
            yield return CafeSplash.Open(transform, !string.IsNullOrEmpty(ticket));
            if (string.IsNullOrEmpty(ticket))
            {
                view.Show(Page.Welcome);
                yield break;
            }
            restoring = true;
            Request(client =>
            {
                client.authenticationContext.ClientSessionTicket = ticket;
                client.GetAccountInfo(new GetAccountInfoRequest(),
                    result =>
                    {
                        if (!Active(client)) return;
                        client.authenticationContext.PlayFabId = result.AccountInfo?.PlayFabId;
                        Complete(client, DisplayName(result.AccountInfo));
                    }, error => Failure(client, error));
            });
        }

        public void Logout()
        {
            StopAllCoroutines();
            ResetRequest();
            SessionTicketStore.Clear();
            PlayFabClientAPI.ForgetAllCredentials();
            if (google != null) GoogleIdentity.SignOut();
            view.Hide();
            view.Show(Page.Welcome);
        }

        void ContinueEmail(bool create)
        {
            if (pending != null || googleRequest != null || view.Current != Page.Welcome) return;
            if (!AccountRules.ValidEmail(view.Email))
            {
                view.Error("Enter a valid e-mail address", badEmail: true);
                return;
            }
            // PlayFab does not permit anonymous GetAccountInfo. Never probe with a fake password.
            view.Show(create || (google != null && !SessionTicketStore.Recognizes(view.Email))
                ? Page.Create : Page.Login);
        }

        void Submit()
        {
            if (pending != null || googleRequest != null || view.Current == Page.Welcome) return;
            string email = view.Email;
            if (view.Current == Page.Login)
            {
                if (string.IsNullOrEmpty(view.Password))
                {
                    view.Error("Enter your password", badPassword: true);
                    return;
                }
                Request(client => client.LoginWithEmailAddress(new LoginWithEmailAddressRequest
                {
                    Email = email, Password = view.Password,
                    InfoRequestParameters = new GetPlayerCombinedInfoRequestParams { GetUserAccountInfo = true }
                }, result => Complete(client, DisplayName(result.InfoResultPayload?.AccountInfo), email),
                    error => Failure(client, error)));
                return;
            }

            string username = view.Username;
            bool badName = !AccountRules.ValidUsername(username);
            bool badPassword = !AccountRules.ValidPassword(view.Password);
            if (badName || badPassword)
            {
                view.Error(badName ? "Use a username of 3-20 characters" : "Check the password rules",
                    badName, badPassword);
                return;
            }
            Request(client => client.RegisterPlayFabUser(new RegisterPlayFabUserRequest
            {
                Username = username, DisplayName = username,
                Email = email, Password = view.Password
            }, result => Complete(client, result.Username ?? username, email),
                error => Failure(client, error)));
        }

        void ContinueGoogle()
        {
            if (google == null || pending != null || googleRequest != null || view.Current != Page.Welcome) return;
            googleRequest = Guid.NewGuid().ToString("N");
            deadline = Time.realtimeSinceStartup + 120;
            view.WaitingForGoogle(EndGoogle);
            try
            {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                desktop = new GoogleDesktop(google.desktopClientId);
                Application.OpenURL(desktop.Begin());
#else
                if (!google.StartMobile(gameObject.name, googleRequest))
                    Failed("Could not start Google sign-in");
#endif
            }
            catch (Exception) { Failed("Could not start Google sign-in"); }
        }

        void EndGoogle()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            desktop?.Dispose();
            desktop = null;
#endif
            if (googleRequest != null) view.WaitingForGoogle(null);
            googleRequest = null;
        }

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        [Preserve] // Called by UnitySendMessage from both native sign-in bridges.
        public void OnGoogleIdentity(string value)
        {
            if (googleRequest == null || value == null ||
                !value.StartsWith(googleRequest + ":", StringComparison.Ordinal)) return;
            UseGoogleToken(value.Substring(googleRequest.Length + 1));
        }
#endif

        void UseGoogleToken(string token)
        {
            EndGoogle();
            if (string.IsNullOrEmpty(token))
            {
                Failed("Google sign-in did not finish");
                return;
            }
            Request(client => client.LoginWithOpenIdConnect(new LoginWithOpenIdConnectRequest
            {
                CreateAccount = true, ConnectionId = google.Connection, IdToken = token,
                InfoRequestParameters = new GetPlayerCombinedInfoRequestParams { GetUserAccountInfo = true }
            }, result => Complete(client, DisplayName(result.InfoResultPayload?.AccountInfo)),
                error => Failure(client, error)));
        }

        // Per-request contexts prevent late callbacks from replacing a more recent session.
        void Request(Action<PlayFabClientInstanceAPI> send)
        {
            if (!restoring) view.Busy();
            pending = new PlayFabClientInstanceAPI();
            deadline = Time.realtimeSinceStartup + 30;
            try { send(pending); }
            catch (Exception) { Failed("Sign-in unavailable. Please try again."); }
        }

        void Update()
        {
            if ((pending != null || googleRequest != null) && Time.realtimeSinceStartup >= deadline)
            {
                Failed("Connection timed out. Please try again.");
                return;
            }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (desktop == null) return;
            try
            {
                if (!desktop.Poll(out var token, out var error)) return;
                if (error != null) Failed(error);
                else UseGoogleToken(token);
            }
            catch (Exception) { Failed("Google sign-in interrupted. Try again."); }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        void OnDestroy() => desktop?.Dispose();
#endif

        void ResetRequest()
        {
            restoring = false;
            EndGoogle();
            pending = null;
        }

        bool Active(PlayFabClientInstanceAPI client) => this != null && pending == client;

        static string DisplayName(UserAccountInfo info) => info?.TitleInfo?.DisplayName ?? info?.Username;

        void Complete(PlayFabClientInstanceAPI client, string name, string email = null)
        {
            if (!Active(client)) return;
            var context = client.authenticationContext;
            string id = context.PlayFabId;
            if (string.IsNullOrEmpty(id) || !context.IsClientLoggedIn())
            {
                Failed("Sign in again to continue");
                return;
            }
            if (!restoring) SessionTicketStore.Save(context.ClientSessionTicket, email);
            PlayFabSettings.staticPlayer.CopyFrom(context);
            ResetRequest();
            view.Hide();
            // Never disclose a Google e-mail or real name in public Photon rooms.
            if (string.IsNullOrWhiteSpace(name)) name = "Diner " + id.Substring(0, Math.Min(5, id.Length));
            signedIn(id, name);
        }

        void Failed(string message)
        {
            if (restoring) view.Show(Page.Welcome);
            ResetRequest();
            view.Error(message);
        }

        void Failure(PlayFabClientInstanceAPI client, PlayFabError error)
        {
            if (!Active(client)) return;
            if (restoring)
            {
                if (error.Error == PlayFabErrorCode.InvalidSessionTicket || error.HttpCode == 401 ||
                    error.Error == PlayFabErrorCode.NotAuthenticated)
                    SessionTicketStore.Clear();
                Failed("Please sign in again");
                return;
            }
            if (view.Current == Page.Welcome)
            {
                Failed("Google sign-in failed. Try again or use e-mail.");
                return;
            }
            ResetRequest();
            switch (error.Error)
            {
                case PlayFabErrorCode.InvalidParams:
                    if (error.ErrorDetails?.ContainsKey("Email") == true)
                    {
                        view.Show(Page.Welcome);
                        view.Error("Check your e-mail address", badEmail: true);
                        break;
                    }
                    view.Error("Check the highlighted fields",
                        badName: view.Current == Page.Create && error.ErrorDetails?.ContainsKey("Password") != true,
                        badPassword: view.Current == Page.Login || error.ErrorDetails?.ContainsKey("Password") == true);
                    break;
                case PlayFabErrorCode.EmailAddressNotAvailable:
                case PlayFabErrorCode.DuplicateEmail:
                    view.Show(Page.Login);
                    view.Error("Already registered. Log in to continue.");
                    break;
                case PlayFabErrorCode.InvalidEmailAddress:
                    view.Show(Page.Welcome);
                    view.Error("Check your e-mail address", badEmail: true);
                    break;
                case PlayFabErrorCode.AccountNotFound:
                case PlayFabErrorCode.InvalidEmailOrPassword:
                case PlayFabErrorCode.InvalidUsernameOrPassword:
                    view.Error("Check your e-mail and password", badPassword: true);
                    break;
                case PlayFabErrorCode.InvalidPassword:
                    view.Error("Check your password", badPassword: true);
                    break;
                case PlayFabErrorCode.InvalidUsername:
                case PlayFabErrorCode.UsernameNotAvailable:
                case PlayFabErrorCode.DuplicateUsername:
                case PlayFabErrorCode.NameNotAvailable:
                case PlayFabErrorCode.ProfaneDisplayName:
                    view.Error("Try a different username", badName: true);
                    break;
                case PlayFabErrorCode.ConnectionError:
                    view.Error("Check your connection and try again");
                    break;
                default:
                    view.Error("Unable to sign in. Please try again.");
                    break;
            }
        }
    }
}
