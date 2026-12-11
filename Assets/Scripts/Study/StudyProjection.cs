using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed partial class StudyProjection
{
    private static readonly Color Field = new Color32(5, 24, 25, 213);
    private static readonly Color Control = new Color32(7, 34, 33, 210);
    private static readonly Color Accent = new Color32(81, 247, 180, 255);
    private static readonly Color Paper = new Color32(231, 255, 245, 255);
    private static readonly Color Muted = new Color32(174, 223, 207, 255);
    private static readonly Color Dim = new Color32(63, 163, 138, 179);
    private static readonly Color Amber = new Color32(255, 205, 133, 255);
    private static readonly Vector2 Size = new Vector2(756f, 440f);
    private const float BodyWidth = 688f;

    private readonly GameObject root;
    private readonly RectTransform screen;
    private readonly RectTransform frame;
    private readonly CanvasGroup chrome;
    private readonly RectTransform projectionContent;
    private readonly RectMask2D reveal;
    private readonly CanvasGroup contentFade;
    private readonly RectTransform reminder;
    private readonly Image reminderLink;
    private readonly RectTransform reminderNode;
    private readonly RectTransform target;
    private readonly CanvasGroup light;
    private readonly RectTransform emitter;
    private readonly Image[] rays = new Image[2];
    private readonly Image[] sockets = new Image[2];
    private readonly Image scan;
    private readonly Font font;
    private GameObject ownedEventSystem;
    private RectTransform page;
    private RectTransform closeButton;
    private RectTransform viewport;
    private RectTransform footer;
    private VerticalLayoutGroup body;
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

        RectTransform lightRoot = Rect(screen, "Pearl light");
        light = lightRoot.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < rays.Length; i++)
        {
            rays[i] = Fill(lightRoot, "Beam", i == 0 ? Muted : Dim, false);
            sockets[i] = Box(lightRoot, "Beam junction", Vector2.zero, new Vector2(5, 3), Accent);
        }
        emitter = Rect(lightRoot, "Emitter");
        Box(emitter, "Core", Vector2.zero, new Vector2(5, 5), Paper);
        DrawArc(emitter, Vector2.zero, 9, -30, 60, 5, 1f, Accent);
        DrawArc(emitter, Vector2.zero, 9, 150, 240, 5, 1f, Dim);

        frame = Rect(screen, "Hologram");
        frame.sizeDelta = Size;
        var rim = Rect(frame, "Projection outline");
        chrome = rim.gameObject.AddComponent<CanvasGroup>();
        DrawFrame(rim);

        projectionContent = Rect(frame, "Page reveal");
        projectionContent.StretchToParent();
        reveal = projectionContent.gameObject.AddComponent<RectMask2D>();
        contentFade = projectionContent.gameObject.AddComponent<CanvasGroup>();
        scan = Box(frame, "Scan highlight", Vector2.zero, new Vector2(BodyWidth, 1.4f), Accent);

        reminderLink = Fill(screen, "Reminder link", Dim, false);
        reminder = Rect(screen, "Daily reminder");
        reminder.sizeDelta = new Vector2(380, 88);
        Box(reminder, "Local backing", Vector2.zero, new Vector2(365, 84), Field);
        Trace(reminder, Paper, 1.4f, new Vector2(-190, 20), new Vector2(-190, 35),
            new Vector2(-181, 44), new Vector2(-74, 44));
        Trace(reminder, Dim, 1.2f, new Vector2(56, -44), new Vector2(174, -44),
            new Vector2(190, -28), new Vector2(190, 20));
        reminderNode = Box(reminder, "Link node", new Vector2(0, -44), new Vector2(5, 5), Accent).rectTransform;

        target = Rect(screen, "Pearl receiving area");
        Place(Label(target, "交给人偶", 15, Paper, TextAnchor.MiddleCenter, false).rectTransform,
            Vector2.zero, new Vector2(100, 24));
        Trace(target, Accent, 1.2f, new Vector2(-50, 8), new Vector2(-50, -10), new Vector2(-34, -10));
        Trace(target, Accent, 1.2f, new Vector2(50, 8), new Vector2(50, -10), new Vector2(34, -10));

        Animate(Vector2.zero, Vector2.zero, 0f, false);
        HideReminder();
        ShowTarget(Vector2.zero, false);
    }

    internal bool Contains(Vector2 point) =>
        (ready && (Hit(viewport, point) || Hit(closeButton, point) || Hit(footer, point))) ||
        ContainsReminder(point);

    internal bool ContainsReminder(Vector2 point) => Hit(reminder, point);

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
        SetVisible(light.gameObject, visible);
        ready = opening && progress >= 1f;
        contentFade.blocksRaycasts = ready;
        contentFade.interactable = ready;
        if (!visible)
        {
            centered = false;
            return;
        }

        float scale = Mathf.Min(Mathf.Clamp(Screen.height / 950f, 0.78f, 1.25f),
            (Screen.width - 24f) / Size.x, (Screen.height - 24f) / Size.y);
        Vector2 restingHalf = Size * scale * 0.5f;
        var currentViewport = new Vector2Int(Screen.width, Screen.height);
        if (!centered || currentViewport != settledViewport)
        {
            settledCenter = ProjectionCenter(pearl, puppet, restingHalf, scale);
            settledViewport = currentViewport;
            centered = ready;
        }
        float frameProgress = EasePhase(progress, 0.14f, 0.76f);
        Vector2 position = Vector2.Lerp(pearl, settledCenter, EasePhase(progress, 0.05f, 0.76f));
        var stretch = new Vector2(Mathf.Lerp(0.34f, 1f, frameProgress), Mathf.Lerp(0.04f, 1f, frameProgress));
        frame.anchoredPosition = ScreenLocal(position);
        frame.localScale = new Vector3(stretch.x * scale, stretch.y * scale, 1f);
        chrome.alpha = EasePhase(progress, 0.17f, 0.66f);

        float written = EasePhase(progress, 0.39f, 0.97f);
        reveal.padding = new Vector4(0, (1f - written) * Size.y, 0, 0);
        contentFade.alpha = EasePhase(progress, 0.39f, 0.64f);
        bool scanning = written > 0f && written < 1f;
        SetVisible(scan.gameObject, scanning);
        if (scanning)
        {
            scan.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(Size.y / 2, -Size.y / 2, written));
            scan.color = new Color(Accent.r, Accent.g, Accent.b, Mathf.Lerp(0.55f, 0.12f, written));
        }

        emitter.anchoredPosition = ScreenLocal(pearl);
        light.alpha = EasePhase(progress, 0f, 0.19f);
        float raySide = Mathf.Sign(pearl.y - position.y);
        Vector2 edge = Vector2.Scale(restingHalf, stretch);
        float junction = Mathf.Clamp(pearl.x - position.x, -edge.x + 56f * scale, edge.x - 56f * scale);
        float beam = EasePhase(progress, 0.04f, 0.42f);
        for (int i = 0; i < rays.Length; i++)
        {
            var endpoint = position + new Vector2(Mathf.Clamp(junction + (i == 0 ? -44f : 44f) * scale,
                -edge.x, edge.x), raySide * edge.y);
            SetLine(rays[i], ScreenLocal(pearl), ScreenLocal(Vector2.Lerp(pearl, endpoint, beam)), i == 0 ? 1.3f : 1f);
            sockets[i].rectTransform.anchoredPosition = ScreenLocal(endpoint);
            sockets[i].color = new Color(Accent.r, Accent.g, Accent.b, EasePhase(progress, 0.29f, 0.65f));
        }

        if (revealedAnswer != null)
            revealedAnswer.alpha = EasePhase(Time.unscaledTime - answerRevealTime, 0f, 0.19f);
    }

    private static Vector2 ProjectionCenter(Vector2 pearl, Vector2 puppet, Vector2 half, float scale)
    {
        const float margin = 12f;
        float above = Mathf.Min(puppet.y + 8f * scale, pearl.y + 52f * scale);
        float below = Mathf.Min(puppet.y - 18f * scale, pearl.y - 36f * scale);
        bool fitsAbove = above + half.y * 2 <= Screen.height - margin;
        bool fitsBelow = below - half.y * 2 >= margin;
        bool placeAbove = fitsAbove || (!fitsBelow && pearl.y <= Screen.height * 0.5f);
        float y = placeAbove ? above + half.y : below - half.y;
        float inward = Mathf.Clamp((Screen.width * 0.5f - puppet.x) * 0.48f, -160f * scale, 160f * scale);
        return new Vector2(Mathf.Clamp(puppet.x + inward, half.x + margin, Screen.width - half.x - margin),
            Mathf.Clamp(y, half.y + margin, Screen.height - half.y - margin));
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
        reminderLink.gameObject.SetActive(true);
        Transform old = reminder.Find("Reminder content");
        if (old != null)
        {
            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
        }
        var content = Rect(reminder, "Reminder content");
        Place(Label(content, message, 17, Paper, TextAnchor.MiddleCenter, false).rectTransform,
            new Vector2(0, 18), new Vector2(344, 30));
        Place(Button(content, "开始复习", open, true), new Vector2(-118, -20), new Vector2(110, 30));
        Place(Button(content, "稍后", snooze, false), new Vector2(0, -20), new Vector2(108, 30));
        Place(Button(content, "今天不再提醒", mute, false), new Vector2(118, -20), new Vector2(110, 30));
        PositionReminder(origin);
    }

    internal void PositionReminder(Vector2 origin)
    {
        float scale = Mathf.Min(1f, (Screen.width - 16f) / reminder.sizeDelta.x);
        reminder.localScale = Vector3.one * scale;
        float halfWidth = reminder.sizeDelta.x * scale * 0.5f + 8;
        float y = origin.y + 95f <= Screen.height - 48 ? origin.y + 95f : origin.y - 95f;
        var center = new Vector2(Mathf.Clamp(origin.x, halfWidth, Screen.width - halfWidth),
            Mathf.Clamp(y, 48f, Mathf.Max(48f, Screen.height - 48f)));
        reminder.anchoredPosition = ScreenLocal(center);
        float side = Mathf.Sign(origin.y - center.y);
        var node = center + new Vector2(0, side * reminder.sizeDelta.y * scale * 0.5f);
        reminderNode.anchoredPosition = new Vector2(0, side * reminder.sizeDelta.y * 0.5f);
        SetLine(reminderLink, ScreenLocal(Vector2.MoveTowards(origin, node, 13f)), ScreenLocal(node), 1f);
    }

    internal void HideReminder()
    {
        reminder.gameObject.SetActive(false);
        reminderLink.gameObject.SetActive(false);
    }

    internal void BeginPage(string title, Action close, string status, string context = null, bool dockActions = false)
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
        footer = null;
        page = Rect(projectionContent, "Page");
        Image titleBacking = Box(page, "Heading backing", Vector2.zero, new Vector2(1, 34), Field);
        Text heading = Label(page, title, 24, Paper, TextAnchor.MiddleLeft, false);
        float titleWidth = Mathf.Clamp(heading.preferredWidth + 20f, 106f, 340f);
        Place(titleBacking.rectTransform, new Vector2(-344 + titleWidth * 0.5f, 183), new Vector2(titleWidth, 34));
        Place(heading.rectTransform, titleBacking.rectTransform.anchoredPosition, new Vector2(titleWidth - 20f, 39));
        closeButton = Button(page, "收起  Esc", close, false);
        Place(closeButton, new Vector2(298, 183), new Vector2(92, 32));
        if (!string.IsNullOrEmpty(context))
        {
            Box(page, "Progress backing", new Vector2(194, 183), new Vector2(84, 27), Field);
            Place(Label(page, context, 15, Muted, TextAnchor.MiddleCenter, false).rectTransform,
                new Vector2(194, 183), new Vector2(84, 27));
        }
        bool hasStatus = !string.IsNullOrEmpty(status);
        if (hasStatus)
        {
            Box(page, "Status backing", new Vector2(0, -200), new Vector2(BodyWidth, 29), Field);
            Place(Label(page, status, 14, Amber, TextAnchor.MiddleLeft, true).rectTransform,
                new Vector2(0, -200), new Vector2(BodyWidth - 20, 29));
        }

        const float top = 149f;
        float bottom = dockActions ? -143f : hasStatus ? -178f : -196f;
        viewport = Rect(page, "Scrollable page");
        Place(viewport, new Vector2(0, (top + bottom) * 0.5f), new Vector2(BodyWidth, top - bottom));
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
        body.spacing = 8;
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
        RectTransform backing = Fill(row, "Reading backing", Field, false).rectTransform;
        Text label = Label(row, text, emphasis ? 22 : 16, emphasis ? Paper : Muted, TextAnchor.UpperLeft, true);
        Inset(label.rectTransform, 10f, 6f);
        backing.anchorMin = Vector2.zero;
        backing.anchorMax = new Vector2(0f, 1f);
        backing.pivot = new Vector2(0f, 0.5f);
        backing.sizeDelta = new Vector2(Mathf.Min(label.preferredWidth + 20f, BodyWidth), 0f);
        float height = label.cachedTextGeneratorForLayout.GetPreferredHeight(text,
            label.GetGenerationSettings(new Vector2(BodyWidth - 20f, 0f)));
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
        Place(footer, new Vector2(0, -167), new Vector2(BodyWidth, 36));
        BuildActions(footer, buttons);
    }

    private void BuildActions(RectTransform row, (string label, Action action, bool primary)[] buttons)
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
        field.gameObject.AddComponent<LayoutElement>().preferredHeight = multiline ? 78 : 32;
        var mark = CommandMark(field, Dim);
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
        var marks = CommandMark(image.rectTransform, primary ? Accent : Muted);
        Image backing = Box(image.rectTransform, "Command backing", Vector2.zero, Vector2.zero, primary ? Control : Field);
        SetButton(image, marks, clicked);
        Text label = Label(image.rectTransform, text, 15, clicked == null ? Muted : primary ? Accent : Paper,
            TextAnchor.MiddleCenter, false);
        label.rectTransform.StretchToParent();
        backing.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        backing.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        backing.rectTransform.sizeDelta = new Vector2(label.preferredWidth + 24f, -7f);
        return image.rectTransform;
    }

    private static void SetButton(Image image, Graphic highlight, Action clicked)
    {
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = highlight;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.69f, 0.8f, 0.77f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.52f, 0.85f, 0.71f);
        colors.disabledColor = new Color(0.28f, 0.40f, 0.36f, 0.84f);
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
        outline.effectColor = new Color32(2, 18, 18, 222);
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
