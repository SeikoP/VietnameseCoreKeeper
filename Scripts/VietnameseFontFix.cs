using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace VietnameseFontFix
{
    [HarmonyPatch(typeof(TextManager), "Init2")]
    internal static class VietnameseFontPatch
    {
        private const int Columns = 16;
        private const string Characters =
            "tĂăÂâÊêÔôƠơƯưĐđ" +
            "ÀÁẢÃẠàáảãạÈÉẺẼẸèéẻẽẹÌÍỈĨỊìíỉĩị" +
            "ÒÓỎÕỌòóỏõọÙÚỦŨỤùúủũụỲÝỶỸỴỳýỷỹỵ" +
            "ẦẤẨẪẬầấẩẫậẰẮẲẴẶằắẳẵặ" +
            "ỀẾỂỄỆềếểễệỒỐỔỖỘồốổỗộỜỚỞỠỢờớởỡợ" +
            "ỪỨỬỮỰừứửữự";

        private static readonly Dictionary<int, Dictionary<char, int>> AddedIndices =
            new Dictionary<int, Dictionary<char, int>>();
        private static readonly List<Texture2D> Atlases = new List<Texture2D>();
        private static bool verifiedDotBelow;

        [HarmonyPostfix]
        private static void Postfix(TextManager __instance)
        {
            if (Manager.prefs == null || Manager.prefs.language != "c0")
                return;

            try
            {
                PugFont[] fonts =
                {
                    __instance.thinTiny, __instance.thinSmall, __instance.boldSmall,
                    __instance.thinMedium, __instance.boldMedium, __instance.boldLarge,
                    __instance.boldHuge, __instance.specialBoldLarge, __instance.japaneseFont,
                    __instance.chineseFont, __instance.koreanFont, __instance.buttonFont
                };

                int added = 0;
                foreach (PugFont font in fonts)
                    added += AddGlyphs(font);

                Debug.Log("[VietnameseFontFix] Installed " + added +
                    " native-matched Vietnamese glyphs into Core Keeper PugFonts.");
                if (verifiedDotBelow)
                    Debug.Log("[VietnameseFontFix] Verified native-matched glyph ị with a visible dot below.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[VietnameseFontFix] Install failed: " + exception.Message);
            }
        }

        internal static int AddGlyphs(PugFont font)
        {
            if (font == null || font.texture == null || font.codePoints == null)
                return 0;

            int fontId = font.GetInstanceID();
            Dictionary<char, int> previous;
            if (AddedIndices.TryGetValue(fontId, out previous))
            {
                foreach (KeyValuePair<char, int> pair in previous)
                    font.codePoints[pair.Key] = pair.Value;
                return 0;
            }

            if (!font.codePoints.ContainsKey('a') || !font.codePoints.ContainsKey('i'))
                return 0;

            Texture2D source = MakeReadable(font.texture);
            Color32[] sourcePixels = source.GetPixels32();
            GlyphMarks marks = GlyphMarks.Read(font, sourcePixels, source.width);
            // Room for a structural mark plus a tone mark above, or a dot below, and
            // for a horn on the right. Too small a canvas is what clips stacked marks.
            int verticalPadding = marks.VerticalReach;
            int horizontalPadding = 3 * marks.Unit;
            int widest = Math.Max(8, font.charDims.x);
            foreach (char character in Characters)
            {
                Sprite candidate = SpriteOf(font, Decompose(character)[0]);
                if (candidate != null)
                    widest = Math.Max(widest, (int)candidate.rect.width);
            }
            int cellWidth = widest + 2 * horizontalPadding;
            int cellHeight = Math.Max(10, font.charDims.y + 2 * verticalPadding);
            int rows = (Characters.Length + Columns - 1) / Columns;
            Texture2D atlas = new Texture2D(Columns * cellWidth, rows * cellHeight,
                TextureFormat.RGBA32, false);
            atlas.filterMode = FilterMode.Point;
            atlas.wrapMode = TextureWrapMode.Clamp;
            Color32[] pixels = new Color32[atlas.width * atlas.height];
            List<PugFont.GlyphData> glyphs = new List<PugFont.GlyphData>(font.glyphData);
            Dictionary<char, int> indices = new Dictionary<char, int>();
            int added = 0;

            for (int characterIndex = 0; characterIndex < Characters.Length; characterIndex++)
            {
                char character = Characters[characterIndex];
                if (font.codePoints.ContainsKey(character) && character != 't')
                    continue;

                // Always start from the bare letter. The marks are placed by ComposeMarks,
                // so every form of a letter shares the same spacing.
                char sourceCharacter = Decompose(character)[0];
                int sourceIndex;
                if (!font.codePoints.TryGetValue(sourceCharacter, out sourceIndex) ||
                    sourceIndex < 0 || sourceIndex >= font.glyphData.Length)
                    continue;

                PugFont.GlyphData template = font.glyphData[sourceIndex];
                Sprite templateSprite = template.volatileSprite;
                if (templateSprite == null)
                    continue;

                int column = characterIndex % Columns;
                int row = characterIndex / Columns;
                int cellX = column * cellWidth;
                int cellY = atlas.height - (row + 1) * cellHeight;
                int sourceHeight = Math.Min(font.charDims.y, (int)templateSprite.rect.height);
                int spriteHeight = sourceHeight + 2 * verticalPadding;
                int sourceWidth = (int)templateSprite.rect.width;
                int copyX = Math.Max(0, (cellWidth - sourceWidth) / 2);

                CopySprite(sourcePixels, source.width, templateSprite, pixels, atlas.width,
                    cellX + copyX, cellY + verticalPadding, sourceHeight);
                ComposeMarks(character, marks, pixels, atlas.width,
                    cellX, cellY, cellWidth, spriteHeight);

                Vector2 pivot = new Vector2(
                    (copyX + templateSprite.pivot.x) / cellWidth,
                    (verticalPadding + templateSprite.pivot.y) / spriteHeight);
                Sprite sprite = Sprite.Create(atlas,
                    new Rect(cellX, cellY, cellWidth, spriteHeight), pivot,
                    font.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                PugFont.GlyphData glyph = new PugFont.GlyphData
                {
                    rect = template.rect,
                    kerning = template.kerning,
                    volatileSprite = sprite
                };
                int newIndex = glyphs.Count;
                glyphs.Add(glyph);
                font.codePoints[character] = newIndex;
                indices[character] = newIndex;
                added++;
            }

            atlas.SetPixels32(pixels);
            atlas.Apply(false, false);
            UnityEngine.Object.Destroy(source);
            font.glyphData = glyphs.ToArray();
            AddedIndices[fontId] = indices;
            Atlases.Add(atlas);
            return added;
        }

        private static Texture2D MakeReadable(Texture2D texture)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(texture.width, texture.height, 0,
                RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                Texture2D copy = new Texture2D(texture.width, texture.height,
                    TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
                copy.Apply(false, false);
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
            }
        }

        private static void CopySprite(Color32[] source, int sourceWidth, Sprite sprite,
            Color32[] target, int targetWidth, int targetX, int targetY, int height)
        {
            int sourceX = (int)sprite.rect.x;
            int sourceY = (int)sprite.rect.y;
            int width = (int)sprite.rect.width;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    target[(targetY + y) * targetWidth + targetX + x] =
                        source[(sourceY + y) * sourceWidth + sourceX + x];
        }

        private static int[] FindInkBounds(Color32[] pixels, int textureWidth,
            int xPosition, int yPosition, int width, int height)
        {
            int minX = width, minY = height, maxX = -1, maxY = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (pixels[(yPosition + y) * textureWidth + xPosition + x].a > 0)
                    {
                        minX = Math.Min(minX, x);
                        minY = Math.Min(minY, y);
                        maxX = Math.Max(maxX, x);
                        maxY = Math.Max(maxY, y);
                    }
            return new[] { minX, minY, maxX, maxY };
        }

        /// <summary>
        /// Draws every mark of one glyph: base letter, then circumflex/breve/horn, then
        /// the tone above that result, then the dot below.
        /// </summary>
        private static void ComposeMarks(char character, GlyphMarks marks,
            Color32[] pixels, int textureWidth, int cellX, int cellY, int width, int height)
        {
            int[] bounds = FindInkBounds(pixels, textureWidth, cellX, cellY, width, height);
            if (bounds[2] < bounds[0])
                return;
            int scale = marks.Unit;

            if (character == 't')
            {
                int widestRow = bounds[1];
                int widestCount = -1;
                for (int y = bounds[1]; y <= bounds[3]; y++)
                {
                    int count = 0;
                    for (int x = bounds[0]; x <= bounds[2]; x++)
                        if (pixels[(cellY + y) * textureWidth + cellX + x].a > 0)
                            count++;
                    if (count > widestCount)
                    {
                        widestCount = count;
                        widestRow = y;
                    }
                }
                for (int x = bounds[0]; x <= bounds[2]; x++)
                    if (x - scale >= 0)
                        pixels[(cellY + widestRow) * textureWidth + cellX + x - scale] =
                            pixels[(cellY + widestRow) * textureWidth + cellX + x];
                for (int x = Math.Max(bounds[0], bounds[2] - scale + 1); x <= bounds[2]; x++)
                    pixels[(cellY + widestRow) * textureWidth + cellX + x] =
                        new Color32(0, 0, 0, 0);
                return;
            }

            if (character == 'đ')
            {
                int y = Math.Max(bounds[1], bounds[3] - scale);
                int x = Math.Max(0, bounds[2] - scale);
                int length = Math.Min(width - x, 3 * scale);
                Line(pixels, textureWidth, cellX, cellY, x, y, length, scale, marks.Ink);
                return;
            }
            if (character == 'Đ')
            {
                int y = (bounds[1] + bounds[3]) / 2;
                int x = Math.Max(0, bounds[0] - scale);
                int length = Math.Min(width - x, 3 * scale);
                Line(pixels, textureWidth, cellX, cellY, x, y, length, scale, marks.Ink);
                return;
            }

            string decomposed = Decompose(character);
            char structural = '\0';
            char tone = '\0';
            for (int i = 1; i < decomposed.Length; i++)
                if (decomposed[i] == '\u0302' || decomposed[i] == '\u0306' ||
                    decomposed[i] == '\u031B')
                    structural = decomposed[i];
                else
                    tone = decomposed[i];

            bool markAbove = structural == '\u0302' || structural == '\u0306' ||
                (tone != '\0' && tone != '\u0323');
            if (decomposed[0] == 'i' && markAbove)
            {
                RemoveDot(pixels, textureWidth, cellX, cellY, bounds);
                bounds = FindInkBounds(pixels, textureWidth, cellX, cellY, width, height);
            }

            // Everything above is centered on the letter itself, never on the horn.
            int top = bounds[3];
            if (structural == '\u031B')
                DrawHorn(pixels, textureWidth, cellX, cellY, bounds, scale, marks.Ink);
            else if (structural != '\0')
                top = Stamp(marks.Get(structural), bounds, top + marks.Gap, 0,
                    pixels, textureWidth, cellX, cellY);

            if (tone == '\u0323')
{
                Mark dot = marks.Get(tone);
                StampAt(dot, CenteredX(dot, bounds, 0), bounds[1] - scale - dot.Height,
                    pixels, textureWidth, cellX, cellY);
            }
            else if (tone != '\0')
            {
                Mark mark = marks.Get(tone);
                int gap = marks.Gap;
                // A wide tone would touch the horn, whose tip is one unit above the letter.
                if (structural == '\u031B' &&
                    CenteredX(mark, bounds, 0) + mark.Width > bounds[2])
                    gap = Math.Max(gap, 2 * scale);
                int lean = tone == '\u0301' ? 1 : 0;
                Stamp(mark, bounds, top + gap, lean, pixels, textureWidth, cellX, cellY);
            }

            if (character == 'ị')
                for (int y = 0; y < bounds[1]; y++)
                    for (int x = 0; x < width; x++)
                        if (pixels[(cellY + y) * textureWidth + cellX + x].a > 0)
                            verifiedDotBelow = true;
        }

        /// <summary>Centers a mark over the letter; an odd leftover pixel goes left unless
        /// lean is 1.</summary>
        private static int CenteredX(Mark mark, int[] bounds, int lean)
        {
            int slack = bounds[2] - bounds[0] + 1 - mark.Width + lean;
            return bounds[0] + (int)Math.Floor(slack / 2.0);
        }

        /// <summary>Draws a mark with <paramref name="below"/> as the last row under it and
        /// returns the mark's own top row.</summary>
        private static int Stamp(Mark mark, int[] bounds, int below, int lean,
            Color32[] pixels, int textureWidth, int cellX, int cellY)
        {
            StampAt(mark, CenteredX(mark, bounds, lean), below + 1,
                pixels, textureWidth, cellX, cellY);
            return below + mark.Height;
        }

        private static void StampAt(Mark mark, int left, int bottom,
            Color32[] pixels, int textureWidth, int cellX, int cellY)
        {
            for (int y = 0; y < mark.Height; y++)
                for (int x = 0; x < mark.Width; x++)
                    if (mark.Pixels[y * mark.Width + x].a > 0)
                        SetPixel(pixels, textureWidth, cellX, cellY, left + x, bottom + y,
                            mark.Pixels[y * mark.Width + x]);
        }

        /// <summary>Erases the dot of 'i': all ink above the first empty row from the top.</summary>
        private static void RemoveDot(Color32[] pixels, int textureWidth,
            int cellX, int cellY, int[] bounds)
        {
            for (int gapRow = bounds[3] - 1; gapRow > bounds[1]; gapRow--)
            {
                bool empty = true;
                for (int x = bounds[0]; x <= bounds[2] && empty; x++)
                    empty = pixels[(cellY + gapRow) * textureWidth + cellX + x].a == 0;
                if (!empty)
                    continue;
                for (int y = gapRow + 1; y <= bounds[3]; y++)
                    for (int x = bounds[0]; x <= bounds[2]; x++)
                        pixels[(cellY + y) * textureWidth + cellX + x] = new Color32(0, 0, 0, 0);
                return;
            }
        }

        private static void DrawHorn(Color32[] pixels, int textureWidth, int cellX,
            int cellY, int[] bounds, int scale, Color32 ink)
        {
            for (int y = 0; y < 2 * scale; y++)
                for (int x = 0; x < scale; x++)
                    SetPixel(pixels, textureWidth, cellX, cellY, bounds[2] + 1 + x,
                        bounds[3] - scale + 1 + y, ink);
        }

        private static void Line(Color32[] pixels, int textureWidth, int cellX,
            int cellY, int x, int y, int length, int thickness, Color32 ink)
        {
            for (int i = 0; i < length; i++)
                for (int j = 0; j < thickness; j++)
                    SetPixel(pixels, textureWidth, cellX, cellY, x + i, y + j, ink);
        }

        private static void SetPixel(Color32[] pixels, int textureWidth,
            int cellX, int cellY, int x, int y, Color32 color)
        {
            int width = textureWidth / Columns;
            if (x < 0 || x >= width || y < 0)
                return;
            int absoluteY = cellY + y;
            if (absoluteY < 0 || absoluteY >= pixels.Length / textureWidth)
                return;
            pixels[absoluteY * textureWidth + cellX + x] = color;
        }

        private static string Decompose(char character)
        {
            if (character == 'Đ') return "D";
            if (character == 'đ') return "d";
            return character.ToString().Normalize(NormalizationForm.FormD);
        }

        private static Sprite SpriteOf(PugFont font, char character)
        {
            int index;
            if (!font.codePoints.TryGetValue(character, out index) ||
                index < 0 || index >= font.glyphData.Length)
                return null;
            return font.glyphData[index].volatileSprite;
        }

        /// <summary>A small bitmap, row 0 at the bottom.</summary>
        internal sealed class Mark
        {
            internal int Width;
            internal int Height;
            internal Color32[] Pixels;
        }

        /// <summary>
        /// The marks of one font. Each is lifted from the font's own accented letters when
        /// it has them (the acute comes from á, the circumflex from â...), so weight and
        /// shape match that font. Only marks the font lacks use a built-in bitmap.
        /// </summary>
        internal sealed class GlyphMarks
        {
            internal int Unit;
            internal int Gap;
            internal Color32 Ink;
            internal int VerticalReach;
            private readonly Dictionary<char, Mark> marks = new Dictionary<char, Mark>();

            internal Mark Get(char mark)
            {
                return marks[mark];
            }

            internal static GlyphMarks Read(PugFont font, Color32[] pixels, int textureWidth)
            {
                GlyphMarks result = new GlyphMarks();
                result.Unit = PixelSize(font, pixels, textureWidth);
                result.Gap = result.Unit;
                result.Ink = InkColor(font, pixels, textureWidth);

                int unit = result.Unit;
                Color32 ink = result.Ink;
                Mark circumflex = Lift(font, "âaêeôo", pixels, textureWidth, unit);
                Mark breve = Lift(font, "ăa", pixels, textureWidth, unit);
                result.marks['\u0300'] = Lift(font, "àaèeòoùu", pixels, textureWidth, unit) ??
                    Bitmap(unit, ink, "#.", ".#");
                result.marks['\u0301'] = Lift(font, "áaéeóoúu", pixels, textureWidth, unit) ??
                    Bitmap(unit, ink, ".#", "#.");
                result.marks['\u0303'] = Lift(font, "ãaõoñn", pixels, textureWidth, unit) ??
                    Bitmap(unit, ink, ".#.#", "#.#.");
                result.marks['\u0309'] = Lift(font, "ảaẻeỏoủu", pixels, textureWidth, unit) ??
                    Bitmap(unit, ink, "##", ".#");
                result.marks['\u0302'] = circumflex ?? Bitmap(unit, ink, ".#.", "#.#");
                result.marks['\u0306'] = breve ?? (circumflex != null
                    ? FlipVertically(circumflex)
                    : Bitmap(unit, ink, "#.#", ".#."));
                Mark period = Crop(font, '.', pixels, textureWidth, 0);
                int dotSize = period == null ? unit
                    : Math.Max(unit, Math.Min(2 * unit, Math.Min(period.Width, period.Height)));
                result.marks['\u0323'] = Bitmap(dotSize, ink, "#");

                int tallest = 0;
                foreach (Mark mark in result.marks.Values)
                    tallest = Math.Max(tallest, mark.Height);
                result.VerticalReach = 2 * (tallest + result.Gap) + unit;
                return result;
            }

            /// <summary>
            /// Size of one drawn pixel: the shortest run of ink in ordinary letters. It is 1
            /// unless the font artwork is itself scaled up. Font height says nothing about it.
            /// </summary>
            private static int PixelSize(PugFont font, Color32[] pixels, int textureWidth)
            {
                int shortest = int.MaxValue;
                foreach (char character in "aeos")
                {
                    Mark letter = Crop(font, character, pixels, textureWidth, 0);
                    if (letter == null)
                        continue;
                    for (int y = 0; y < letter.Height; y++)
                    {
                        int run = 0;
                        for (int x = 0; x <= letter.Width; x++)
                            if (x < letter.Width && letter.Pixels[y * letter.Width + x].a > 0)
                                run++;
                            else if (run > 0)
                            {
                                shortest = Math.Min(shortest, run);
                                run = 0;
                            }
                    }
                    for (int x = 0; x < letter.Width; x++)
                    {
                        int run = 0;
                        for (int y = 0; y <= letter.Height; y++)
                            if (y < letter.Height && letter.Pixels[y * letter.Width + x].a > 0)
                                run++;
                            else if (run > 0)
                            {
                                shortest = Math.Min(shortest, run);
                                run = 0;
                            }
                    }
                }
                return shortest == int.MaxValue ? 1
                    : Math.Min(shortest, Math.Max(1, font.charDims.y / 8));
            }

            /// <summary>Tries each accented/base pair and returns the ink above the base.</summary>
            private static Mark Lift(PugFont font, string pairs, Color32[] pixels,
                int textureWidth, int unit)
            {
                for (int i = 0; i + 1 < pairs.Length; i += 2)
                {
                    Mark letter = Crop(font, pairs[i + 1], pixels, textureWidth, 0);
                    if (letter == null)
                        continue;
                    Mark mark = Crop(font, pairs[i], pixels, textureWidth, letter.Height);
                    // Anything bigger is not an accent, e.g. a placeholder box.
                    if (mark != null && mark.Height <= 4 * unit &&
                        mark.Height < letter.Height && mark.Width <= letter.Width + 2 * unit)
                        return mark;
                }
                return null;
            }

            /// <summary>Tight crop of a glyph's ink, skipping rows from the bottom of it.</summary>
            private static Mark Crop(PugFont font, char character, Color32[] pixels,
                int textureWidth, int skipRows)
            {
                Sprite sprite = SpriteOf(font, character);
                if (sprite == null)
                    return null;
                int x = (int)sprite.rect.x;
                int y = (int)sprite.rect.y;
                int width = (int)sprite.rect.width;
                int height = (int)sprite.rect.height;
                int[] all = FindInkBounds(pixels, textureWidth, x, y, width, height);
                if (all[2] < all[0])
                    return null;
                int start = all[1] + skipRows;
                if (start > all[3])
                    return null;
                int[] ink = FindInkBounds(pixels, textureWidth, x, y + start, width,
                    all[3] - start + 1);
                Mark mark = new Mark
                {
                    Width = ink[2] - ink[0] + 1,
                    Height = ink[3] - ink[1] + 1
                };
                mark.Pixels = new Color32[mark.Width * mark.Height];
                for (int row = 0; row < mark.Height; row++)
                    for (int column = 0; column < mark.Width; column++)
                        mark.Pixels[row * mark.Width + column] = pixels[
                            (y + start + ink[1] + row) * textureWidth + x + ink[0] + column];
                return mark;
            }

            private static Color32 InkColor(PugFont font, Color32[] pixels, int textureWidth)
            {
                Color32 best = new Color32(255, 255, 255, 0);
                Mark letter = Crop(font, 'a', pixels, textureWidth, 0);
                if (letter != null)
                    foreach (Color32 pixel in letter.Pixels)
                        if (pixel.a > best.a)
                            best = pixel;
                return best.a > 0 ? best : new Color32(255, 255, 255, 255);
            }

            /// <summary>Builds a mark from rows listed top to bottom, one cell per unit.</summary>
            private static Mark Bitmap(int unit, Color32 ink, params string[] rows)
            {
                Mark mark = new Mark
                {
                    Width = rows[0].Length * unit,
                    Height = rows.Length * unit
                };
                mark.Pixels = new Color32[mark.Width * mark.Height];
                for (int y = 0; y < mark.Height; y++)
                    for (int x = 0; x < mark.Width; x++)
                        if (rows[rows.Length - 1 - y / unit][x / unit] == '#')
                            mark.Pixels[y * mark.Width + x] = ink;
                return mark;
            }

            private static Mark FlipVertically(Mark source)
            {
                Mark mark = new Mark { Width = source.Width, Height = source.Height };
                mark.Pixels = new Color32[source.Pixels.Length];
                for (int y = 0; y < mark.Height; y++)
                    Array.Copy(source.Pixels, y * mark.Width, mark.Pixels,
                        (mark.Height - 1 - y) * mark.Width, mark.Width);
                return mark;
            }
        }
    }
}
