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
        private RectTransform welcome, login, create, banner;
        private RectTransform activeForm;
        internal Material Surface { get; private set; }
        internal Material Thumbnail { get; private set; }
        private Image photo;
        private Material photoMaterial;
        private float phase;
        private static readonly int Lens = Shader.PropertyToID("_Lens");
        private static readonly int LightPosition = Shader.PropertyToID("_Light");
        private Transform chat;
        private RectTransform reveal, victory, joinShade;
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
            gameObject.AddComponent<CafeNavigation>();
            welcome = (RectTransform)panels[0].Find("WelcomePanel");
            login = (RectTransform)panels[0].Find("LoginPanel");
            create = (RectTransform)panels[0].Find("CreateAccountPanel");
            chat = panels[2].Find("ChatPanel");
            reveal = (RectTransform)chat.Find("RevealPanel");
            // Both the order window and its invitation copy share this inset.
            var border = (RectTransform)panels[2].Find("OrderPanel/OrderPopUp/Border");
            border.offsetMin = Vector2.one * 10;
            border.offsetMax = Vector2.one * -10;
            victory = (RectTransform)panels[2].Find("VictoryPanel");
            if (!victory.TryGetComponent(out victoryClip))
                victoryClip = victory.gameObject.AddComponent<RectMask2D>();

            // Separate the photograph from the form. It can bleed under a cutout while
            // the text, controls and navigation remain inside the safe area.
            var original = panels[0].GetComponent<Image>();
            banner = CafeMotion.Paper(transform, "Welcome photograph", DinnerUI.Ink);
            banner.SetAsFirstSibling();
            banner.gameObject.AddComponent<RectMask2D>();
            photo = CafeMotion.Paper(banner, "Artwork", Color.white).GetComponent<Image>();
            photo.sprite = original.sprite;
            original.enabled = false;
            var shader = Resources.Load<Shader>("CafeSurface");
            if (shader && shader.isSupported)
            {
                GetComponent<Canvas>().additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
                Surface = new Material(shader);
                Surface.SetColor("_Accent", DinnerUI.Red);
                Thumbnail = new Material(shader);
                Thumbnail.EnableKeyword("CAFE_THUMBNAIL");
                photoMaterial = new Material(shader);
                photoMaterial.EnableKeyword("CAFE_PHOTO");
            }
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
            var page = welcome.gameObject.activeInHierarchy ? welcome : login.gameObject.activeInHierarchy ? login :
                create.gameObject.activeInHierarchy ? create : null;
            bool visible = page != null;
            if (banner.gameObject.activeSelf != visible) banner.gameObject.SetActive(visible);
            if (activeForm != page)
            {
                activeForm = page;
                if (visible) FrameBanner(page);
            }
            if (visible && photoMaterial)
            {
                if (!CafeMotion.Reduced)
                {
                    // Closed twelve-second path, with two slower swells. Preserve
                    // the phase across page changes and app backgrounding.
                    phase = Mathf.Repeat(phase + Mathf.Min(Time.unscaledDeltaTime, .06f), 12);
                    Illuminate(phase);
                }
                else if (photo.material == photoMaterial) photo.material = null;
            }
            bool cream = panels[0].gameObject.activeSelf || panels[1].gameObject.activeSelf ||
                         (chat.gameObject.activeInHierarchy && !reveal.gameObject.activeSelf) ||
                         victory.gameObject.activeInHierarchy;
            paper.color = cream ? DinnerUI.Cream : DinnerUI.Ink;
        }

        internal void Illuminate(float seconds)
        {
            float t = Mathf.Repeat(seconds, 12) * (Mathf.PI / 6);
            float breath = .5f - .5f * Mathf.Cos(2 * t);
            photoMaterial.SetVector(Lens, new Vector4(.019f * Mathf.Sin(t), .021f * Mathf.Cos(t),
                .95f - .052f * breath, breath));
            photoMaterial.SetVector(LightPosition, new Vector4(.52f + .37f * Mathf.Cos(t),
                .49f + .125f * Mathf.Sin(2 * t + .7f), 0, 0));
            if (photo.material != photoMaterial) photo.material = photoMaterial;
        }

        private void OnDestroy()
        {
            if (Surface) Destroy(Surface);
            if (Thumbnail) Destroy(Thumbnail);
            if (photoMaterial) Destroy(photoMaterial);
        }

        private void FrameBanner(RectTransform page)
        {
            if (screen.y <= 0) return;
            float edge = safe.yMax + page.offsetMax.y * scaler.scaleFactor;
            banner.anchorMin = new Vector2(0, edge / screen.y);
            banner.offsetMin = Vector2.zero;
            banner.offsetMax = Vector2.zero;
        }

        internal void FitJoinShade(RectTransform shade)
        {
            joinShade = shade;
            ExtendOverlays();
        }

        private void ExtendOverlays()
        {
            // Allow extra space on either side of an asymmetric cutout. The
            // invitation remains centred within the same safe column as the menu.
            float scale = scaler.scaleFactor;
            float width = 2 * Mathf.Max(safe.center.x, screen.x - safe.center.x) / scale + 4;
            float height = Mathf.Max(safe.yMin, screen.y - safe.yMax) / scale + 2;
            var bleed = new Vector2(width - 780, 2 * height);
            reveal.sizeDelta = bleed;
            if (joinShade) joinShade.sizeDelta = bleed;
            victory.sizeDelta = new Vector2(Mathf.Min(width, 1050) - 780, 0);
            victoryClip.padding = new Vector4(0, 0, 0, -height);
            foreach (Transform panel in panels[2])
            {
                if (panel.Find("BackgroundGradient") is RectTransform gradient)
                    gradient.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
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
            // Compact crops on the password and sign-up pages keep the fields
            // above the soft keyboard and make room for their persistent labels.
            float extra = Mathf.Max(0, safe.height / scale - 1593);
            welcome.offsetMax = Vector2.down * (540 + .48f * extra);
            login.offsetMax = Vector2.down * (360 + .42f * extra);
            create.offsetMax = Vector2.down * (184 + .32f * extra);
            FrameBanner(activeForm ? activeForm : welcome);
            ExtendOverlays();
        }
    }
}
