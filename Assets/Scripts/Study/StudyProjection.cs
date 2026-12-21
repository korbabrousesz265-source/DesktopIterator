using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed partial class StudyProjection
{
    private static readonly Color Field = new Color32(33, 24, 20, 187);
    private static readonly Color Accent = new Color32(255, 215, 139, 255);
    private static readonly Color Paper = new Color32(255, 247, 221, 255);
    private static readonly Color Muted = new Color32(242, 221, 185, 255);
    private static readonly Color Dim = new Color32(235, 183, 110, 92);
    private static readonly Color Amber = new Color32(255, 174, 117, 255);
    private static readonly Vector2 Size = new Vector2(712, 520);

    private readonly GameObject root;
    private readonly RectTransform screen;
    private readonly RectTransform frame;
    private readonly RectTransform projectionContent;
    private readonly CanvasGroup contentFade;
    private readonly RectTransform reminder;
    private readonly RectTransform target;
    private readonly CanvasGroup light;
    private readonly RectTransform emitter;
    private readonly Font font;
    private GameObject ownedEventSystem;
    private RectTransform page;
    private RectTransform closeButton;
    private RectTransform todayAction;
    private RectTransform viewport;
    private RectTransform footer;
    private VerticalLayoutGroup body;
    private float bodyWidth;
    private bool reviewing;
    private CanvasGroup revealedAnswer;
    private float answerRevealTime;
    private Vector2Int settledViewport;
    private Vector2 settledCenter;
    private bool centered;
    private bool ready;

    internal StudyProjection(Transform owner)
    {
        root = new GameObject("Study projection", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        root.transform.SetParent(owner, false);
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        screen = root.GetComponent<RectTransform>();
        font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI" }, 20);

        var shader = Resources.Load<Shader>("StudyPearlLight");
        fieldMaterial = new Material(shader);
        reminderMaterial = new Material(shader);
        glow = SoftSpot();
        PaintInscription(0);
        emitter = Rect(screen, "Pearl emitter");
        emitter.gameObject.AddComponent<Canvas>();
        light = emitter.gameObject.AddComponent<CanvasGroup>();
        rays = Rect(emitter, "Projected beams").gameObject.AddComponent<StudyLightFan>();
        rays.texture = glow;
        rays.raycastTarget = false;
        Spot(emitter, Accent, Vector2.zero, new Vector2(50, 50));
        Spot(emitter, Paper, Vector2.zero, new Vector2(14, 14));

        frame = Rect(screen, "Hologram");
        frame.sizeDelta = Size;
        field = LightField(frame, fieldMaterial, ink);
        projectionContent = Rect(frame, "Reading layer");
        projectionContent.StretchToParent();
        contentFade = projectionContent.gameObject.AddComponent<CanvasGroup>();

        reminder = Rect(screen, "Daily reminder");
        reminder.sizeDelta = new Vector2(380, 90);
        reminderMaterial.SetVector("_Geometry", new Vector4(586, 186, 46, 17));
        LightField(reminder, reminderMaterial, ink).sizeDelta = new Vector2(586, 186);
        target = Rect(screen, "Pearl receiving area");
        Spot(target, Field, Vector2.zero, new Vector2(182, 52));
        Caption(target, "交给人偶", 15, Paper, 0, 0, 100);
        Box(target, "Receiving line", new Vector2(0, -14), new Vector2(52, 1.4f), Accent);

        Animate(Vector2.zero, Vector2.zero, 0f, false);
        HideReminder();
        ShowTarget(Vector2.zero, false);
    }

    internal bool Contains(Vector2 point) =>
        (ready && (Hit(viewport, point) || Hit(closeButton, point) || Hit(footer, point) || Hit(todayAction, point))) ||
        Hit(reminder, point);

    private static bool Hit(RectTransform area, Vector2 point) =>
        area != null && area.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(area, point);

    private void EnsureInput()
    {
        if (EventSystem.current == null)
            ownedEventSystem = new GameObject("Study input", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    internal void Animate(Vector2 pearl, Vector2 puppet, float progress, bool opening)
    {
        bool visible = progress > 0f;
        SetVisible(frame.gameObject, visible);
        SetVisible(emitter.gameObject, visible);
        ready = opening && progress >= 1f;
        contentFade.blocksRaycasts = ready;
        contentFade.interactable = ready;
        if (!visible)
        {
            centered = false;
            return;
        }

        float scale = Mathf.Min(Mathf.Clamp(Screen.height / 950f, 0.78f, 1.25f),
            Mathf.Min((Screen.width - 24f) / Size.x, (Screen.height - 24f) / Size.y));
        var currentViewport = new Vector2Int(Screen.width, Screen.height);
        if (!centered || currentViewport != settledViewport)
        {
            settledCenter = ProjectionCenter(pearl, puppet, scale);
            settledViewport = currentViewport;
            centered = true;
        }

        // Projection remains stationary while the hand and the point of emission move.
        frame.anchoredPosition = ScreenLocal(settledCenter);
        frame.localScale = Vector3.one * scale;
        emitter.anchoredPosition = ScreenLocal(pearl);
        light.alpha = EasePhase(progress, 0, 0.21f);
        float beam = EasePhase(progress, 0.14f, 0.47f);
        rays.Project(settledCenter - pearl, field.sizeDelta * scale, beam, ink);
        float lit = EasePhase(progress, 0.25f, 0.56f);
        float calibration = opening ? Mathf.InverseLerp(0.22f, 0.85f, progress) : 1;
        float settled = opening ? EasePhase(progress, 0.53f, 0.86f) : 1;
        fieldMaterial.SetVector("_Phase", new Vector4(lit, calibration, settled, todayAction == null ? 1 : 0));
        contentFade.alpha = EasePhase(progress, 0.58f, 1);
        if (revealedAnswer != null)
            revealedAnswer.alpha = EasePhase(Time.unscaledTime - answerRevealTime, 0, 0.12f);
    }

    internal static Vector2 ProjectionCenter(Vector2 pearl, Vector2 puppet, float scale)
    {
        Vector2 padding = Size * (scale * 0.5f) + Vector2.one * 12;
        float side = puppet.x < Screen.width * 0.5f ? 1 : -1;
        float x = Mathf.Clamp(pearl.x + side * 374 * scale, padding.x, Screen.width - padding.x);
        float top = Screen.height - padding.y;
        float y = pearl.y + 240 * scale;
        if (y > top && pearl.y - padding.y > top - pearl.y)
            y = pearl.y - 240 * scale;
        return new Vector2(x, Mathf.Clamp(y, padding.y, top));
    }

    private static void SetVisible(GameObject item, bool visible)
    {
        if (item.activeSelf != visible)
            item.SetActive(visible);
    }

    private static float EasePhase(float value, float start, float end) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));

    internal void ShowTarget(Vector2 origin, bool visible)
    {
        SetVisible(target.gameObject, visible);
        if (visible)
            target.anchoredPosition = ScreenLocal(origin + new Vector2(0, 52));
    }

    internal void ShowReminder(Vector2 origin, string message, Action open, Action snooze, Action mute)
    {
        EnsureInput();
        reminder.gameObject.SetActive(true);
        Transform old = reminder.Find("Reminder content");
        if (old != null)
        {
            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
        }
        var content = Rect(reminder, "Reminder content");
        Caption(content, message, 17, Paper, 0, 14, 344);
        Place(Button(content, "开始复习", open, true), new Vector2(-118, -20), new Vector2(110, 32));
        Place(Button(content, "稍后", snooze, false), new Vector2(0, -20), new Vector2(108, 32));
        Place(Button(content, "今天不再提醒", mute, false), new Vector2(118, -20), new Vector2(110, 32));
        PositionReminder(origin);
    }

    internal void PositionReminder(Vector2 origin)
    {
        float scale = Mathf.Min(1f, (Screen.width - 16f) / reminder.sizeDelta.x);
        reminder.localScale = Vector3.one * scale;
        float halfWidth = reminder.sizeDelta.x * scale * 0.5f + 8;
        float y = origin.y + 110f <= Screen.height - 68 ? origin.y + 110f : origin.y - 110f;
        var center = new Vector2(Mathf.Clamp(origin.x, halfWidth, Screen.width - halfWidth),
            Mathf.Clamp(y, 68f, Mathf.Max(68f, Screen.height - 68f)));
        reminder.anchoredPosition = ScreenLocal(center);
    }

    internal void HideReminder() => reminder.gameObject.SetActive(false);

    private void ResetPage(Action close, string status, float closeX)
    {
        EnsureInput();
        if (page != null)
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                EventSystem.current.currentSelectedGameObject.transform.IsChildOf(page))
                EventSystem.current.SetSelectedGameObject(null);
            page.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(page.gameObject);
        }
        revealedAnswer = null;
        viewport = footer = todayAction = null;
        body = null;
        page = Rect(projectionContent, "Page");
        closeButton = Button(page, "收起  Esc", close, false);
        Place(closeButton, new Vector2(closeX, 194), new Vector2(92, 32));
        if (!string.IsNullOrEmpty(status))
        {
            var label = Label(page, status, 14, Amber, TextAnchor.MiddleCenter, true);
            Place(label.rectTransform, new Vector2(0, -232), new Vector2(482, 46));
        }
    }

    internal void BeginPage(string title, Action close, string status, string context, float? reviewProgress)
    {
        reviewing = reviewProgress.HasValue;
        bodyWidth = reviewing ? 414 : 600;
        ResetPage(close, status, reviewing ? 180 : 260);
        SetField(new Vector2(reviewing ? 712 : 960, 680), 230, 24, reviewProgress ?? 0);
        Caption(page, title, 22, Paper, 0, 189, 220);
        if (!string.IsNullOrEmpty(context))
            Caption(page, context, 16, Accent, -bodyWidth / 2 + 55, 190, 116);
        const float top = 151;
        float bottom = reviewing ? -132 : -199;
        viewport = Rect(page, "Scrollable page");
        Place(viewport, new Vector2(0, (top + bottom) * 0.5f), new Vector2(bodyWidth, top - bottom));
        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 36f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        viewport.gameObject.AddComponent<RectMask2D>();
        Fill(viewport, "Scroll hit area", Color.clear, true).rectTransform.StretchToParent();
        RectTransform content = Rect(viewport, "Content");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        body = content.gameObject.AddComponent<VerticalLayoutGroup>();
        body.padding = new RectOffset(0, 0, 2, 5);
        body.spacing = reviewing ? 8 : 5;
        body.childForceExpandHeight = false;
        body.childControlHeight = true;
        body.childControlWidth = true;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
    }

    internal void Note(string text, bool emphasis = false, bool animate = false)
    {
        RectTransform row = Rect((RectTransform)body.transform, "Text row");
        Text label = Label(row, text, emphasis ? 21 : 16, emphasis ? Paper : Muted,
            reviewing && !emphasis ? TextAnchor.UpperCenter : TextAnchor.UpperLeft, true);
        Inset(label.rectTransform, 10f, 6f);
        float height = label.cachedTextGeneratorForLayout.GetPreferredHeight(text,
            label.GetGenerationSettings(new Vector2(bodyWidth - 20f, 0f)));
        row.gameObject.AddComponent<LayoutElement>().preferredHeight =
            Mathf.Max(emphasis ? 42 : 24, Mathf.Ceil(height / label.pixelsPerUnit) + 14f);
        if (emphasis)
            Box(row, "Reading mark", Vector2.zero, new Vector2(1.5f, 16), Accent).rectTransform
                .SetAnchorLeft(3f);
        if (animate)
        {
            revealedAnswer = row.gameObject.AddComponent<CanvasGroup>();
            revealedAnswer.alpha = 0f;
            answerRevealTime = Time.unscaledTime;
        }
    }

    internal void Actions(params (string label, Action action, bool primary)[] buttons)
    {
        RectTransform row = Rect((RectTransform)body.transform, "Actions");
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
        BuildActions(row, buttons);
    }

    internal void BottomActions(params (string label, Action action, bool primary)[] buttons)
    {
        footer = Rect(page, "Review controls");
        Place(footer, new Vector2(0, -176), new Vector2(466, 42));
        BuildActions(footer, buttons);
    }

    private void BuildActions(RectTransform row, params (string label, Action action, bool primary)[] buttons)
    {
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10;
        layout.childControlWidth = layout.childControlHeight = true;
        foreach (var action in buttons)
        {
            RectTransform control = Button(row, action.label, action.action, action.primary);
            control.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        }
    }

    internal InputField Input(string label, string text, bool multiline = false)
    {
        Note(label);
        Image backing = Fill((RectTransform)body.transform, "Input", Field, true);
        RectTransform field = backing.rectTransform;
        field.gameObject.AddComponent<LayoutElement>().preferredHeight = multiline ? 66 : 32;
        var mark = Underline(field, Accent);
        var input = field.gameObject.AddComponent<InputField>();
        input.targetGraphic = mark;
        Text value = Label(field, "", 17, Paper, multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft, multiline);
        Inset(value.rectTransform, 11f, 5f);
        input.textComponent = value;
        input.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
        input.text = text;
        return input;
    }

    private RectTransform Button(RectTransform parent, string text, Action clicked, bool primary)
    {
        Image image = Fill(parent, "Command", Color.clear, true);
        var mark = Underline(image.rectTransform, primary ? Accent : Muted);
        SetButton(image, mark, clicked);
        Text label = Label(image.rectTransform, text, primary ? 17 : 15,
            clicked == null ? new Color32(178, 161, 139, 200) : primary ? Accent : Paper,
            TextAnchor.MiddleCenter, false);
        label.rectTransform.StretchToParent();
        mark.rectTransform.anchorMin = mark.rectTransform.anchorMax = new Vector2(0.5f, 0);
        mark.rectTransform.sizeDelta = new Vector2(primary ? label.preferredWidth + 20 : 22, primary ? 2 : 1);
        if (primary)
        {
            var shine = Spot(image.rectTransform, new Color(1, 0.65f, 0.27f, 0.30f),
                new Vector2(0, -6), new Vector2(label.preferredWidth + 72, 39));
            shine.SetAsFirstSibling();
        }
        return image.rectTransform;
    }

    private static Image Underline(RectTransform parent, Color color)
    {
        Image line = Box(parent, "Focus line", new Vector2(0, 2), new Vector2(0, 1.5f), color);
        line.rectTransform.anchorMin = Vector2.zero;
        line.rectTransform.anchorMax = Vector2.right;
        return line;
    }

    private static void SetButton(Image image, Graphic highlight, Action clicked)
    {
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = highlight;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.75f, 0.65f, 0.54f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(1f, 0.69f, 0.38f);
        colors.disabledColor = new Color(0.35f, 0.31f, 0.23f, 0.64f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.interactable = clicked != null;
        if (clicked != null)
            button.onClick.AddListener(() => clicked());
    }

    private Text Label(RectTransform parent, string text, int size, Color color, TextAnchor alignment, bool wrap)
    {
        Text label = Rect(parent, "Text").gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.supportRichText = false;
        label.raycastTarget = false;
        label.alignment = alignment;
        label.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.color = color;
        label.text = text;
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(20, 11, 7, 245);
        outline.effectDistance = new Vector2(1f, -1f);
        return label;
    }

    private static RectTransform Rect(RectTransform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static Image Fill(RectTransform parent, string name, Color color, bool hit)
    {
        Image image = Rect(parent, name).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = hit;
        return image;
    }

    private static Image Box(RectTransform parent, string name, Vector2 point, Vector2 size, Color color)
    {
        Image image = Fill(parent, name, color, false);
        Place(image.rectTransform, point, size);
        return image;
    }

    private static void Place(RectTransform rect, Vector2 point, Vector2 size)
    {
        rect.anchoredPosition = point;
        rect.sizeDelta = size;
    }

    private static void Inset(RectTransform rect, float x, float y)
    {
        rect.StretchToParent();
        rect.offsetMin = new Vector2(x, y);
        rect.offsetMax = new Vector2(-x, -y);
    }

    private static Vector2 ScreenLocal(Vector2 position) =>
        position - new Vector2(Screen.width, Screen.height) * 0.5f;

    internal void Destroy()
    {
        UnityEngine.Object.Destroy(root);
        UnityEngine.Object.Destroy(font);
        UnityEngine.Object.Destroy(ink);
        UnityEngine.Object.Destroy(glow);
        UnityEngine.Object.Destroy(fieldMaterial);
        UnityEngine.Object.Destroy(reminderMaterial);
        UnityEngine.Object.Destroy(ownedEventSystem);
    }
}

internal static class StudyRectExtensions
{
    internal static void StretchToParent(this RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    internal static void SetAnchorLeft(this RectTransform rect, float x)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
    }
}
