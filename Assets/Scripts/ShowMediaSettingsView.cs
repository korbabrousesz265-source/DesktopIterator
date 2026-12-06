using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class ShowMediaSettingsView : IDisposable
{
    internal static readonly Vector2 Size = new Vector2(724f, 392f);
    internal static readonly Vector2 ImageSize = Size + Vector2.one * 48f;

    private static readonly Color Line = new Color32(93, 226, 191, 180);
    private static readonly Color Accent = new Color32(29, 255, 162, 255);
    private static readonly Color Ink = new Color32(233, 252, 244, 255);
    private static readonly Color Muted = new Color32(187, 236, 220, 255);
    private static readonly string[] PlacementNames = { "自动避让", "左侧", "右侧" };

    private readonly GameObject root;
    private readonly CanvasGroup canvasGroup;
    private readonly Font font;
    private readonly Camera projectionCamera;
    private readonly RenderTexture projectionTexture;
    private readonly ShowMediaProjection projection;
    private readonly ProjectedMenuRaycaster raycaster;
    private readonly GameObject[] pages = new GameObject[4];
    private readonly Image[] tabs = new Image[4];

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

        Fill(Rect, "Top edge", 0, 0, Size.x, 1, Ink);
        Fill(Rect, "Bottom edge", 0, Size.y - 1, Size.x, 1, Ink);
        Fill(Rect, "Left edge", 0, 0, 1, Size.y, Ink);
        Fill(Rect, "Right edge", Size.x - 1, 0, 1, Size.y, Ink);
        DrawCorners(Rect, Size.x, Size.y);
        Fill(Rect, "Header rule", 0, 57, Size.x, 1, Line);
        Fill(Rect, "Navigation rule", 158, 58, 1, Size.y - 59, Line);
        Label(Rect, "桌宠设置", 23, 0, 128, 57, 21, Ink);
        Control(Rect, "关闭  Esc", 594, 12, 108, 33, () => settings.Close(), out _);

        string[] titles = { "外观", "互动", "行为", "桌面" };
        for (int i = 0; i < titles.Length; i++)
        {
            int page = i;
            tabs[i] = Control(Rect, titles[i], 16, 81 + i * 50, 126, 40,
                () => ShowPage(page), out _);
            RectTransform content = Place(Rect, titles[i] + " page", 182, 76, 518, Size.y - 92);
            pages[i] = content.gameObject;
            Label(content, titles[i], 0, 0, 440, 43, 28, Ink);
        }

        BuildAppearance((RectTransform)pages[0].transform, settings);
        BuildInteraction((RectTransform)pages[1].transform, settings);
        BuildBehavior((RectTransform)pages[2].transform, settings);
        BuildDesktop((RectTransform)pages[3].transform, settings);
        ShowPage(0);
    }

    private void BuildAppearance(RectTransform page, ShowMediaSettings settings)
    {
        DrawRow(page, "头部光环", 64);
        BuildToggle(page, 71, () => settings.HaloVisible, settings.ToggleHalo);
        DrawRow(page, "脉冲射线", 118);
        BuildToggle(page, 125, () => settings.Pulses, settings.TogglePulses);
    }

    private void BuildInteraction(RectTransform page, ShowMediaSettings settings)
    {
        DrawRow(page, "鼠标感知", 64);
        BuildToggle(page, 71, () => settings.PointerReaction, settings.TogglePointerReaction);
        Label(page, "人偶会观察靠近的鼠标，并在鼠标贴近脸部时让开。", 0, 123, 518, 36, 16, Muted);
        Fill(page, "Shortcut separator", 0, 187, 518, 1, Line);
        Label(page, "右键点击人偶", 0, 201, 200, 42, 18, Accent);
        Label(page, "打开或收起投影设置", 204, 201, 314, 42, 18, Ink);
        Label(page, "左键拖动", 0, 250, 200, 42, 18, Accent);
        Label(page, "移动人偶或拾取珍珠", 204, 250, 314, 42, 18, Ink);
    }

    private void BuildBehavior(RectTransform page, ShowMediaSettings settings)
    {
        DrawRow(page, "冥想后恢复活动", 64);
        BuildToggle(page, 71, () => settings.ResumeMeditation, settings.ToggleMeditation);
        Label(page, "启用后，五块卵石在冥想时偶尔会自行恢复活动。", 0, 123, 518, 36, 16, Muted);
        DrawRow(page, "原版 ShowMedia 放映", 182);
        Control(page, "播放", 418, 189, 100, 35, settings.PlayOriginalSlides, out _);
        Label(page, "播放中按 Esc 或右键点击人偶可退出。", 0, 238, 518, 36, 16, Muted);
    }

    private void BuildDesktop(RectTransform page, ShowMediaSettings settings)
    {
        DrawRow(page, "窗口置顶", 64);
        BuildToggle(page, 71, () => settings.AlwaysOnTop, settings.ToggleAlwaysOnTop);
        DrawRow(page, "设置位置", 118);
        Text placementLabel = null;
        Control(page, PlacementNames[settings.Placement], 360, 125, 158, 35, () =>
        {
            settings.CyclePlacement();
            placementLabel.text = PlacementNames[settings.Placement];
        }, out placementLabel);
    }

    private void BuildToggle(RectTransform parent, float y, Func<bool> read, Action change)
    {
        Text label = null;
        Image face = null;
        face = Control(parent, "", 418, y, 100, 35, () =>
        {
            change();
            Refresh();
        }, out label);
        Refresh();

        void Refresh()
        {
            bool isOn = read();
            face.color = isOn ? new Color32(12, 144, 102, 175) : new Color32(16, 64, 54, 155);
            label.text = isOn ? "开启" : "关闭";
            label.color = isOn ? Accent : Ink;
        }
    }

    private void ShowPage(int index)
    {
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == index);
            tabs[i].color = i == index ? new Color32(12, 144, 102, 175) : new Color32(16, 64, 54, 155);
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

    private Image Control(RectTransform parent, string value, float x, float y, float w, float h,
        UnityEngine.Events.UnityAction action, out Text label)
    {
        Image image = Fill(parent, value + " control", x, y, w, h, new Color32(16, 89, 70, 165), true);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = Color.white;
        colors.normalColor = new Color(0.84f, 0.89f, 0.88f);
        colors.selectedColor = new Color(0.88f, 1f, 0.96f);
        colors.pressedColor = new Color(0.66f, 0.82f, 0.77f);
        button.colors = colors;
        button.onClick.AddListener(action);
        label = Label(image.rectTransform, value, 0, 0, w, h, 16, Ink, TextAnchor.MiddleCenter);
        return image;
    }

    private void DrawRow(RectTransform parent, string label, float y)
    {
        Fill(parent, "Row rule", 0, y, 518, 1, Line);
        Label(parent, label, 0, y, 214, 49, 18, Ink);
    }

    private static void DrawCorners(RectTransform parent, float width, float height)
    {
        const float length = 18f;
        const float thickness = 2f;
        foreach (float x in new[] { 0f, width - thickness })
        foreach (float y in new[] { 0f, height - thickness })
        {
            Fill(parent, "Corner", x, y == 0 ? 0 : height - length, thickness, length, Accent);
            Fill(parent, "Corner", x == 0 ? 0 : width - length, y, length, thickness, Accent);
        }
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
