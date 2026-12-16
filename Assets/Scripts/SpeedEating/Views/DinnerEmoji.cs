using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace CannibalCafe.SpeedEating
{
    // Keep the project's typography. EmojiOne is bundled in Resources on every target.
    // On mobile, use the system's colour font for characters outside that small sprite sheet.
    internal sealed class DinnerEmoji : IDisposable, ITextPreprocessor
    {
        readonly List<TMP_Asset> previous, active;
        readonly TMP_SpriteAsset sprites;
        Font source;
        TMP_FontAsset system;
        TMP_Text editor;
#if UNITY_ANDROID && !UNITY_EDITOR
        readonly AndroidEmoji android;
#endif

        internal DinnerEmoji()
        {
            previous = TMP_Settings.emojiFallbackTextAssets;
            active = previous == null ? new List<TMP_Asset>() : new List<TMP_Asset>(previous);
            sprites = Resources.Load<TMP_SpriteAsset>("Sprite Assets/EmojiOne");
            if (sprites && !active.Contains(sprites)) active.Add(sprites);
#if UNITY_ANDROID && !UNITY_EDITOR
            android = new AndroidEmoji(sprites);
#endif
            if (Application.platform == RuntimePlatform.IPhonePlayer) AddSystemFont("Apple Color Emoji");
            if (Application.platform == RuntimePlatform.WindowsPlayer) AddSystemFont("Segoe UI Emoji");
            TMP_Settings.emojiFallbackTextAssets = active;
        }

        void AddSystemFont(string family)
        {
            try
            {
                if (Application.platform == RuntimePlatform.WindowsPlayer)
                {
                    var fonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                    var file = System.IO.Path.Combine(fonts, "seguiemj.ttf");
                    if (!System.IO.File.Exists(file)) return;
                    system = TMP_FontAsset.CreateFontAsset(file, 0, 64, 1, GlyphRenderMode.COLOR, 1024, 1024);
                }
                else
                {
                    source = Font.CreateDynamicFontFromOSFont(family, 64);
                    if (!source) return;
                    system = TMP_FontAsset.CreateFontAsset(source, 64, 1, GlyphRenderMode.COLOR, 1024, 1024);
                }
                if (system) active.Add(system);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is UnityException)
            {
                Debug.LogWarning("System emoji font unavailable, using EmojiOne.");
            }
        }

        internal void Bind(TMP_Text input)
        {
            editor = input;
            editor.textPreprocessor = this;
        }

        // TMP consumes variation selectors after a font glyph, but tries to
        // draw a separate missing glyph after a sprite. Preserve every UTF-16
        // offset in the editor without touching the actual draft or message.
        public string PreprocessText(string text) => Prepare(editor, text, true);

        internal string Prepare(TMP_Text label, string value, bool editing = false)
        {
            if (string.IsNullOrEmpty(value)) return value;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Resolve full joined sequences first, including internal selectors.
            value = android.Prepare(label, value, editing);
#endif
            // Leave native font variants intact. On Windows the selector
            // itself may be what makes TMP pick Segoe UI Emoji for a heart.
            StringBuilder output = null;
            int copied = 0;
            for (int i = 1; i < value.Length; i++)
            {
                if (value[i] != '\ufe0f' && value[i] != '\ufe0e') continue;
                uint code = i >= 2 && char.IsSurrogatePair(value, i - 2)
                    ? (uint)char.ConvertToUtf32(value, i - 2) : value[i - 1];
                if (!(sprites && sprites.spriteCharacterLookupTable.ContainsKey(code)) &&
                    !(label.spriteAsset && label.spriteAsset.spriteCharacterLookupTable.ContainsKey(code))) continue;
                output ??= new StringBuilder(value.Length);
                output.Append(value, copied, i - copied);
                if (editing) output.Append('\u200b');
                copied = i + 1;
            }
            return output == null ? value : output.Append(value, copied, value.Length - copied).ToString();
        }

        public void Dispose()
        {
            if (editor && editor.textPreprocessor == this) editor.textPreprocessor = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            android.Dispose();
#endif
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
