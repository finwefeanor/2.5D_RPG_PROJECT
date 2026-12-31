// ============================================================
//  UiShapes.cs  -  Assets/Scripts/
//  Simple shapes for the HUD (circle, ring, dot, diamond, arrow),
//  drawn in code so there are no pictures to import. White, so the
//  Image colour tints them; the small ones have a dark rim.
// ============================================================
using System;
using UnityEngine;

public static class UiShapes
{
    private static Sprite circle, ring, dot, diamond, arrow;

    public static Sprite Circle => circle != null ? circle : circle = Draw(256, 0f, (x, y) => 127f - Length(x, y));
    public static Sprite Ring => ring != null ? ring : ring = Draw(256, 0f, (x, y) => Mathf.Min(127f - Length(x, y), Length(x, y) - 122f));
    public static Sprite Dot => dot != null ? dot : dot = Draw(32, 3f, (x, y) => 15f - Length(x, y));
    public static Sprite Diamond => diamond != null ? diamond : diamond = Draw(32, 3f, (x, y) => (15f - Mathf.Abs(x) - Mathf.Abs(y)) * 0.71f);

    // An arrowhead pointing up, the back cut in like a >.
    public static Sprite Arrow => arrow != null ? arrow : arrow = Draw(64, 2.5f, (x, y) =>
        Mathf.Min((26.5f - y) * 0.5f - Mathf.Abs(x), y + 25.5f - (27f - Mathf.Abs(x)) * 0.5f));

    private static float Length(float x, float y) => Mathf.Sqrt(x * x + y * y);

    // inside: how many pixels a point (measured from the middle) is inside the shape, negative = outside.
    private static Sprite Draw(int size, float rim, Func<float, float, float> inside)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float middle = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float depth = inside(x - middle, y - middle);
                byte alpha = (byte)(Mathf.Clamp01(depth + 0.5f) * 255f);
                byte light = rim > 0f ? (byte)(Mathf.Clamp01((depth - rim) * 0.5f) * 215f + 40f) : (byte)255;
                pixels[y * size + x] = new Color32(light, light, light, alpha);
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
