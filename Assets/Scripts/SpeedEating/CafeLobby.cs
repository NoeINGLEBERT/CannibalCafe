using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler))]
    public sealed class CafeLobby : MonoBehaviour
    {
        [SerializeField] private OpenRouterChat relay;
        [SerializeField] private GameObject sent, received, contact, checkRound;
        [SerializeField] private AudioClip clink;
        [SerializeField] private Sprite locked, liked, disliked;

        private RectTransform[] panels;
        private Rect safe;
        private Vector2Int screen;
        private CanvasScaler scaler;
        private Image paper;
        private RectTransform welcome, banner;
        private Transform chat;
        private RectTransform reveal, victory;
        private RectMask2D victoryClip;

        private void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            panels = new[]
            {
                (RectTransform)transform.Find("AccountPanel"),
                (RectTransform)transform.Find("MainMenuPanel"),
                (RectTransform)transform.Find("SpeedEatingPanel")
            };
            Application.runInBackground = true;
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
            paper = gameObject.AddComponent<Image>();
            paper.raycastTarget = false;
            paper.color = DinnerUI.Ink;
            gameObject.AddComponent<CafeMotion>().Initialize(clink);
            welcome = (RectTransform)panels[0].Find("WelcomePanel");
            chat = panels[2].Find("ChatPanel");
            reveal = (RectTransform)chat.Find("RevealPanel");
            victory = (RectTransform)panels[2].Find("VictoryPanel");
            if (!victory.TryGetComponent(out victoryClip))
                victoryClip = victory.gameObject.AddComponent<RectMask2D>();

            // Separate the photograph from the form. It can bleed under a cutout while
            // the text, controls and navigation remain inside the safe area.
            var original = panels[0].GetComponent<Image>();
            banner = CafeMotion.Paper(transform, "Welcome photograph", DinnerUI.Ink);
            banner.SetAsFirstSibling();
            banner.gameObject.AddComponent<RectMask2D>();
            var photo = CafeMotion.Paper(banner, "Artwork", Color.white).GetComponent<Image>();
            photo.sprite = original.sprite;
            original.enabled = false;
            var ratio = photo.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectRatio = photo.sprite.rect.width / photo.sprite.rect.height;
            ratio.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

            // The authored nine-slice is rounded. Only controls should have corner radii.
            foreach (Transform root in panels)
            {
                Square(root);
                foreach (Transform child in root)
                {
                    if (child is RectTransform rect && rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one)
                        Square(child);
                }
            }
            Square(reveal);
            FitScreen();
        }

        static void Square(Transform target)
        {
            if (target.TryGetComponent<Image>(out var image) && image.type == Image.Type.Sliced)
                image.sprite = null;
        }

        private void Start()
        {
#if !CANNIBALCAFE_TEST_PLAYER
            var account = gameObject.AddComponent<AccountFlow>();
            var network = gameObject.AddComponent<DiningNetwork>();
            var menu = new DiningMenu(transform, network.Host, network.Join, () =>
            {
                network.Logout();
                account.Logout();
            });
            network.Initialize(menu, CreateView(), relay);
            account.Initialize(transform, network.Login);
            CafeMotion.Bind(transform);
#endif
        }

        internal DinnerView CreateView()
        {
            var view = gameObject.AddComponent<DinnerView>();
            view.Initialize(transform, sent, received, contact, checkRound, clink, locked, liked, disliked);
            return view;
        }

        private void Update()
        {
            if (Screen.width != screen.x || Screen.height != screen.y || safe != Screen.safeArea)
                FitScreen();
        }

        private void LateUpdate()
        {
            bool photo = welcome.gameObject.activeInHierarchy;
            if (banner.gameObject.activeSelf != photo) banner.gameObject.SetActive(photo);
            bool light = panels[0].gameObject.activeSelf || panels[1].gameObject.activeSelf ||
                         (chat.gameObject.activeInHierarchy && !reveal.gameObject.activeSelf) ||
                         victory.gameObject.activeInHierarchy;
            paper.color = light ? DinnerUI.Cream : DinnerUI.Ink;
        }

        private void FitScreen()
        {
            screen = new Vector2Int(Screen.width, Screen.height);
            safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0 || screen.x <= 0 || screen.y <= 0) return;
            // Keep the authored portrait layout on wide screens without cropping the navigation.
            float scale = Mathf.Min(safe.width / 780f, safe.height / 1593f);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = scale;
            var center = new Vector2(safe.center.x / screen.x, safe.center.y / screen.y);
            foreach (var panel in panels)
            {
                panel.anchorMin = panel.anchorMax = center;
                panel.pivot = Vector2.one * .5f;
                panel.anchoredPosition = Vector2.zero;
                panel.sizeDelta = new Vector2(780, safe.height / scale);
            }
            float header = 540 + .48f * Mathf.Max(0, safe.height / scale - 1593);
            welcome.offsetMax = new Vector2(0, -header);
            banner.anchorMin = new Vector2(0, (safe.yMax - header * scale) / screen.y);
            banner.offsetMin = Vector2.zero;
            banner.offsetMax = Vector2.zero;
            // The chat gradient can extend past the controls, including when a
            // tablet or a desktop window has space on either side. Its cover must
            // reach at least as far, without stretching the profile or its timer.
            float fullWidth = 2 * Mathf.Max(safe.center.x, screen.x - safe.center.x) / scale + 4;
            float overscan = Mathf.Max(safe.yMin, screen.y - safe.yMax) / scale + 2;
            reveal.sizeDelta = new Vector2(fullWidth - 780, 2 * overscan);
            // Extend the winning portrait to the sides on short phones and under
            // the cutout. Keep the title and the return button inside the safe area.
            victory.sizeDelta = new Vector2(Mathf.Min(fullWidth, 1050) - 780, 0);
            victoryClip.padding = new Vector4(0, 0, 0, -overscan);
            foreach (Transform panel in panels[2])
            {
                if (panel.Find("BackgroundGradient") is RectTransform gradient)
                    gradient.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fullWidth);
            }
        }
    }
}
