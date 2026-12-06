using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class ProjectedMenuRaycaster : GraphicRaycaster
{
    private ShowMediaProjection projection;
    private RectTransform surface;
    private Rect imageBounds;
    private int sampledFrame = -1;
    private Vector2 sampledPoint;
    private Vector2 mappedPoint;
    private bool visible;

    internal void Configure(ShowMediaProjection projection, RectTransform surface, Vector2 imageSize)
    {
        this.projection = projection;
        this.surface = surface;
        imageBounds = new Rect(-imageSize * 0.5f, imageSize);
    }

    internal bool ContainsPointer(Vector2 position) => Map(position);

    public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
    {
        Vector2 original = eventData.position;
        if (!Map(original))
            return;

        // The visible fragment samples the displaced texel. UGUI should
        // receive that texel's coordinates when it chooses the control.
        eventData.position = mappedPoint;
        try
        {
            base.Raycast(eventData, results);
        }
        finally
        {
            eventData.position = original;
        }
    }

    private bool Map(Vector2 screenPoint)
    {
        if (sampledFrame == Time.frameCount && sampledPoint == screenPoint)
            return visible;

        sampledFrame = Time.frameCount;
        sampledPoint = screenPoint;
        visible = false;
        Camera camera = eventCamera;
        if (surface == null ||
            !RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, screenPoint, camera, out Vector2 local) ||
            !imageBounds.Contains(local) || !projection.ProjectPointer(screenPoint, out Vector2 offset))
            return false;

        local += offset;
        if (!surface.rect.Contains(local))
            return false;
        mappedPoint = RectTransformUtility.WorldToScreenPoint(camera, surface.TransformPoint(local));
        visible = true;
        return true;
    }
}
