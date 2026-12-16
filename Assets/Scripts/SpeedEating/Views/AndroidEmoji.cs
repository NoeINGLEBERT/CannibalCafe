#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;
using Object = UnityEngine.Object;

namespace CannibalCafe.SpeedEating
{
    // One bounded, lazily populated sheet for symbols missing from EmojiOne.
    // The IME, Photon and the dialogue service always receive the original Unicode.
    internal sealed class AndroidEmoji : IDisposable, ITextPreprocessor
    {
        const int Size = 64, Columns = 16, Limit = Columns * Columns;
        readonly TMP_SpriteAsset bundled;
        readonly Dictionary<string, int> symbols = new();
        readonly Color32[] tile = new Color32[Size * Size];
        Texture2D texture;
        TMP_SpriteAsset sheet;
        AndroidJavaClass renderer;
        TMP_Text editor;
        bool failed, dirty;

        public AndroidEmoji(TMP_SpriteAsset bundled) => this.bundled = bundled;

        public void Bind(TMP_Text input)
        {
            editor = input;
            editor.textPreprocessor = this;
        }

        // TMP refreshes its mesh before it raises onValueChanged. Resolve the
        // current emoji before that first layout pass, including the final key.
        public string PreprocessText(string text) => Prepare(editor, text, true);

        static int Code(string value, int i) => i >= value.Length ? -1 :
            char.IsSurrogatePair(value, i) ? char.ConvertToUtf32(value, i) : value[i];

        static bool Icon(int code) => code is >= 0x1f000 and <= 0x1faff or >= 0x2600 and <= 0x27bf or
            >= 0x2300 and <= 0x23ff or 0x2b50 or 0x2b55;

        static int End(string value, int start, int code)
        {
            int end = start + (code > 0xffff ? 2 : 1);
            if (code is >= 0x1f1e6 and <= 0x1f1ff && Code(value, end) is >= 0x1f1e6 and <= 0x1f1ff)
                return end + 2;
            while (true)
            {
                if (Code(value, end) == 0xfe0f) end++;
                if (Code(value, end) is >= 0x1f3fb and <= 0x1f3ff) end += 2;
                if (Code(value, end) != 0x200d || !Icon(Code(value, end + 1))) return end;
                end += Code(value, end + 1) > 0xffff ? 3 : 2;
            }
        }

        public string Prepare(TMP_Text label, string value, bool editing = false)
        {
            if (failed || !bundled || string.IsNullOrEmpty(value)) return value;
            StringBuilder output = null;
            int copied = 0;
            for (int i = 0; i < value.Length;)
            {
                int code = Code(value, i);
                int start = i;
                i += code > 0xffff ? 2 : 1;
                if (!Icon(code)) continue;
                // Keep the TMP input's string offsets intact. Combine flags, skin
                // tones and joined symbols into a single sprite in the final bubble.
                int end = editing ? i : End(value, start, code);
                bool combined = end > i && !(end == i + 1 && value[i] == 0xfe0f);
                if (!combined && bundled.spriteCharacterLookupTable.ContainsKey((uint)code)) continue;
                string symbol = value.Substring(start, end - start);
                if (!symbols.TryGetValue(symbol, out int glyph))
                {
                    if (symbols.Count >= Limit) continue;
                    glyph = combined ? 0xe000 + symbols.Count : code;
                    if (!Add(symbol, glyph)) glyph = -1;
                    symbols[symbol] = glyph;
                }
                if (!combined || glyph < 0) continue;
                output ??= new StringBuilder(value.Length);
                output.Append(value, copied, start - copied).Append((char)glyph);
                copied = i = end;
            }
            if (dirty)
            {
                texture.Apply(false);
                sheet.UpdateLookupTables();
                dirty = false;
            }
            if (sheet && label.spriteAsset != sheet) label.spriteAsset = sheet;
            return output == null ? value : output.Append(value, copied, value.Length - copied).ToString();
        }

        bool Add(string symbol, int code)
        {
            if (failed) return false;
            int[] pixels;
            try
            {
                renderer ??= new AndroidJavaClass("com.blackstarstudio.cannibalcafe.CafeEmoji");
                pixels = renderer.CallStatic<int[]>("draw", symbol, Size);
            }
            catch (AndroidJavaException)
            {
                failed = true;
                Debug.LogWarning("Phone emoji unavailable, using EmojiOne.");
                return false;
            }
            if (pixels == null || pixels.Length != tile.Length) return false;
            if (!sheet)
            {
                texture = new Texture2D(Size * Columns, Size * Columns, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Clamp };
                sheet = Object.Instantiate(bundled);
                sheet.name = "Android Emoji";
                sheet.spriteSheet = texture;
                sheet.material = new Material(bundled.material) { mainTexture = texture };
                sheet.spriteCharacterTable.Clear();
                sheet.spriteGlyphTable.Clear();
            }
            for (int i = 0; i < pixels.Length; i++)
            {
                int p = pixels[i];
                tile[i] = new Color32((byte)(p >> 16), (byte)(p >> 8), (byte)p, (byte)(p >> 24));
            }
            int index = sheet.spriteGlyphTable.Count;
            int x = index % Columns * Size, y = index / Columns * Size;
            texture.SetPixels32(x, y, Size, Size, tile);
            // CafeEmoji leaves two transparent pixels around the artwork. Keep
            // bilinear samples inside this tile even on a fractional text baseline.
            var glyph = new TMP_SpriteGlyph((uint)index, new GlyphMetrics(Size, Size, 0, Size * .9f, Size),
                new GlyphRect(x + 1, y + 1, Size - 2, Size - 2), 1, 0);
            sheet.spriteGlyphTable.Add(glyph);
            sheet.spriteCharacterTable.Add(new TMP_SpriteCharacter((uint)code, sheet, glyph) { name = symbol });
            dirty = true;
            return true;
        }

        public void Dispose()
        {
            if (editor && editor.textPreprocessor == this) editor.textPreprocessor = null;
            renderer?.Dispose();
            if (sheet) Object.Destroy(sheet.material);
            if (sheet) Object.Destroy(sheet);
            if (texture) Object.Destroy(texture);
        }
    }
}
#endif
