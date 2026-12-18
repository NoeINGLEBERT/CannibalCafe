using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    // One continuous pour for six asynchronously generated cards. Resume at the
    // current level, even when several results arrive together on a slow phone.
    internal sealed class CafeGlass : MonoBehaviour
    {
        const float Impact = .221f; // attack of the authored GlassClink recording
        static readonly int Fill = Shader.PropertyToID("_Fill");
        static readonly int Wave = Shader.PropertyToID("_WaveAmplitude");
        Material wine;
        AudioSource pour;
        float progress, target, amplitude, sinceFull = -1;
        public bool Settled => sinceFull >= .58f;

        internal static CafeGlass Create(Transform lobby)
        {
            var empty = DinnerUI.At<Image>(lobby, "Glass");
            var liquid = DinnerUI.At<Image>(lobby, "GlassFill");
            var holder = new GameObject("Goblet", typeof(RectTransform), typeof(CafeGlass));
            var rect = (RectTransform)holder.transform;
            rect.SetParent(lobby, false);
            rect.SetSiblingIndex(Mathf.Min(empty.transform.GetSiblingIndex(), liquid.transform.GetSiblingIndex()));
            rect.anchorMin = rect.anchorMax = empty.rectTransform.anchorMin;
            rect.anchoredPosition = empty.rectTransform.anchoredPosition;
            rect.sizeDelta = empty.rectTransform.sizeDelta;
            foreach (var layer in new[] { liquid, empty })
            {
                layer.raycastTarget = false;
                layer.color = new Color(layer.color.r, layer.color.g, layer.color.b, layer == empty ? .58f : .91f);
                var r = layer.rectTransform;
                r.SetParent(rect, false);
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
            }
            var glass = holder.GetComponent<CafeGlass>();
            liquid.material = glass.wine = new Material(liquid.material);
            glass.amplitude = glass.wine.GetFloat(Wave);
            var audio = glass.pour = holder.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0;
            audio.volume = 0;
            audio.clip = Resources.Load<AudioClip>("Cafe/Pour");
            glass.ResetLevel();
            return glass;
        }

        internal void ResetLevel()
        {
            pour.Stop();
            pour.volume = 0;
            sinceFull = -1;
            progress = target = 0;
            wine.SetFloat(Fill, 0);
            wine.SetFloat(Wave, CafeMotion.Reduced ? 0 : amplitude);
            transform.localRotation = Quaternion.identity;
        }

        internal void Level(int cards) =>
            target = Mathf.Max(target, Mathf.Clamp01(cards / (float)DinnerMatch.Population));

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (progress < target)
            {
                float duration = pour.clip ? pour.clip.length : 2.4f;
                float gain = CafeMotion.EffectGain * .54f;
                if (gain > 0 && !pour.isPlaying && pour.clip && progress < .99f)
                {
                    pour.volume = 0;
                    pour.timeSamples = Mathf.FloorToInt(progress * pour.clip.samples);
                    pour.Play();
                }
                progress = Mathf.MoveTowards(progress, target, dt / duration);
                wine.SetFloat(Fill, progress);
                float tail = Mathf.Clamp01((target - progress) * duration / .07f);
                pour.volume = Mathf.MoveTowards(pour.volume, gain * tail, dt * 13);
                if (progress >= 1)
                {
                    sinceFull = 0;
                    CafeMotion.Sound(Cue.Clink);
                }
            }
            if (progress >= target && pour.isPlaying) pour.Stop();
            if (sinceFull < 0 || Settled) return;

            // Both layers pivot together. A small lift into the clink, then a
            // damped counter-swing and a ripple that settles back to the idle wave.
            sinceFull += dt;
            if (CafeMotion.Reduced) return;
            float t = Mathf.Clamp01((sinceFull - Impact) / (.58f - Impact));
            float tilt = sinceFull < Impact ? Mathf.SmoothStep(0, -3.1f, sinceFull / Impact)
                : -3.1f * Mathf.Cos(t * Mathf.PI * 3) * (1 - t) * (1 - t);
            transform.localRotation = Quaternion.Euler(0, 0, tilt);
            wine.SetFloat(Wave, amplitude * (1 + Mathf.Sin(t * Mathf.PI) * .75f));
        }

        void OnDestroy()
        {
            if (wine) Destroy(wine);
        }
    }
}
