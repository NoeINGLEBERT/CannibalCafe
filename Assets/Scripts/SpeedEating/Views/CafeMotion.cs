using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    internal enum Cue { Open, Tap, Page, Paper, Key, Sent, Received, Like, Pass, Time, Confirm, Finale, Clink }

    // One unscaled UI clock for the active café. No tweens or audio sources survive a scene change.
    internal sealed class CafeMotion : MonoBehaviour
    {
        sealed class Move
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Vector2 from, applied;
            public Vector3 scale;
            public float start, duration, zoom;
            public bool bounce;

            public void Draw(float t)
            {
                if (!rect) return;
                float eased = 1 - Mathf.Pow(1 - t, 3);
                float settle = bounce ? 1 + 2.45f * Mathf.Pow(t - 1, 3) + 1.45f * (t - 1) * (t - 1) : eased;
                var offset = from * (1 - eased);
                // Only move free anchors. A LayoutGroup owns the position of its direct children.
                if (from != Vector2.zero) rect.anchoredPosition += offset - applied;
                applied = offset;
                rect.localScale = scale * Mathf.LerpUnclamped(zoom, 1, settle);
                if (group) group.alpha = Mathf.Clamp01(t * 1.8f);
            }
        }

        const string Quiet = "Cafe.SoundOff", Still = "Cafe.ReducedMotion";
        const string MusicKey = "Cafe.MusicVolume", EffectsKey = "Cafe.EffectsVolume";
        static CafeMotion instance;
        readonly List<Move> moves = new();
        readonly Dictionary<Cue, AudioClip> clips = new();
        readonly Dictionary<Cue, float> played = new();
        AudioSource source, score;
        float saveAt;
        bool paused;
        RectTransform curtain;
        float curtainAt;
        int direction;

        internal static bool Muted { get; private set; }
        internal static int Music { get; private set; }
        internal static int Effects { get; private set; }
        internal static bool Reduced { get; private set; }

        internal void Initialize(AudioClip clink)
        {
            instance = this;
            Muted = PlayerPrefs.GetInt(Quiet) == 1;
            Music = Mathf.Clamp(PlayerPrefs.GetInt(MusicKey, 40), 0, 100);
            Effects = Mathf.Clamp(PlayerPrefs.GetInt(EffectsKey, 90), 0, 100);
            Reduced = PlayerPrefs.GetInt(Still) == 1;
#if CANNIBALCAFE_TEST_PLAYER && UNITY_STANDALONE_WIN
            // Exercise the alternate setting without changing the user's preferences.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cafeStill") >= 0) Reduced = true;
#endif
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.volume = Gain(Effects);
            if (!FindFirstObjectByType<AudioListener>()) gameObject.AddComponent<AudioListener>();
            foreach (var clip in Resources.LoadAll<AudioClip>("Cafe"))
                if (Enum.TryParse(clip.name, out Cue cue)) clips[cue] = clip;
            clips[Cue.Clink] = clink;

            // A single stereo loop spans the splash, menus and every round. Let the
            // audio engine loop by sample, independently of rendering and network time.
            score = gameObject.AddComponent<AudioSource>();
            score.playOnAwake = false;
            score.spatialBlend = 0;
            score.loop = true;
            score.volume = 0;
            score.clip = Resources.Load<AudioClip>("CafeScore");
            if (score.clip && !AudioListener.pause) score.Play();

            curtain = Paper(transform, "Page turn", DinnerUI.Ink);
            var edge = Paper(curtain, "Binding", DinnerUI.Red);
            edge.anchorMax = Vector2.up;
            edge.sizeDelta = new Vector2(17, 0);
            var seam = Paper(curtain, "Rule", new Color32(237, 167, 130, 195));
            seam.anchorMax = Vector2.up;
            seam.sizeDelta = new Vector2(2, 0);
            seam.anchoredPosition = new Vector2(22, 0);
            curtain.gameObject.SetActive(false);
        }

        internal static RectTransform Paper(Transform parent, string name, Color color)
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            graphic.raycastTarget = false;
            graphic.color = color;
            var rect = graphic.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        internal static void Sound(Cue cue, float gain = 1)
        {
            var player = instance;
            if (!player || Muted || Effects == 0 || player.paused || AudioListener.pause ||
                !player.clips.TryGetValue(cue, out var clip) || !clip) return;
            float now = Time.unscaledTime;
            if (player.played.TryGetValue(cue, out float last) &&
                now - last < (cue == Cue.Key ? .16f : cue == Cue.Tap ? .06f : .095f)) return;
            player.played[cue] = now;
            player.source.PlayOneShot(clip, gain * (cue == Cue.Clink ? 1f : .82f));
        }

        internal static void ToggleSound()
        {
            Muted = !Muted;
#if !CANNIBALCAFE_TEST_PLAYER
            PlayerPrefs.SetInt(Quiet, Muted ? 1 : 0);
            PlayerPrefs.Save();
#endif
            if (Muted) instance.source.Stop();
            else Sound(Cue.Confirm);
        }

        internal static float EffectGain => !instance || Muted || instance.paused || AudioListener.pause
            ? 0f : Gain(Effects);

        static float Gain(int percent) => percent * percent * .0001f;

        internal static void SetVolume(bool music, int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            if (music) Music = percent;
            else
            {
                Effects = percent;
                instance.source.volume = Gain(Effects);
                if (Effects == 0) instance.source.Stop();
            }
#if !CANNIBALCAFE_TEST_PLAYER
            PlayerPrefs.SetInt(music ? MusicKey : EffectsKey, percent);
            // Avoid a synchronous disk write on every single drag event.
            instance.saveAt = Time.unscaledTime + .45f;
#endif
        }

        void SaveVolume()
        {
            if (saveAt <= 0) return;
            PlayerPrefs.Save();
            saveAt = 0;
        }

        void OnApplicationPause(bool background)
        {
            if (background) SaveVolume();
            if (!score || paused == background) return;
            paused = background;
            if (background)
            {
                source.Stop();
                score.Pause();
                score.volume = 0;
            }
            else if (!AudioListener.pause) score.UnPause();
        }

        internal static void ToggleMotion()
        {
            Reduced = !Reduced;
            PlayerPrefs.SetInt(Still, Reduced ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal static void Bind(Transform root)
        {
            CafeContour.Bind(root);
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                if (!button.TryGetComponent<CafePress>(out _)) button.gameObject.AddComponent<CafePress>();
        }

        // A dark menu cover with a crimson binding sweeps away as the next page lands.
        internal static void Turn(int sign = 1, Cue cue = Cue.Page)
        {
            Sound(cue);
            if (!instance || Reduced) return;
            var sheet = instance.curtain;
            sheet.SetAsLastSibling();
            sheet.gameObject.SetActive(true);
            instance.direction = sign;
            sheet.localScale = new Vector3(sign, 1, 1);
            sheet.anchoredPosition = Vector2.zero;
            instance.curtainAt = Time.unscaledTime;
        }

        internal static void Rise(Transform target, float delay = 0, float y = -38, float zoom = .97f,
            float duration = .32f, float x = 0, bool bounce = false, bool fade = true)
        {
            if (!instance || !target || !target.gameObject.activeInHierarchy) return;
            var rect = (RectTransform)target;
            instance.Finish(rect);
            if (Reduced) return;
            var move = new Move
            {
                rect = rect, group = fade ? DinnerUI.Group(rect) : null,
                start = Time.unscaledTime + delay, duration = duration, scale = rect.localScale,
                zoom = zoom, from = new Vector2(x, y), bounce = bounce
            };
            move.Draw(0);
            instance.moves.Add(move);
        }

        internal static void Pop(Transform target, float zoom = .78f) =>
            Rise(target, 0, 0, zoom, .25f, bounce: true, fade: false);

        void Finish(RectTransform target)
        {
            for (int i = moves.Count - 1; i >= 0; --i)
            {
                if (moves[i].rect != target) continue;
                moves[i].Draw(1);
                moves.RemoveAt(i);
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (saveAt > 0 && now >= saveAt) SaveVolume();
            float target = Muted || paused ? 0 : Gain(Music);
            if (score.volume != target)
                score.volume = Mathf.MoveTowards(score.volume, target,
                    Time.unscaledDeltaTime * (now < 1 ? .35f : 5f));
            if (curtain.gameObject.activeSelf)
            {
                float t = Mathf.Clamp01((now - curtainAt) / .32f);
                if (Reduced || t >= 1) curtain.gameObject.SetActive(false);
                else curtain.anchoredPosition = Vector2.right * direction * (curtain.rect.width + 30) * Mathf.SmoothStep(0, 1, t);
            }
            for (int i = moves.Count - 1; i >= 0; --i)
            {
                var move = moves[i];
                float t = Reduced || !move.rect || !move.rect.gameObject.activeInHierarchy
                    ? 1 : Mathf.Clamp01((now - move.start) / move.duration);
                move.Draw(t);
                if (t >= 1) moves.RemoveAt(i);
            }
        }

        void OnDestroy()
        {
            SaveVolume();
            if (instance == this) instance = null;
        }
    }
}
