using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class StudyProjection
{
    private static void DrawFrame(RectTransform rim)
    {
        Trace(rim, Paper, 1.4f, new Vector2(-377, 159), new Vector2(-377, 204),
            new Vector2(-363, 218), new Vector2(-217, 218));
        Trace(rim, Paper, 1.4f, new Vector2(180, 218), new Vector2(364, 218),
            new Vector2(377, 205), new Vector2(377, 143));
        Trace(rim, Paper, 1.4f, new Vector2(-377, -139), new Vector2(-377, -204),
            new Vector2(-363, -218), new Vector2(-233, -218));
        Trace(rim, Paper, 1.4f, new Vector2(207, -218), new Vector2(362, -218),
            new Vector2(377, -203), new Vector2(377, -145));
        Trace(rim, Dim, 1f, new Vector2(-377, 125), new Vector2(-377, -58),
            new Vector2(-367, -68), new Vector2(-367, -109));
        Trace(rim, Dim, 1f, new Vector2(377, 109), new Vector2(377, 26),
            new Vector2(367, 16), new Vector2(367, -115));
        Trace(rim, Dim, 1.2f, new Vector2(-344, 154), new Vector2(-211, 154),
            new Vector2(-199, 162), new Vector2(144, 162), new Vector2(158, 154), new Vector2(344, 154));
        Box(rim, "Header node", new Vector2(-211, 154), new Vector2(4, 4), Accent);
        Box(rim, "Header node", new Vector2(158, 154), new Vector2(4, 4), Accent);
        Trace(rim, Dim, 1f, new Vector2(-218, -218), new Vector2(-181, -218),
            new Vector2(-169, -210), new Vector2(-92, -210));
        Trace(rim, Dim, 1f, new Vector2(114, -210), new Vector2(164, -210),
            new Vector2(175, -218), new Vector2(193, -218));

        // Irregular short marks stay on the perimeter, clear of text and hit targets.
        for (int i = 0; i < 16; i++)
        {
            float y = (i % 4) * 2f;
            float width = 2f + (i * 7 % 5);
            Box(rim, "Edge trace", new Vector2(-181 + i * 9f, 214 - y),
                new Vector2(width, 1f), i % 4 == 0 ? Accent : Dim);
            Box(rim, "Edge trace", new Vector2(-26 + i * 8f, -214 + y),
                new Vector2(width, 1f), i % 5 == 0 ? Accent : Dim);
        }
    }

    internal void TodaySummary(int due, int overdue, int fresh, int pending, int reviewed)
    {
        RectTransform summary = Rect((RectTransform)body.transform, "Today summary");
        summary.gameObject.AddComponent<LayoutElement>().preferredHeight = 138;
        Vector2 pearl = new Vector2(-227, 0);
        DrawArc(summary, pearl, 58, -57, 235, 32, 1.3f, Dim);
        DrawArc(summary, pearl, 50, -92, 203, 30, 1f, Muted);
        if (reviewed + pending > 0)
        {
            float progress = reviewed / (float)(reviewed + pending);
            if (progress > 0f)
                DrawArc(summary, pearl, 58, 90f - progress * 290f, 90f, 32, 2.1f, Accent);
        }
        for (int i = 0; i < 8; i++)
        {
            float angle = i * 45f;
            Trace(summary, Dim, 1.1f, Polar(pearl, 58, angle), Polar(pearl, 64, angle));
        }
        Box(summary, "Count backing", pearl, new Vector2(78, 56), Field);
        Place(Label(summary, pending.ToString(), 29, Paper, TextAnchor.MiddleCenter, false).rectTransform,
            pearl + new Vector2(0, 10), new Vector2(75, 34));
        Place(Label(summary, "当前可复习", 12, Muted, TextAnchor.MiddleCenter, false).rectTransform,
            pearl + new Vector2(0, -16), new Vector2(75, 20));

        Trace(summary, Accent, 1.2f, pearl + new Vector2(57, 0), new Vector2(-138, 0),
            new Vector2(-108, 31), new Vector2(-78, 31));
        Trace(summary, Dim, 1f, new Vector2(-138, 0), new Vector2(-114, -24),
            new Vector2(-78, -24));
        Box(summary, "Count rows backing", new Vector2(113, 0), new Vector2(372, 128), Field);
        TodayCount(summary, "到期", due, 39, Accent);
        TodayCount(summary, "逾期", overdue, 13, overdue > 0 ? Amber : Muted);
        TodayCount(summary, "新卡", fresh, -13, Accent);
        Place(Label(summary, $"今天已复习 {reviewed} 张", 14, Muted, TextAnchor.MiddleLeft, false).rectTransform,
            new Vector2(113, -43), new Vector2(338, 23));
    }

    private void TodayCount(RectTransform parent, string label, int number, float y, Color color)
    {
        Box(parent, "Count node", new Vector2(-62, y), new Vector2(4, 4), color);
        Place(Label(parent, label, 17, Paper, TextAnchor.MiddleLeft, false).rectTransform,
            new Vector2(21, y), new Vector2(142, 25));
        Trace(parent, Dim, 0.8f, new Vector2(5, y - 9), new Vector2(188, y - 9),
            new Vector2(196, y - 2), new Vector2(208, y - 2));
        Place(Label(parent, number.ToString(), 19, color, TextAnchor.MiddleRight, false).rectTransform,
            new Vector2(244, y), new Vector2(65, 26));
    }

    internal void LibraryEntry(string title, string due, Action open)
    {
        Image image = Fill((RectTransform)body.transform, "Library entry", Color.clear, true);
        RectTransform row = image.rectTransform;
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 31;
        var mark = CommandMark(row, Dim);
        SetButton(image, mark, open);
        RectTransform titleBacking = Fill(row, "Title backing", Field, false).rectTransform;
        RectTransform dueBacking = Fill(row, "Schedule backing", Field, false).rectTransform;
        Trace(row, Dim, 1f, new Vector2(-323, -20), new Vector2(-323, 20));
        Trace(row, Dim, 0.8f, new Vector2(-322, 0), new Vector2(-312, -12),
            new Vector2(146, -12), new Vector2(157, 0), new Vector2(168, 0));
        Box(row, "Pearl index", new Vector2(-323, 0), new Vector2(4, 4), Accent);
        Text titleLabel = Label(row, title, 16, Paper, TextAnchor.MiddleLeft, false);
        float titleWidth = Mathf.Min(titleLabel.preferredWidth + 16f, 480f);
        Place(titleBacking, new Vector2(-310 + titleWidth / 2, 0), new Vector2(titleWidth, 24));
        Place(titleLabel.rectTransform, titleBacking.anchoredPosition, new Vector2(titleWidth - 16f, 25));
        Text dueLabel = Label(row, due, 14, Muted, TextAnchor.MiddleRight, false);
        float dueWidth = Mathf.Min(dueLabel.preferredWidth + 16f, 145f);
        Place(dueBacking, new Vector2(325 - dueWidth / 2, 0), new Vector2(dueWidth, 24));
        Place(dueLabel.rectTransform, dueBacking.anchoredPosition, new Vector2(dueWidth - 16f, 25));
    }

    private static StudyCommandMark CommandMark(RectTransform control, Color color)
    {
        RectTransform mark = Rect(control, "Command brackets");
        mark.StretchToParent();
        var graphic = mark.gameObject.AddComponent<StudyCommandMark>();
        graphic.color = color;
        graphic.raycastTarget = false;
        return graphic;
    }

    private static void DrawArc(RectTransform parent, Vector2 center, float startRadius, float begin,
        float end, int segments, float thickness, Color color)
    {
        Vector2 previous = Polar(center, startRadius, begin);
        for (int i = 1; i <= segments; i++)
        {
            Vector2 next = Polar(center, startRadius, Mathf.Lerp(begin, end, i / (float)segments));
            SetLine(Fill(parent, "Ring segment", color, false), previous, next, thickness);
            previous = next;
        }
    }

    private static Vector2 Polar(Vector2 center, float radius, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * radius;
    }

    private static void Trace(RectTransform parent, Color color, float thickness, params Vector2[] points)
    {
        for (int i = 1; i < points.Length; i++)
            SetLine(Fill(parent, "Trace", color, false), points[i - 1], points[i], thickness);
    }

    private static void SetLine(Image image, Vector2 start, Vector2 end, float thickness)
    {
        Vector2 delta = end - start;
        Place(image.rectTransform, (start + end) * 0.5f, new Vector2(delta.magnitude, thickness));
        image.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
    }
}

// A single graphic lets Unity tint all six strokes when the control receives focus.
internal sealed class StudyCommandMark : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        const float stroke = 1.35f;
        const float hook = 8f;
        rect.xMin += 1;
        rect.xMax -= 1;
        rect.yMin += 2;
        rect.yMax -= 2;
        if (rect.width < hook * 2 || rect.height < stroke * 2)
            return;
        Stroke(rect.xMin, rect.yMin, stroke, rect.height);
        Stroke(rect.xMin, rect.yMin, hook, stroke);
        Stroke(rect.xMin, rect.yMax - stroke, hook, stroke);
        Stroke(rect.xMax - stroke, rect.yMin, stroke, rect.height);
        Stroke(rect.xMax - hook, rect.yMin, hook, stroke);
        Stroke(rect.xMax - hook, rect.yMax - stroke, hook, stroke);

        void Stroke(float x, float y, float width, float height)
        {
            int index = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), color, Vector2.zero);
            mesh.AddVert(new Vector3(x, y + height), color, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y + height), color, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y), color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index + 2, index + 3, index);
        }
    }
}
