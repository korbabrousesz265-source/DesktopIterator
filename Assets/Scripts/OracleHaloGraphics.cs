using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

// Reconstructs the conscious Five Pebbles halo from OracleGraphics.Halo.
[DefaultExecutionOrder(39)]
public sealed class OracleHaloGraphics : MonoBehaviour
{
    private const float SimulationStep = 1f / 40f;
    private const int ConnectionCount = 20;
    private const int ConnectionSegments = 20;
    private static readonly int[] RingCounts = { 10, 30, 60 };
    private static readonly int CoverageTarget = Shader.PropertyToID("_DesktopHaloCoverage");
    private static readonly int CoverageWorldToClip = Shader.PropertyToID("_CoverageWorldToClip");
    private static readonly int WallLight = Shader.PropertyToID("_WallLight");
    private static readonly int WallShade = Shader.PropertyToID("_WallShade");
    private const CameraEvent ProjectionEvent = CameraEvent.BeforeForwardOpaque;

    [Header("Rain World scale")]
    [Min(1f)] public float pixelsPerUnit = 100f;
    [Min(0.1f)] public float detailScale = 1f;
    internal bool ShowHalo { get; set; } = true;
    internal bool ShowPulses { get; set; } = true;
    internal bool MediaSuppressesPulses { get; set; }

    private readonly List<Vector3> vertices = new List<Vector3>(6000);
    private readonly List<Color> colors = new List<Color>(6000);
    private readonly List<int> triangles = new List<int>(12000);
    // Rain World reserves ten rotation channels even though the three memory-bit
    // rings render only channels 0..2.
    private readonly float[,] rotations = new float[10, 5];
    private readonly float[] fill = new float[100];
    private readonly float[] previousFill = new float[100];
    private readonly float[] targetFill = new float[100];
    private readonly float[] fillSpeed = new float[100];
    private readonly int[] blinkCounter = new int[100];
    private readonly Vector2[] connectionPoints = new Vector2[ConnectionCount];
    private readonly Vector2[] connectionHandles = new Vector2[ConnectionCount];
    private readonly float[] connectionLight = new float[ConnectionCount];
    private readonly float[] previousConnectionLight = new float[ConnectionCount];

    private PuppetAnimator pose;
    private Camera mainCamera;
    private Mesh haloMesh;
    private Material haloMaterial;
    private CommandBuffer projectionCommands;
    private GraphicsFormat coverageFormat;
    private System.Random random;
    private Vector2 currentCenter;
    private float accumulator;
    private float expand = 1f;
    private float previousExpand = 1f;
    private float targetExpand = 1f;
    private float push;
    private float previousPush;
    private float targetPush;
    private float white;
    private float previousWhite;
    private float targetWhite;
    private float connectionFireChance;

    private float Pixel(float value) => value * detailScale / Mathf.Max(1f, pixelsPerUnit);

    internal Vector2 OrbitCenter
    {
        get
        {
            GetHaloCenter(out Vector2 center);
            return center;
        }
    }

    private void Awake()
    {
        pose = GetComponentInParent<PuppetAnimator>();
        PuppetHeadGraphics headGraphics = GetComponentInParent<PuppetHeadGraphics>();
        if (headGraphics != null)
        {
            pixelsPerUnit = headGraphics.pixelsPerUnit;
            detailScale = headGraphics.detailScale;
        }
        mainCamera = Camera.main;
        random = PreviewCapture.ArmSeed is int seed ? new System.Random(seed ^ 0x5A17) : new System.Random();

        haloMesh = new Mesh { name = "Five Pebbles halo projection" };
        haloMesh.MarkDynamic();
        Shader shader = Resources.Load<Shader>("HaloProjection");
        if (shader != null && shader.isSupported && mainCamera != null)
        {
            haloMaterial = new Material(shader);
            if (headGraphics != null)
            {
                // The receiver pass takes display-space palette values.
                haloMaterial.SetVector(WallLight, headGraphics.haloWallLight);
                haloMaterial.SetVector(WallShade, headGraphics.haloWallShade);
            }
            projectionCommands = new CommandBuffer { name = "Halo background projection" };
            coverageFormat = SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Blend)
                ? GraphicsFormat.R8_UNorm
                : GraphicsFormat.R8G8B8A8_UNorm;
        }
        else
        {
            Debug.LogWarning("Halo projection requires its shader and a main camera.", this);
        }

        InitializeProjection();
    }

    private void OnEnable()
    {
        if (projectionCommands != null && mainCamera != null)
            mainCamera.AddCommandBuffer(ProjectionEvent, projectionCommands);
    }

    private void OnDisable()
    {
        if (projectionCommands != null && mainCamera != null)
            mainCamera.RemoveCommandBuffer(ProjectionEvent, projectionCommands);
    }

    private void InitializeProjection()
    {
        for (int ring = 0; ring < RingCounts.Length; ring++)
        for (int i = 0; i < RingCounts[ring]; i++)
        {
            int bit = BitIndex(ring, i);
            fill[bit] = previousFill[bit] = targetFill[bit] = (float)random.NextDouble();
        }

        Vector2 roomCenter = mainCamera != null
            ? (Vector2)mainCamera.transform.position
            : (Vector2)transform.position;
        float maxX = 6f;
        float maxY = 3.7f;
        if (mainCamera != null && mainCamera.orthographic)
        {
            maxY = mainCamera.orthographicSize - 0.1f;
            maxX = maxY * mainCamera.aspect - 0.1f;
        }

        for (int i = 0; i < ConnectionCount; i++)
        {
            Vector2 direction = RandomDirection();
            float radius = Mathf.Lerp(3f, 5f, NextFloat());
            Vector2 point = roomCenter + direction * radius;
            connectionPoints[i] = new Vector2(
                Mathf.Clamp(point.x, roomCenter.x - maxX, roomCenter.x + maxX),
                Mathf.Clamp(point.y, roomCenter.y - maxY, roomCenter.y + maxY));
            connectionHandles[i] = point + RandomDirection() * Mathf.Lerp(4f, 7f, NextFloat());
        }

        connectionFireChance = Mathf.Pow(NextFloat(), 3f);
        GetHaloCenter(out currentCenter);
        DrawProjection(0f);
    }

    private void Update()
    {
        if (pose == null || pose.head == null || pose.body == null)
            return;

        float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        accumulator += deltaTime;
        while (accumulator >= SimulationStep)
        {
            accumulator -= SimulationStep;
            SimulateStep();
        }
    }

    private void LateUpdate()
    {
        if (pose == null || pose.head == null || haloMesh == null)
            return;

        GetHaloCenter(out currentCenter);
        if (ShowHalo)
            DrawProjection(accumulator / SimulationStep);
        RecordProjection();
    }

    private void RecordProjection()
    {
        if (projectionCommands == null || mainCamera == null)
            return;

        projectionCommands.Clear();
        if (!ShowHalo || mainCamera.pixelWidth <= 0 || mainCamera.pixelHeight <= 0)
            return;

        // Resolve subpixel coverage before shading so a narrow fading curve
        // remains legible without increasing its peak brightness.
        var mask = new RenderTextureDescriptor(mainCamera.pixelWidth, mainCamera.pixelHeight, coverageFormat, 0)
        {
            msaaSamples = 4
        };
        mask.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(mask));
        haloMaterial.SetMatrix(CoverageWorldToClip,
            GL.GetGPUProjectionMatrix(mainCamera.projectionMatrix, true) * mainCamera.worldToCameraMatrix);

        projectionCommands.GetTemporaryRT(CoverageTarget, mask, FilterMode.Point);
        projectionCommands.SetRenderTarget(CoverageTarget);
        projectionCommands.ClearRenderTarget(false, true, Color.clear);
        projectionCommands.DrawMesh(haloMesh, Matrix4x4.identity, haloMaterial, 0, 0);
        // Composite at the start of the camera's color passes so the puppet,
        // arm, cables and pearls naturally cover their projection.
        projectionCommands.Blit(CoverageTarget, BuiltinRenderTextureType.CameraTarget, haloMaterial, 1);
        projectionCommands.ReleaseTemporaryRT(CoverageTarget);
    }

    private void SimulateStep()
    {
        previousExpand = expand;
        previousPush = push;
        previousWhite = white;

        for (int i = 0; i < ConnectionCount; i++)
        {
            previousConnectionLight[i] = connectionLight[i];
            connectionLight[i] *= 0.9f;
            if (NextFloat() < connectionFireChance / 40f && !MediaSuppressesPulses)
                connectionLight[i] = 1f;
        }
        if (NextFloat() < 1f / 60f)
            connectionFireChance = Mathf.Pow(NextFloat(), 3f);

        for (int ring = 0; ring < rotations.GetLength(0); ring++)
        {
            rotations[ring, 1] = rotations[ring, 0];
            if (!Mathf.Approximately(rotations[ring, 0], rotations[ring, 3]))
            {
                rotations[ring, 4] += 1f / Mathf.Lerp(20f,
                    Mathf.Abs(rotations[ring, 2] - rotations[ring, 3]), 0.5f);
                rotations[ring, 0] = Mathf.Lerp(rotations[ring, 2], rotations[ring, 3],
                    SmoothCurve(rotations[ring, 4]));
                if (rotations[ring, 4] > 1f)
                {
                    rotations[ring, 4] = 0f;
                    rotations[ring, 2] = rotations[ring, 3];
                    rotations[ring, 0] = rotations[ring, 3];
                }
            }
            else if (NextFloat() < 1f / 30f)
            {
                float sign = NextFloat() < 0.5f ? -1f : 1f;
                rotations[ring, 3] = rotations[ring, 0] + sign * Mathf.Lerp(15f, 150f, NextFloat());
            }
        }

        for (int bit = 0; bit < fill.Length; bit++)
        {
            previousFill[bit] = fill[bit];
            if (!Mathf.Approximately(fill[bit], targetFill[bit]))
            {
                float eased = Mathf.Lerp(fill[bit], targetFill[bit], 0.03f);
                fill[bit] = Mathf.MoveTowards(eased, targetFill[bit], fillSpeed[bit]);
            }
            else if (blinkCounter[bit] > 0)
            {
                blinkCounter[bit]--;
            }
            else if (NextFloat() < 1f / 60f)
            {
                targetFill[bit] = NextFloat();
                fillSpeed[bit] = 1f / Mathf.Lerp(2f, 80f, NextFloat());
            }
        }

        if (NextFloat() < 1f / 60f)
        {
            int selectedRing = random.Next(RingCounts.Length);
            int first = BitIndex(selectedRing, 0);
            for (int i = 0; i < RingCounts[selectedRing]; i++)
            {
                targetFill[first + i] = 1f;
                fillSpeed[first + i] = Mathf.Lerp(fillSpeed[first + i], 0.25f, 0.25f);
                blinkCounter[first + i] = 20;
            }
        }

        expand = Mathf.Lerp(expand, targetExpand, 0.05f);
        expand = Mathf.MoveTowards(expand, targetExpand, 0.0125f);
        push = Mathf.Lerp(push, targetPush, 0.02f);
        push = Mathf.MoveTowards(push, targetPush, 0.025f);
        white = Mathf.Lerp(white, targetWhite, 0.07f);
        white = Mathf.MoveTowards(white, targetWhite, 1f / 44f);

        bool brightFlash = false;
        if (NextFloat() < 1f / 160f)
        {
            if (NextFloat() < 0.125f)
            {
                brightFlash = targetWhite < 1f;
                targetWhite = 1f;
            }
            else
            {
                targetWhite = 0f;
            }
        }

        if (NextFloat() < 1f / 160f || brightFlash)
            targetExpand = NextFloat() < 0.5f && !brightFlash
                ? 1f
                : Mathf.Lerp(0.8f, 2f, Mathf.Pow(NextFloat(), 1.5f));

        if (NextFloat() < 1f / 160f || brightFlash)
        {
            int upper = random.Next(1, 6);
            targetPush = NextFloat() < 0.5f && !brightFlash
                ? 0f
                : -1 + random.Next(0, upper);
        }
    }

    private void DrawProjection(float interpolation)
    {
        vertices.Clear();
        colors.Clear();
        triangles.Clear();

        Vector2 center = currentCenter;
        float expanded = Mathf.Lerp(previousExpand, expand, interpolation);
        float offset = Mathf.Lerp(previousPush, push, interpolation);
        float bright = Mathf.Lerp(previousWhite, white, interpolation);
        float innerRadius = HaloRadius(0f, expanded, offset);
        float outerRadius = HaloRadius(1f, expanded, offset);

        DrawRing(center, innerRadius, Pixel(0.9f), 0.7f + 0.3f * bright);
        DrawRing(center, outerRadius, Pixel(0.75f), 0.65f + 0.35f * bright);

        for (int ring = 0; ring < RingCounts.Length; ring++)
        {
            float rotation = Mathf.Lerp(rotations[ring, 1], rotations[ring, 0], interpolation);
            float radius = HaloRadius(ring + 0.5f, expanded, offset);
            for (int i = 0; i < RingCounts[ring]; i++)
            {
                int bit = BitIndex(ring, i);
                float amount = Mathf.Lerp(previousFill[bit], fill[bit], interpolation);
                if (blinkCounter[bit] % 4 > 1 && fill[bit] == targetFill[bit])
                    amount = 0f;
                float angle = i / (float)RingCounts[ring] * 360f + rotation;
                Vector2 direction = DirectionFromDegrees(angle);
                Vector2 position = center + direction * radius;
                float height = Pixel(8f * amount);
                DrawPixel(position, direction, Pixel(4f), height, 0.95f);
            }
        }

        if (ShowPulses)
            for (int i = 0; i < ConnectionCount; i++)
            {
                float light = Mathf.Lerp(previousConnectionLight[i], connectionLight[i], interpolation);
                if (light > 0.025f)
                    DrawConnection(center, i, light, expanded, offset);
            }

        haloMesh.Clear();
        haloMesh.SetVertices(vertices);
        haloMesh.SetColors(colors);
        haloMesh.SetTriangles(triangles, 0, true);
        haloMesh.RecalculateBounds();
    }

    private void DrawRing(Vector2 center, float radius, float width, float alpha)
    {
        const int segments = 128;
        Vector2 previous = center + Vector2.right * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector2 current = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            DrawBeam(previous, current, width, alpha);
            previous = current;
        }
    }

    private void DrawConnection(Vector2 center, int index, float light, float expanded, float offset)
    {
        Vector2 stuck = connectionPoints[index];
        Vector2 direction = (stuck - center).normalized;
        float radius = HaloRadius(2f, expanded, offset);
        Vector2 start = center + direction * radius;
        Vector2 end = ExtendToViewportEdge(center, direction);
        Vector2 bend = Vector2.ClampMagnitude(connectionHandles[index] - stuck,
            Vector2.Distance(start, end) * 0.35f);
        Vector2 controlA = Vector2.Lerp(start, end, 0.33f) + bend;
        Vector2 controlB = Vector2.Lerp(start, end, 0.72f) + bend * 0.5f;
        Vector2 previous = start;
        float halfWidth = Pixel(2f * light);
        int previousRow = -1;
        for (int i = 0; i < ConnectionSegments; i++)
        {
            float t = i / (float)(ConnectionSegments - 1);
            Vector2 point = Bezier(start, controlA, controlB, end, t);
            Vector2 delta = point - previous;
            Vector2 tangent = delta.sqrMagnitude > 1e-10f ? delta.normalized : direction;
            Vector2 side = new Vector2(-tangent.y, tangent.x) * halfWidth;
            Vector2 back = tangent * (delta.magnitude * 0.3f);
            int row = vertices.Count;
            Color coverage = new Color(0f, 0f, 0f, 0.8f * light);
            vertices.Add(point - back - side);
            vertices.Add(point - back + side);
            vertices.Add(point - side);
            vertices.Add(point + side);
            colors.Add(coverage); colors.Add(coverage); colors.Add(coverage); colors.Add(coverage);

            // Rain World's MakeLongMesh is a continuous strip: each sample has
            // a 30%-span join quad, and adjacent rows stitch the remaining span.
            AddRowQuad(row);
            if (previousRow >= 0)
                StitchRows(previousRow, row);
            previousRow = row;
            previous = point;
        }
    }

    private Vector2 ExtendToViewportEdge(Vector2 origin, Vector2 direction)
    {
        if (mainCamera == null || !mainCamera.orthographic)
            return origin + direction * 100f;

        Transform cameraTransform = mainCamera.transform;
        Vector3 localOrigin = cameraTransform.InverseTransformPoint(origin);
        Vector3 localDirection = cameraTransform.InverseTransformDirection(direction);
        float halfHeight = mainCamera.orthographicSize;
        float halfWidth = halfHeight * mainCamera.aspect;
        float distanceX = localDirection.x > 0f
            ? (halfWidth - localOrigin.x) / localDirection.x
            : localDirection.x < 0f ? (-halfWidth - localOrigin.x) / localDirection.x : float.PositiveInfinity;
        float distanceY = localDirection.y > 0f
            ? (halfHeight - localOrigin.y) / localDirection.y
            : localDirection.y < 0f ? (-halfHeight - localOrigin.y) / localDirection.y : float.PositiveInfinity;
        float edgeDistance = Mathf.Max(0f, Mathf.Min(distanceX, distanceY));
        float margin = Mathf.Max(halfWidth, halfHeight) * 0.12f;
        return origin + direction * (edgeDistance + margin);
    }

    private void AddRowQuad(int row)
    {
        triangles.Add(row); triangles.Add(row + 1); triangles.Add(row + 2);
        triangles.Add(row + 2); triangles.Add(row + 1); triangles.Add(row + 3);
    }

    private void StitchRows(int previousRow, int row)
    {
        triangles.Add(previousRow + 2); triangles.Add(previousRow + 3); triangles.Add(row);
        triangles.Add(row); triangles.Add(previousRow + 3); triangles.Add(row + 1);
    }

    private void DrawPixel(Vector2 center, Vector2 radial, float width, float height, float alpha)
    {
        if (height <= 0.00001f)
            return;
        Vector2 across = new Vector2(-radial.y, radial.x);
        Vector2 along = radial;
        Vector2 halfWidth = across * (width * 0.5f);
        Vector2 halfHeight = along * (height * 0.5f);
        Vector2 a = center - halfHeight - halfWidth;
        Vector2 b = center - halfHeight + halfWidth;
        Vector2 c = center + halfHeight - halfWidth;
        Vector2 d = center + halfHeight + halfWidth;
        AppendQuad(a, b, c, d, alpha);
    }

    private void DrawBeam(Vector2 start, Vector2 end, float width, float alpha)
    {
        Vector2 delta = end - start;
        if (delta.sqrMagnitude < 1e-10f || width <= 0.00001f)
            return;
        Vector2 side = new Vector2(-delta.y, delta.x).normalized * (width * 0.5f);
        AppendQuad(start - side, start + side, end - side, end + side, alpha);
    }

    private void AppendQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float alpha)
    {
        int first = vertices.Count;
        Color coverage = new Color(0f, 0f, 0f, alpha);
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        colors.Add(coverage); colors.Add(coverage); colors.Add(coverage); colors.Add(coverage);
        triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        triangles.Add(first + 2); triangles.Add(first + 1); triangles.Add(first + 3);
    }

    private float HaloRadius(float ring, float expanded, float offset)
    {
        // averageVoice comes from Rain World's voice samples. AttentionWeight is
        // a different signal, so the source voice term stays neutral in this pass.
        return Pixel((3f + ring + offset) * expanded * 10f);
    }

    private void GetHaloCenter(out Vector2 center)
    {
        // The desktop composition centers the ring on the visible head. Rain
        // World's Halo.Center offsets 20 game pixels along the body-to-head axis.
        center = pose != null && pose.head != null ? pose.head.position : transform.position;
    }

    private float NextFloat() => (float)random.NextDouble();

    private Vector2 RandomDirection()
    {
        float angle = NextFloat() * Mathf.PI * 2f;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private static int BitIndex(int ring, int bit)
    {
        int index = bit;
        for (int i = 0; i < ring; i++)
            index += RingCounts[i];
        return index;
    }

    private static Vector2 DirectionFromDegrees(float degrees)
    {
        float angle = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    private static float SmoothCurve(float value)
    {
        float t = Mathf.Clamp01(value);
        return t * t * (3f - 2f * t);
    }

    // Rain World's Custom.Bezier receives (start, controlA, controlB, end).
    private static Vector2 Bezier(Vector2 start, Vector2 controlA, Vector2 controlB, Vector2 end, float t)
    {
        Vector2 ab = Vector2.Lerp(start, controlA, t);
        Vector2 bc = Vector2.Lerp(controlA, controlB, t);
        Vector2 cd = Vector2.Lerp(controlB, end, t);
        return Vector2.Lerp(Vector2.Lerp(ab, bc, t), Vector2.Lerp(bc, cd, t), t);
    }

    private void OnDestroy()
    {
        projectionCommands?.Release();
        if (haloMesh != null)
            Destroy(haloMesh);
        if (haloMaterial != null)
            Destroy(haloMaterial);
    }
}
