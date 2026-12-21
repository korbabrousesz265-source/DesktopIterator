using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class StudyProjection
{
    // Only the ink is distorted. Labels, controls and their hit areas live on a separate canvas layer.
    private readonly Texture2D ink = new Texture2D(256, 256, TextureFormat.RGBA32, true)
        { name = "Pearl inscription", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
    private readonly Color32[] pixels = new Color32[256 * 256];
    private readonly Material fieldMaterial;
    private readonly Material reminderMaterial;
    private readonly RectTransform field;
    private readonly StudyLightFan rays;
    private readonly Texture2D glow;
    private float inkProgress = -1f;

    private static RectTransform LightField(RectTransform parent, Material material, Texture texture)
    {
        RawImage image = Rect(parent, "Projected light").gameObject.AddComponent<RawImage>();
        image.material = material;
        image.texture = texture;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private void SetField(Vector2 size, float symbolY, float radius, float progress)
    {
        field.sizeDelta = size;
        fieldMaterial.SetVector("_Geometry", new Vector4(size.x, size.y, symbolY, radius));
        PaintInscription(progress);
    }

    // Redraw only on a progress change. Mip levels supply the blurred light around the strokes.
    private void PaintInscription(float fraction)
    {
        if (Mathf.Approximately(inkProgress, fraction))
            return;
        inkProgress = fraction;
        Array.Clear(pixels, 0, pixels.Length);
        Color32 fine = new Color32(255, 198, 114, 122);
        Color32 pearl = new Color32(255, 242, 191, 255);
        Color32 gold = new Color32(255, 207, 124, 236);
        Arc(80, 20, 160, 2, gold);
        Arc(80, 200, 340, 2, gold);
        Arc(96, -48, 228, 1, fine);
        Arc(105, 227, 313, 2, fine);
        if (fraction > 0)
            Arc(96, 228 - fraction * 276, 228, 3, pearl);
        for (int i = 0; i < 24; i++)
        {
            float angle = i * 15;
            if (angle < 235 || angle > 305)
                Stroke(Polar(101, angle), Polar(i % 3 == 0 ? 111 : 105, angle), 1, fine);
        }
        foreach (int side in new[] { -1, 1 })
        {
            var tip = new Vector2(118 * side, 0);
            var notch = new Vector2(82 * side, 0);
            foreach (int sign in new[] { -1, 1 })
            {
                var bend = new Vector2(97 * side, sign * 13);
                Stroke(tip, bend, 1, gold);
                Stroke(bend, notch, 1, gold);
            }
            Stroke(Polar(78, 90 + 35 * side), Polar(93, 90 + 35 * side), 1, gold);
            Dot(new Vector2(97 * side, 0), 4, pearl);
        }
        Dot(new Vector2(0, -105), 6, pearl);
        ink.SetPixels32(pixels);
        ink.Apply(true);

        void Arc(float radius, float from, float to, int width, Color32 color)
        {
            int count = Mathf.CeilToInt((to - from) * radius * Mathf.Deg2Rad);
            for (int i = 0; i <= count; i++)
                Dot(Polar(radius, Mathf.Lerp(from, to, i / (float)count)), width, color);
        }

        void Stroke(Vector2 a, Vector2 b, int width, Color32 color)
        {
            int count = Mathf.CeilToInt(Vector2.Distance(a, b));
            for (int i = 0; i <= count; i++)
                Dot(Vector2.Lerp(a, b, i / (float)count), width, color);
        }

        void Dot(Vector2 p, int radius, Color32 color)
        {
            int x = Mathf.RoundToInt(p.x) + 128;
            int y = Mathf.RoundToInt(p.y) + 128;
            for (int j = -radius; j <= radius; j++)
            for (int i = -radius; i <= radius; i++)
            {
                int index = (y + j) * 256 + x + i;
                if (i * i + j * j <= radius * radius && color.a > pixels[index].a)
                    pixels[index] = color;
            }
        }
    }

    private static Vector2 Polar(float radius, float degrees)
    {
        float angle = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
    }

    internal static Texture2D SoftSpot()
    {
        var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false)
            { name = "Pearl falloff", wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 64; y++)
        for (int x = 0; x < 64; x++)
        {
            float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32;
            float alpha = Mathf.Pow(1f - Mathf.Clamp01(r), 2f);
            texture.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        texture.Apply(false, true);
        return texture;
    }

    private RectTransform Spot(RectTransform parent, Color tint, Vector2 point, Vector2 size)
    {
        RawImage spot = Rect(parent, "Soft light").gameObject.AddComponent<RawImage>();
        spot.texture = glow;
        spot.color = tint;
        spot.raycastTarget = false;
        Place(spot.rectTransform, point, size);
        return spot.rectTransform;
    }

    private Text Caption(RectTransform parent, string text, int size, Color color, float x, float y, float width)
    {
        Text label = Label(parent, text, size, color, TextAnchor.MiddleCenter, false);
        Place(label.rectTransform, new Vector2(x, y), new Vector2(width, size * 1.7f));
        return label;
    }

    internal void Today(StudyQueue queue, string message, string status, Action close,
        (string label, Action action) main, params (string label, Action action, bool primary)[] tools)
    {
        ResetPage(close, status, 170);
        int pending = queue.Cards.Count;
        SetField(new Vector2(650, 650), 66, 118, queue.Reviewed / (float)Math.Max(1, pending + queue.Reviewed));
        Caption(page, "今日复习", 22, Paper, 0, 198, 170);
        Caption(page, pending.ToString(), pending >= 1000 ? 34 : 52, Paper, 0, 78, 150);
        Caption(page, "待复习", 15, Accent, 0, 33, 96);
        Caption(page, $"到期  {queue.Due}", 17, Paper, -108, -64, 110);
        Caption(page, $"逾期  {queue.Overdue}", 17, queue.Overdue > 0 ? Amber : Paper, 0, -64, 110);
        Caption(page, $"新卡  {queue.New}", 17, Paper, 108, -64, 110);
        Caption(page, message, 15, Muted, 0, -98, 400);

        todayAction = Button(page, main.label, main.action, true);
        Place(todayAction, new Vector2(0, -144), new Vector2(164, 42));
        footer = Rect(page, "Study tools");
        Place(footer, new Vector2(0, -191), new Vector2(342, 36));
        BuildActions(footer, tools);
    }

    internal void LibraryEntry(string title, string due, Action open)
    {
        Image image = Fill((RectTransform)body.transform, "Library entry", Color.clear, true);
        RectTransform row = image.rectTransform;
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 32;
        var mark = Box(row, "Pearl", new Vector2(-289, 0), new Vector2(6, 6), Accent);
        mark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        SetButton(image, mark, open);
        Box(row, "Line", new Vector2(0, -16), new Vector2(560, 1), Dim);
        var question = Label(row, title, 16, Paper, TextAnchor.MiddleLeft, false);
        Place(question.rectTransform, new Vector2(-62, 0), new Vector2(420, 27));
        var date = Label(row, due, 14, Muted, TextAnchor.MiddleRight, false);
        Place(date.rectTransform, new Vector2(216, 0), new Vector2(138, 27));
    }
}

// One mesh for the whole fan. The UVs pinch the soft spot to a point at the pearl.
internal sealed class StudyLightFan : RawImage
{
    private const int BeamCount = 20;
    private readonly Vector2[] ends = new Vector2[BeamCount];
    private readonly Color32[] tints = new Color32[BeamCount];

    internal void Project(Vector2 destination, Vector2 size, float extension, Texture2D ink, Color? tint = null)
    {
        float time = Time.unscaledTime;
        for (int i = 0; i < BeamCount; i++)
        {
            float phase = i * 2.39996f + Mathf.Sin(time * 1.7f + i * 5.7f) * 0.26f;
            var direction = new Vector2(Mathf.Cos(phase), Mathf.Sin(phase));
            float radial = 0.15f + 0.19f * Mathf.Repeat(0.618f * i + 0.06f * Mathf.Cos(time + i), 1f);
            ends[i] = (destination + Vector2.Scale(direction, size) * radial) * extension;
            // Sample the inscription along its inner stroke to carry the ink colour into the light.
            Color sample = tint ?? ink.GetPixelBilinear(0.5f + direction.x * 0.3125f, 0.5f + direction.y * 0.3125f);
            if (!tint.HasValue)
                sample = Color.Lerp(new Color32(255, 187, 102, 255), sample, sample.a * 0.5f);
            sample.a = (0.058f + 0.041f * Mathf.Sin(time * 2.7f + i * 4.1f)) * extension;
            tints[i] = sample;
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int i = 0; i < BeamCount; i++)
        {
            Vector2 v = ends[i];
            var normal = new Vector2(-v.y, v.x) * (0.068f + 0.029f * (i % 3));
            int start = mesh.currentVertCount;
            for (int j = 0; j <= 4; j++)
            {
                float t = j * 0.25f;
                float along = Mathf.Sqrt(t);
                mesh.AddVert(v * t - normal * (0.025f + t), tints[i], new Vector2(0, along));
                mesh.AddVert(v * t + normal * (0.025f + t), tints[i], new Vector2(1, along));
                if (j == 0) continue;
                mesh.AddTriangle(start, start + 1, start + 3);
                mesh.AddTriangle(start, start + 3, start + 2);
                start += 2;
            }
        }
    }
}
