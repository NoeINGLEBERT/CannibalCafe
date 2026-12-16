using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CannibalCafe.SpeedEating
{
    internal static class DinnerUI
    {
        internal static readonly Color Ink = new Color32(33, 1, 36, 255);
        internal static readonly Color Red = new Color32(217, 42, 64, 255);
        internal static readonly Color Cream = new Color32(242, 242, 230, 255);

        internal static T At<T>(Transform parent, string path) where T : Component
        {
            Transform child = parent.Find(path);
            if (child && child.TryGetComponent<T>(out var component)) return component;
            throw new InvalidOperationException($"Missing {typeof(T).Name} on {parent.name}/{path}");
        }

        internal static CanvasGroup Group(Transform target) =>
            target.TryGetComponent<CanvasGroup>(out var group) ? group : target.gameObject.AddComponent<CanvasGroup>();

        internal static TMP_Text Label(Transform parent, string path, string value)
        {
            var label = At<TMP_Text>(parent, path);
            label.richText = false;
            label.parseCtrlCharacters = false;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.enableAutoSizing = true;
            }
            label.text = value;
            return label;
        }

        internal static void Clear(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }

        internal static IEnumerator Tween(float duration, Action<float> draw)
        {
            for (float elapsed = 0; !CafeMotion.Reduced && elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                draw(Mathf.SmoothStep(0, 1, elapsed / duration));
                yield return null;
            }
            draw(1);
        }

        // Portraits can arrive from the room. Keep a malformed index from blocking a phase.
        internal static void Portrait(Transform parent, DatingProfile profile, bool thumbnail = false)
        {
            var renderer = At<PortraitRenderer>(parent, "Portrait");
            renderer.gameObject.SetActive(profile != null);
            if (profile == null) return;
            try
            {
                renderer.RenderFull(profile.portrait);
            }
            catch (Exception ex) when (ex is IndexOutOfRangeException || ex is ArgumentOutOfRangeException)
            {
                renderer.Render(default, PortraitRenderMode.Default);
                Debug.LogWarning("Invalid portrait indices, showing the default portrait.");
            }
            if (thumbnail) CafeThumbnail.Bind(renderer);
        }
    }
}
