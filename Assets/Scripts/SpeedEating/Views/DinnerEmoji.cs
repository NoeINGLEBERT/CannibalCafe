using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace CannibalCafe.SpeedEating
{
    // Keep the project's typography. EmojiOne is bundled in Resources on every target.
    // On mobile, use the system's colour font for characters outside that small sprite sheet.
    internal sealed class DinnerEmoji : IDisposable
    {
        readonly List<TMP_Asset> previous, active;
        Font source;
        TMP_FontAsset system;

        internal DinnerEmoji()
        {
            previous = TMP_Settings.emojiFallbackTextAssets;
            active = previous == null ? new List<TMP_Asset>() : new List<TMP_Asset>(previous);
            var sprites = Resources.Load<TMP_SpriteAsset>("Sprite Assets/EmojiOne");
            if (sprites && !active.Contains(sprites)) active.Add(sprites);
            if (Application.platform == RuntimePlatform.Android) AddSystemFont("Noto Color Emoji");
            if (Application.platform == RuntimePlatform.IPhonePlayer) AddSystemFont("Apple Color Emoji");
            TMP_Settings.emojiFallbackTextAssets = active;
        }

        void AddSystemFont(string family)
        {
            try
            {
                source = Font.CreateDynamicFontFromOSFont(family, 64);
                if (!source) return;
                system = TMP_FontAsset.CreateFontAsset(source, 64, 1, GlyphRenderMode.COLOR, 1024, 1024);
                if (system) active.Add(system);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is UnityException)
            {
                Debug.LogWarning("System emoji font unavailable, using EmojiOne.");
            }
        }

        public void Dispose()
        {
            if (TMP_Settings.emojiFallbackTextAssets == active)
                TMP_Settings.emojiFallbackTextAssets = previous;
            if (system)
            {
                foreach (var texture in system.atlasTextures)
                    if (texture) Object.Destroy(texture);
                Object.Destroy(system.material);
                Object.Destroy(system);
            }
            if (source) Object.Destroy(source);
        }
    }
}
