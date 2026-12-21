using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class ShowMediaSettingsView : IDisposable
{
    internal static readonly Vector2 Size = new Vector2(724f, 392f);
    internal static readonly Vector2 ImageSize = Size + Vector2.one * 48f;

    private static readonly Color Line = new Color32(30, 230, 169, 188);
    private static readonly Color Accent = new Color32(29, 255, 162, 255);
    private static readonly Color Ink = new Color32(242, 255, 250, 255);
    private static readonly Color Muted = new Color32(187, 236, 220, 255);
    private static readonly Color Dim = new Color32(45, 166, 146, 160);
    private static readonly int[] TabGlyphs = { 6, 8, 5, 9 };
    private static readonly string[] PlacementNames = { "自动避让", "左侧", "右侧" };

    private readonly GameObject root;
    private readonly CanvasGroup canvasGroup;
    private readonly Font font;
    private readonly Camera projectionCamera;
    private readonly RenderTexture projectionTexture;
    private readonly ShowMediaProjection projection;
    private readonly ProjectedMenuRaycaster raycaster;
    private readonly Texture2D glyphStrip;
    private readonly Texture2D diagrams;
    private readonly GameObject[] pages = new GameObject[4];
    private readonly RectTransform[] tabs = new RectTransform[4];
    private readonly RawImage[] tabSymbols = new RawImage[4];
    private readonly Text[] tabLabels = new Text[4];

    internal RectTransform Rect { get; }
    internal bool IsVisible => root != null && root.activeSelf;
    internal GameObject FirstControl => tabs[0].gameObject;

    internal ShowMediaSettingsView(ShowMediaSettings settings, Camera view, Vector2 roomSize)
    {
        root = new GameObject("ShowMedia projection", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasGroup), typeof(ProjectedMenuRaycaster));
        root.SetActive(false);
        root.layer = LayerMask.NameToLayer("ShowMediaUI");
        Rect = root.GetComponent<RectTransform>();
        Rect.sizeDelta = Size;
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = view;
        canvasGroup = root.GetComponent<CanvasGroup>();
        font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" }, 20);
        projection = new ShowMediaProjection(view, roomSize, premultiplied: true);
        raycaster = root.GetComponent<ProjectedMenuRaycaster>();
        raycaster.Configure(projection, Rect, ImageSize);
        projectionTexture = new RenderTexture((int)ImageSize.x, (int)ImageSize.y, 16, RenderTextureFormat.ARGB32)
        {
            name = "ShowMedia settings image",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        projectionCamera = new GameObject("Settings image camera", typeof(Camera)).GetComponent<Camera>();
        projectionCamera.transform.SetParent(Rect, false);
        projectionCamera.transform.localPosition = new Vector3(0f, 0f, -100f);
        projectionCamera.orthographic = true;
        projectionCamera.nearClipPlane = 0.01f;
        projectionCamera.farClipPlane = 10f;
        projectionCamera.targetTexture = projectionTexture;
        projectionCamera.aspect = ImageSize.x / ImageSize.y;
        projectionCamera.cullingMask = 1 << root.layer;
        projectionCamera.clearFlags = CameraClearFlags.SolidColor;
        projectionCamera.backgroundColor = Color.clear;
        projectionCamera.allowHDR = false;
        projectionCamera.allowMSAA = false;
        projectionCamera.depth = view.depth - 1f;

        glyphStrip = Resources.Load<Texture2D>("IteratorPearls/Glyphs");
        diagrams = Resources.Load<Texture2D>("NativeShowMedia/aiimg2");
        DrawFrame();
        Label(Rect, "桌宠设置", 28, 24, 109, 36, 20, Ink);
        BuildCommand(Rect, "关闭  Esc", 603, 22, 92, () => settings.Close(), out _);

        string[] titles = { "外观", "互动", "行为", "桌面" };
        for (int i = 0; i < titles.Length; i++)
        {
            int page = i;
            float y = 86 + i * 54;
            tabs[i] = Control(Rect, titles[i], 24, y, 116, 44, out Button button);
            tabSymbols[i] = Glyph(tabs[i], TabGlyphs[i], 6, 7, 30, Muted);
            tabLabels[i] = Label(tabs[i], titles[i], 49, 0, 58, 44, 18, Muted);
            button.targetGraphic = tabSymbols[i];
            button.onClick.AddListener(() => ShowPage(page));
            Fill(Rect, "Tab junction", 131, y + 20, 5, 5, Dim);

            RectTransform content = Place(Rect, titles[i] + " page", 185, 68, 511, 270);
            pages[i] = content.gameObject;
            Trace(content, Accent, 1.5f, new Vector2(-54, y - 46), new Vector2(-36, y - 46),
                new Vector2(-18, y - 64), new Vector2(-18, 21), new Vector2(-3, 21));
            Fill(content, "Active tab junction", -55, y - 48, 5, 5, Accent);
            Label(content, titles[i], 8, 0, 100, 42, 23, Ink);
            Fill(content, "Section line", 111, 21, 400, 1, Dim);
        }

        BuildAppearance((RectTransform)pages[0].transform, settings);
        BuildInteraction((RectTransform)pages[1].transform, settings);
        BuildBehavior((RectTransform)pages[2].transform, settings);
        BuildDesktop((RectTransform)pages[3].transform, settings);
        ShowPage(0);
    }

    private void BuildAppearance(RectTransform page, ShowMediaSettings settings)
    {
        Vector2 center = new Vector2(105, 151);
        DrawRing(page, center, 88, 20, 332, 44, 1.5f, Line);
        DrawRing(page, center, 77, 124, 418, 40, 1f, Dim);
        for (int angle = 0; angle < 360; angle += 15)
        {
            float innerRadius = angle % 45 == 0 ? 80 : 83;
            Stroke(page, Radial(center, innerRadius, angle), Radial(center, 87, angle), 1.5f, Line);
        }
        Stamp(page, "Illustration sigil", diagrams, new Rect(52, 193, 66, 66),
            new Rect(52, 98, 106, 106), Color.white);
        Glyph(page, 1, 96, 50, 18, Muted);
        Glyph(page, 11, 96, 233, 18, Muted);
        Trace(page, Line, 1.5f, new Vector2(174, 100), new Vector2(197, 100),
            new Vector2(214, 83), new Vector2(238, 83));
        Trace(page, Line, 1.5f, new Vector2(174, 202), new Vector2(197, 202),
            new Vector2(214, 185), new Vector2(238, 185));

        DrawRow(page, "头部光环", 63);
        BuildToggle(page, 65, () => settings.HaloVisible, settings.ToggleHalo);
        DrawRow(page, "脉冲射线", 165);
        BuildToggle(page, 167, () => settings.Pulses, settings.TogglePulses);
    }

    private void BuildInteraction(RectTransform page, ShowMediaSettings settings)
    {
        Stamp(page, "Visitor pictogram", diagrams, new Rect(58, 60, 50, 94),
            new Rect(28, 80, 60, 113), Color.white);
        Stamp(page, "Motion arrow", diagrams, new Rect(124, 81, 47, 52),
            new Rect(107, 108, 56, 62), Muted);
        DrawDiagramLink(page);
        DrawRow(page, "鼠标感知", 63);
        BuildToggle(page, 65, () => settings.PointerReaction, settings.TogglePointerReaction);
        Label(page, "观察靠近的鼠标，贴近脸部时让开。", 242, 105, 269, 42, 15, Muted);
        Fill(page, "Gesture rule", 242, 164, 269, 1, Dim);
        Label(page, "右键点击人偶", 242, 175, 113, 28, 15, Accent);
        Label(page, "打开或收起投影设置", 356, 175, 155, 28, 15, Ink);
        Label(page, "左键拖动", 242, 213, 113, 28, 15, Accent);
        Label(page, "移动人偶或拾取珍珠", 356, 213, 155, 28, 15, Ink);
    }

    private void BuildBehavior(RectTransform page, ShowMediaSettings settings)
    {
        AmbientActivity activity = settings.Activities;
        string[] names = { "自主活动", "墙面投影", "查看设置", "珍珠互动", "珍珠放映", "应用图标", "活动音效", "神经元环绕放电", "珍珠环绕放电" };
        for (int i = 0; i < names.Length; i++)
        {
            int option = i;
            float x = i < 5 ? 0 : 264;
            float y = 24 + (i < 5 ? i : i - 5) * 40;
            Label(page, names[i], x, y, 138, 37, 17, Ink);
            BuildToggle(page, y, () => activity.Enabled(option), () => activity.Toggle(option), x + 144);
        }
        Label(page, "活动频率", 264, 184, 136, 37, 17, Ink);
        Text rate = null;
        BuildCommand(page, activity.RateLabel, 408, 184, 103, () =>
        {
            activity.CycleRate();
            rate.text = activity.RateLabel;
        }, out rate);
        Label(page, "冥想后恢复活动", 0, 232, 140, 37, 17, Ink);
        BuildToggle(page, 232, () => settings.ResumeMeditation, settings.ToggleMeditation, 144);
        Label(page, "原版投影放映", 264, 232, 136, 37, 17, Ink);
        BuildCommand(page, "播放", 408, 232, 103, settings.PlayOriginalSlides, out _);
    }

    private void BuildDesktop(RectTransform page, ShowMediaSettings settings)
    {
        Stamp(page, "Illustration seal", diagrams, new Rect(240, 193, 64, 65),
            new Rect(65, 87, 88, 89), Color.white);
        Trace(page, Line, 1.5f, new Vector2(38, 85), new Vector2(26, 85),
            new Vector2(26, 179), new Vector2(38, 179));
        Trace(page, Line, 1.5f, new Vector2(180, 85), new Vector2(192, 85),
            new Vector2(192, 179), new Vector2(180, 179));
        DrawDiagramLink(page);
        DrawRow(page, "窗口置顶", 63);
        BuildToggle(page, 65, () => settings.AlwaysOnTop, settings.ToggleAlwaysOnTop);
        DrawRow(page, "设置位置", 165);
        Text placementLabel = null;
        BuildCommand(page, PlacementNames[settings.Placement], 401, 167, 110, () =>
        {
            settings.CyclePlacement();
            placementLabel.text = PlacementNames[settings.Placement];
        }, out placementLabel);
    }

    private void BuildToggle(RectTransform parent, float y, Func<bool> read, Action change, float x = 408)
    {
        RectTransform control = Control(parent, "Setting toggle", x, y, 103, 37, out Button button);
        DrawBrackets(control, 103, 37);
        Fill(control, "Indicator slot", 13, 14, 17, 1, Line);
        Fill(control, "Indicator slot", 13, 22, 17, 1, Line);
        Fill(control, "Indicator slot", 13, 15, 1, 7, Line);
        Fill(control, "Indicator slot", 29, 15, 1, 7, Line);
        Image tick = Fill(control, "On mark", 14, 16, 15, 5, Accent);
        Text label = Label(control, "", 41, 0, 54, 37, 16, Ink);
        button.targetGraphic = label;
        button.onClick.AddListener(() =>
        {
            change();
            Refresh();
        });
        Refresh();

        void Refresh()
        {
            bool isOn = read();
            tick.enabled = isOn;
            label.text = isOn ? "开启" : "关闭";
            label.color = isOn ? Accent : Ink;
        }
    }

    internal int CurrentPage { get; private set; } = -1;

    internal void ShowPage(int index)
    {
        if (CurrentPage == index) return;
        CurrentPage = index;
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == index);
            tabSymbols[i].color = i == index ? Accent : new Color32(151, 212, 196, 255);
            tabLabels[i].color = i == index ? Ink : Muted;
        }
    }

    internal void Show()
    {
        ShowPage(0);
        SetVisibility(0f, false);
        root.SetActive(true);
    }

    internal void SetVisibility(float alpha, bool interactive)
    {
        projection.Draw(projectionTexture, Rect.localToWorldMatrix * Matrix4x4.Scale((Vector3)ImageSize + Vector3.forward), alpha);
        canvasGroup.interactable = interactive && alpha > 0.65f;
        canvasGroup.blocksRaycasts = interactive;
    }

    internal void Hide()
    {
        projection.Hide();
        if (IsVisible)
            root.SetActive(false);
    }

    internal void SetScale(float scale)
    {
        Rect.localScale = Vector3.one * scale;
        projectionCamera.orthographicSize = projectionTexture.height * 0.5f * scale;
    }

    internal bool ContainsPointer(Vector2 position) => IsVisible && raycaster.ContainsPointer(position);

    private static RectTransform Place(RectTransform parent, string name, float x, float y, float w, float h)
    {
        var child = new GameObject(name, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        RectTransform rect = child.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private Text Label(RectTransform parent, string value, float x, float y, float w, float h,
        int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        Text label = Place(parent, value, x, y, w, h).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.alignment = anchor;
        label.text = value;
        label.raycastTarget = false;
        Outline outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(1, 24, 18, 205);
        outline.effectDistance = new Vector2(1f, -1f);
        return label;
    }

    private static Image Fill(RectTransform parent, string name, float x, float y, float w, float h,
        Color color, bool raycast = false)
    {
        Image image = Place(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static RectTransform Control(RectTransform parent, string name, float x, float y,
        float w, float h, out Button button)
    {
        Image image = Fill(parent, name + " control", x, y, w, h, Color.clear, true);
        button = image.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.highlightedColor = Color.white;
        colors.normalColor = new Color(0.83f, 0.91f, 0.89f);
        colors.selectedColor = new Color(0.95f, 1f, 0.97f);
        colors.pressedColor = new Color(0.53f, 0.73f, 0.68f);
        button.colors = colors;
        return image.rectTransform;
    }

    private void BuildCommand(RectTransform parent, string value, float x, float y, float width,
        UnityEngine.Events.UnityAction action, out Text label)
    {
        const float height = 37f;
        RectTransform control = Control(parent, value, x, y, width, height, out Button button);
        DrawBrackets(control, width, height);
        label = Label(control, value, 0, 0, width, height, 16, Ink, TextAnchor.MiddleCenter);
        button.targetGraphic = label;
        button.onClick.AddListener(action);
    }

    private void DrawRow(RectTransform parent, string label, float y)
    {
        Fill(parent, "Row junction", 237, y + 18, 5, 5, Accent);
        Label(parent, label, 251, y, 147, 41, 18, Ink);
        Trace(parent, Dim, 1f, new Vector2(242, y + 42), new Vector2(381, y + 42),
            new Vector2(391, y + 32), new Vector2(398, y + 32));
    }

    private void DrawFrame()
    {
        Texture2D archive = Resources.Load<Texture2D>("NativeShowMedia/aiimg1");
        Stamp(Rect, "Upper archive detail", archive, new Rect(174, 23, 309, 49),
            new Rect(187, 12, 309, 49), new Color(1f, 1f, 1f, 0.85f));
        Stamp(Rect, "Lower archive detail", archive, new Rect(128, 559, 306, 55),
            new Rect(224, 335, 290, 52), new Color(1f, 1f, 1f, 0.68f));
        Stamp(Rect, "Archive circuits", archive, new Rect(342, 453, 65, 152),
            new Rect(669, 314, 26, 61), new Color(1f, 1f, 1f, 0.87f));
        Stamp(Rect, "Red archive marks", archive, new Rect(64, 514, 60, 117),
            new Rect(27, 319, 29, 57), new Color(1f, 1f, 1f, 0.81f));
        Glyph(Rect, 4, 66, 334, 19, Line);
        Glyph(Rect, 12, 92, 334, 19, Line);
        Glyph(Rect, 0, 118, 334, 19, Line);
        Glyph(Rect, 3, 144, 334, 19, Line);
        Glyph(Rect, 7, 546, 351, 19, Line);
        Glyph(Rect, 13, 572, 351, 19, Line);
        Glyph(Rect, 2, 598, 351, 19, Line);
        Glyph(Rect, 10, 511, 24, 25, Line);
        Glyph(Rect, 4, 546, 24, 25, Line);

        Trace(Rect, Ink, 1.5f, new Vector2(8, 64), new Vector2(8, 18), new Vector2(18, 8),
            new Vector2(143, 8));
        Trace(Rect, Ink, 1.5f, new Vector2(596, 8), new Vector2(716, 8), new Vector2(716, 100));
        Trace(Rect, Ink, 1.5f, new Vector2(8, 316), new Vector2(8, 383), new Vector2(166, 383));
        Trace(Rect, Ink, 1.5f, new Vector2(538, 383), new Vector2(708, 383),
            new Vector2(716, 375), new Vector2(716, 282));
        Fill(Rect, "Broken frame", 8, 91, 1.5f, 192, Ink);
        Fill(Rect, "Broken frame", 716, 129, 1.5f, 122, Ink);
        Fill(Rect, "Header trace", 28, 61, 110, 1, Line);
        Trace(Rect, Dim, 1f, new Vector2(156, 35), new Vector2(170, 35), new Vector2(187, 52),
            new Vector2(495, 52), new Vector2(511, 59), new Vector2(572, 59));
        Fill(Rect, "Tab rail", 133, 100, 1, 181, Dim);
    }

    private static void DrawBrackets(RectTransform parent, float width, float height)
    {
        Trace(parent, Line, 1.5f, new Vector2(9, 1), new Vector2(1, 1), new Vector2(1, height - 1),
            new Vector2(9, height - 1));
        Trace(parent, Line, 1.5f, new Vector2(width - 9, 1), new Vector2(width - 1, 1),
            new Vector2(width - 1, height - 1), new Vector2(width - 9, height - 1));
    }

    private static void DrawDiagramLink(RectTransform page)
    {
        Trace(page, Line, 1.5f, new Vector2(37, 221), new Vector2(159, 221),
            new Vector2(199, 181), new Vector2(199, 106), new Vector2(222, 83), new Vector2(238, 83));
    }

    private RawImage Glyph(RectTransform parent, int index, float x, float y, float size, Color tint) =>
        Stamp(parent, "Archive glyph " + index, glyphStrip, new Rect(index * 15, 0, 15, 15),
            new Rect(x, y, size, size), tint);

    private static RawImage Stamp(RectTransform parent, string name, Texture2D atlas, Rect source,
        Rect target, Color tint)
    {
        var image = Place(parent, name, target.x, target.y, target.width, target.height)
            .gameObject.AddComponent<RawImage>();
        image.texture = atlas;
        // Crops are measured from the top of the original illustration.
        image.uvRect = new Rect(source.x / atlas.width, 1f - source.yMax / atlas.height,
            source.width / atlas.width, source.height / atlas.height);
        image.color = tint;
        image.raycastTarget = false;
        return image;
    }

    private static Vector2 Radial(Vector2 center, float radius, float degrees)
    {
        float angle = degrees * Mathf.Deg2Rad;
        return center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private static void DrawRing(RectTransform parent, Vector2 center, float radius, float start,
        float end, int segments, float thickness, Color color)
    {
        Vector2 previous = Radial(center, radius, start);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = Radial(center, radius, Mathf.Lerp(start, end, i / (float)segments));
            Stroke(parent, previous, next, thickness, color);
            previous = next;
        }
    }

    private static void Trace(RectTransform parent, Color color, float thickness, params Vector2[] points)
    {
        for (int i = 1; i < points.Length; i++)
            Stroke(parent, points[i - 1], points[i], thickness, color);
    }

    private static void Stroke(RectTransform parent, Vector2 from, Vector2 to, float thickness, Color color)
    {
        Vector2 delta = to - from;
        RectTransform line = Fill(parent, "Diagram stroke", from.x, from.y, delta.magnitude, thickness, color)
            .rectTransform;
        line.pivot = new Vector2(0f, 0.5f);
        line.anchoredPosition = new Vector2(from.x, -from.y);
        line.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(root);
        UnityEngine.Object.Destroy(font);
        projectionTexture.Release();
        UnityEngine.Object.Destroy(projectionTexture);
        projection.Dispose();
    }
}
