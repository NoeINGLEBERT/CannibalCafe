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

        private void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            panels = new[]
            {
                (RectTransform)transform.Find("AccountPanel"),
                (RectTransform)transform.Find("MainMenuPanel"),
                (RectTransform)transform.Find("SpeedEatingPanel")
            };
            var background = gameObject.AddComponent<Image>();
            background.raycastTarget = false;
            background.color = DinnerUI.Ink;
            FitScreen();
        }

        private void Start()
        {
            var account = gameObject.AddComponent<AccountFlow>();
            var network = gameObject.AddComponent<DiningNetwork>();
            var menu = new DiningMenu(transform, network.Host, network.Join, () =>
            {
                network.Logout();
                account.Logout();
            });
            network.Initialize(menu, CreateView(), relay);
            account.Initialize(transform, network.Login);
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

        private void FitScreen()
        {
            screen = new Vector2Int(Screen.width, Screen.height);
            safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) return;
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
                panel.sizeDelta = new Vector2(780, panel == panels[0] ? 1593 : safe.height / scale);
            }
        }
    }
}
