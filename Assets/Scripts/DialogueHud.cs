using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

internal sealed class DialogueHud : IDisposable
{
    private const float TicksPerSecond = 40f;
    private const int ResizeTicks = 6;
    private const int CharacterTicks = 3;
    private readonly GameObject root;
    private readonly RectTransform frame;
    private readonly Text label;
    private readonly Font font;
    private readonly Sprite border;
    private readonly Texture2D pixels;
    private string[] messages;
    private int index;
    private string line;
    private float age;
    private int visible;
    private Vector2Int viewport;
    private Vector2 fullSize;
    private float scale;

    internal bool Playing => messages != null;

    internal DialogueHud(Transform owner)
    {
        root = new GameObject("Dialogue HUD", typeof(RectTransform), typeof(Canvas));
        root.SetActive(false);
        root.transform.SetParent(owner, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;
        canvas.pixelPerfect = true;

        pixels = MakeBorder();
        border = Sprite.Create(pixels, new Rect(0, 0, pixels.width, pixels.height),
            Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * 7f);
        var image = new GameObject("Message", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = border;
        image.type = Image.Type.Sliced;
        frame = image.rectTransform;
        frame.SetParent(root.transform, false);
        frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0f);

        font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei" }, 16);
        label = new GameObject("Dialogue text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.rectTransform.SetParent(frame, false);
        label.font = font;
        label.raycastTarget = false;
        label.supportRichText = false;
        label.alignment = TextAnchor.UpperLeft;
        label.verticalOverflow = VerticalWrapMode.Overflow;
    }

    internal void Play(string[] lines, string address)
    {
        messages = Array.ConvertAll(lines, text => text.Replace("{address}", address));
        index = 0;
        root.SetActive(true);
        BeginLine();
    }

    private void BeginLine()
    {
        line = messages[index];
        visible = 0;
        age = 0f;
        Layout();
        Render(0f);
    }

    private void Layout()
    {
        viewport = new Vector2Int(Screen.width, Screen.height);
        scale = Mathf.Clamp(viewport.y / 768f, 0.85f, 2.5f);
        frame.GetComponent<Image>().pixelsPerUnitMultiplier = 1f / scale;
        label.fontSize = Mathf.RoundToInt(16f * scale);
        // Measure the complete sentence before revealing its first character.
        label.text = line;
        float width = Mathf.Min(Mathf.Ceil(label.preferredWidth) + 2f, Mathf.Max(32f, viewport.x - 60f * scale));
        label.rectTransform.sizeDelta = new Vector2(width, 0f);
        float height = Mathf.Ceil(label.preferredHeight);
        label.rectTransform.sizeDelta = new Vector2(width, height);
        label.rectTransform.anchoredPosition = Vector2.up * Mathf.Round(2f * scale);
        fullSize = new Vector2(width + 30f * scale, height + 20f * scale);
        int rows = Mathf.Max(1, label.cachedTextGeneratorForLayout.lineCount);
        float bottom = Screen.safeArea.yMin;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // The borderless player covers the primary display, including the taskbar.
        DisplayInfo display = Screen.mainWindowDisplayInfo;
        bottom = Mathf.Max(bottom, display.height - display.workArea.yMax);
#endif
        float center = Mathf.Max((10f + 15f * rows) * scale, fullSize.y * 0.5f + 5f * scale);
        frame.anchoredPosition = new Vector2(0f, bottom + center);
        label.text = line.Substring(0, visible);
    }

    internal void Advance(float seconds)
    {
        if (Screen.width != viewport.x || Screen.height != viewport.y)
            Layout();
        age += seconds * TicksPerSecond;
        int closeAt = ResizeTicks + line.Length * CharacterTicks + 40 + line.Length;
        if (age >= closeAt + ResizeTicks)
        {
            if (++index == messages.Length)
                Stop();
            else
                BeginLine();
            return;
        }
        int count = age >= closeAt ? 0 :
            Mathf.Clamp(Mathf.FloorToInt((age - ResizeTicks) / CharacterTicks), 0, line.Length);
        if (count != visible)
        {
            visible = count;
            label.text = line.Substring(0, visible);
        }
        Render(Mathf.Clamp01(Mathf.Min(age, closeAt + ResizeTicks - age) / ResizeTicks));
    }

    private void Render(float progress)
    {
        frame.sizeDelta = new Vector2(Mathf.Lerp(40f * scale, fullSize.x, Mathf.Sqrt(progress)),
            fullSize.y * (0.5f + progress * 0.5f));
    }

    internal void Stop()
    {
        messages = null;
        if (root != null && root.activeSelf)
            root.SetActive(false);
    }

    private static Texture2D MakeBorder()
    {
        const int size = 16;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Dialogue outline", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        var fill = new Color(0f, 0f, 0f, 0.75f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0f, 6.5f - Mathf.Min(x, size - 1 - x));
            float dy = Mathf.Max(0f, 6.5f - Mathf.Min(y, size - 1 - y));
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            Color color = radius > 7f ? Color.clear : radius > 5f ? Color.white : fill;
            texture.SetPixel(x, y, color);
        }
        texture.Apply(false, true);
        return texture;
    }

    public void Dispose()
    {
        Object.Destroy(root);
        Object.Destroy(font);
        Object.Destroy(border);
        Object.Destroy(pixels);
    }
}
