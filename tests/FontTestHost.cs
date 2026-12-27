// Just enough of Unity and Core Keeper to run Scripts/VietnameseFontFix.cs without the game.
// Used by Test-GlyphLineFit.ps1 only; never packaged. Written in C# 5 for Windows PowerShell.
using System;
using System.Collections.Generic;

namespace HarmonyLib
{
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string method) { } }
    public class HarmonyPostfix : Attribute { }
}

namespace UnityEngine
{
    public class Object
    {
        private static int count;
        private readonly int id = ++count;
        public int GetInstanceID() { return id; }
        public static void Destroy(Object target) { }
    }
    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }
    public struct Vector2 { public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } }
    public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } }
    public struct RectInt { public int x, y, width, height; }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height)
        { this.x = x; this.y = y; this.width = width; this.height = height; }
    }
    public enum TextureFormat { RGBA32 }
    public enum FilterMode { Point }
    public enum TextureWrapMode { Clamp }
    public enum RenderTextureFormat { ARGB32 }
    public enum SpriteMeshType { FullRect }
    public class Texture2D : Object
    {
        public int width, height;
        public Color32[] pixels;
        public FilterMode filterMode;
        public TextureWrapMode wrapMode;
        public Texture2D(int width, int height, TextureFormat format, bool mips)
        { this.width = width; this.height = height; pixels = new Color32[width * height]; }
        public Color32[] GetPixels32() { return (Color32[])pixels.Clone(); }
        public void SetPixels32(Color32[] value) { pixels = (Color32[])value.Clone(); }
        public void Apply(bool mips, bool unreadable) { }
        public void ReadPixels(Rect rect, int x, int y)
        { pixels = (Color32[])RenderTexture.active.source.pixels.Clone(); }
    }
    public class RenderTexture : Object
    {
        public static RenderTexture active;
        public Texture2D source;
        public static RenderTexture GetTemporary(int width, int height, int depth, RenderTextureFormat format)
        { return new RenderTexture(); }
        public static void ReleaseTemporary(RenderTexture texture) { }
    }
    public static class Graphics
    {
        public static void Blit(Texture2D source, RenderTexture target) { target.source = source; }
    }
    public class Sprite : Object
    {
        public Rect rect;
        public Vector2 pivot;
        public Texture2D texture;
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit,
            uint extrude, SpriteMeshType mesh)
        {
            return new Sprite { texture = texture, rect = rect,
                pivot = new Vector2(pivot.x * rect.width, pivot.y * rect.height) };
        }
    }
    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogError(object message) { throw new Exception(message.ToString()); }
    }
}

public class PugFont : UnityEngine.Object
{
    public UnityEngine.Texture2D texture;
    public UnityEngine.Vector2Int charDims;
    public float pixelsPerUnit = 16;
    public int lineSpacing;
    public GlyphData[] glyphData;
    public Dictionary<char, int> codePoints = new Dictionary<char, int>();
    public class GlyphData
    {
        public UnityEngine.RectInt rect;
        public byte[] kerning;
        public UnityEngine.Sprite volatileSprite;
    }
}
public class PrefsManager { public string language = "c0"; }
public static class Manager { public static PrefsManager prefs = new PrefsManager(); public static TextManager text; }
public class TextManager
{
    public PugFont thinTiny, thinSmall, boldSmall, thinMedium, boldMedium, boldLarge, boldHuge,
        specialBoldLarge, japaneseFont, chineseFont, koreanFont, buttonFont;
}

public static class FontTestHost
{
    /// <summary>The font of the last Run; its lineSpacing is what the game would use.</summary>
    public static PugFont Font;

    private const int Cell = 16;
    private const int Baseline = 4;

    /// <summary>Runs the real patch on a drawn font. Each glyph is its rows, top to bottom,
    /// the last one on the baseline, or below it by the given descent. Returns "x,y" ink points, y = 0 on the baseline.</summary>
    public static Dictionary<char, List<int[]>> Run(string characters, string[] drawings,
        int[] descents, int scale, int charHeight, int lineSpacing)
    {
        int cell = Cell * scale;
        PugFont font = new PugFont();
        font.charDims = new UnityEngine.Vector2Int(cell / 2, charHeight);
        font.lineSpacing = lineSpacing;
        font.texture = new UnityEngine.Texture2D(cell * characters.Length, cell,
            UnityEngine.TextureFormat.RGBA32, false);
        font.glyphData = new PugFont.GlyphData[characters.Length];
        UnityEngine.Color32 white = new UnityEngine.Color32(255, 255, 255, 255);
        for (int i = 0; i < characters.Length; i++)
        {
            string[] rows = drawings[i].Split('/');
            for (int y = 0; y < rows.Length * scale; y++)
                for (int x = 0; x < rows[0].Length * scale; x++)
                    if (rows[rows.Length - 1 - y / scale][x / scale] == '#')
                        font.texture.pixels[((Baseline - descents[i]) * scale + y) * font.texture.width + i * cell + 4 * scale + x] = white;
            font.glyphData[i] = new PugFont.GlyphData { volatileSprite = new UnityEngine.Sprite {
                texture = font.texture, rect = new UnityEngine.Rect(i * cell, 0, cell, cell),
                pivot = new UnityEngine.Vector2(0, Baseline * scale) } };
            font.codePoints[characters[i]] = i;
        }
        Font = font;
        Manager.text = new TextManager { thinSmall = font };
        SetLanguage("c0");

        Dictionary<char, List<int[]>> result = new Dictionary<char, List<int[]>>();
        foreach (KeyValuePair<char, int> pair in font.codePoints)
        {
            UnityEngine.Sprite sprite = font.glyphData[pair.Value].volatileSprite;
            List<int[]> ink = new List<int[]>();
            for (int y = 0; y < (int)sprite.rect.height; y++)
                for (int x = 0; x < (int)sprite.rect.width; x++)
                    if (sprite.texture.pixels[((int)sprite.rect.y + y) * sprite.texture.width +
                        (int)sprite.rect.x + x].a > 0)
                        ink.Add(new[] { x - (int)Math.Round(sprite.pivot.x), y - (int)Math.Round(sprite.pivot.y) });
            result[pair.Key] = ink;
        }
        return result;
    }

    /// <summary>What the patches on Init2 and ReloadLanguage do after a language change.</summary>
    public static void SetLanguage(string language)
    {
        Manager.prefs.language = language;
        VietnameseFontFix.FontTestBridge.Install();
    }
}

namespace VietnameseFontFix
{
    public static class FontTestBridge
    {
        public static void Install() { VietnameseFontPatch.InstallForCurrentLanguage(Manager.text); }
    }
}
