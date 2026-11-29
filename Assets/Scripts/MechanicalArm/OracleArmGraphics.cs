using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The long spans are the only part of the arm the game draws as a mesh. This is a
// direct port of OracleGraphics.ArmJointGraphics.DrawSprites:
//
//   * each joint owns two cubic halves, joint -> elbow and elbow -> next, both
//     sharing the mid direction at the elbow;
//   * each half is sampled meshSegs = totalLength / 10 times (30 / 15 / 9 / 3 for
//     the four SS spans) and every row writes four vertices: a "join" pair at the
//     midpoint to the previous row and a "ring" pair on the row itself;
//   * width = num3 * num5(t) with num3 = 7 / 5 / 4 / 3 by joint index and
//     num5(t) = 0.6 + 0.5 (1 - sin(pi t)) + 0.3 max(sin(lerp(0,0.3,t) pi),
//     sin(lerp(0.7,1,t) pi)), forced to 0.5 at t == 1;
//   * on the affected rows (first half t > 0.75, second half t < 0.25) num5 halves
//     and the row shifts sideways by num6 = num5 * num3 * (index even ? 1 : -1),
//     which is one local half width - the hook shoulder;
//   * the highlight is a second, concentric mesh at half width.
//
// Our spans are the same nominal lengths (300 / 150 / 90 / 30 game pixels), so the
// row counts match. The only desktop factor is gamePixelScale: the pet renders the
// game's pixels at 1.35x so the arm, the head and the cord share one pixel scale.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class OracleArmGraphics : MonoBehaviour
{
    public OracleArm oracleArm;
    public Color shadowColor = new Color(0.105f, 0.104f, 0.106f);
    public Color baseMetalColor = new Color(0.32f, 0.31f, 0.29f);
    public Color highlightColor = new Color(0.40f, 0.39f, 0.37f);
    public Color pinColor = new Color(0.18f, 0.18f, 0.19f);

    [Header("Pixel scale")]
    [Min(1f)] public float pixelsPerUnit = 100f;
    [Tooltip("Game pixels -> world scale. 1.35 matches the puppet head and the cord bands.")]
    [Min(0.1f)] public float gamePixelScale = 1.35f;

    [Header("Sorting")]
    [Tooltip("Overall arm layer. Individual parts follow the game's 15 sprite slots per joint.")]
    public int shellOrder = -10;
    public const int SpritesPerJoint = 15;

    // num3 per joint index: shell half width at t = 0 in game pixels.
    private static readonly float[] JointHalfWidth = { 7f, 5f, 4f, 3f };

    private Mesh[] shellMeshes;
    private Mesh[] highlightMeshes;
    private Material metalMaterial;
    private OracleArmSprites armSprites;
    private readonly List<GameObject> shellLayers = new List<GameObject>();

    private readonly List<Vector3> shellVertices = new List<Vector3>(4096);
    private readonly List<Vector3> highlightVertices = new List<Vector3>(4096);
    private readonly List<int> shellTriangles = new List<int>(8192);
    private readonly List<int> highlightTriangles = new List<int>(8192);

    private void Awake()
    {
        // The joints and the carriage are sprite layers in the original game.
        armSprites = GetComponent<OracleArmSprites>();
        if (armSprites == null)
            armSprites = gameObject.AddComponent<OracleArmSprites>();
        if (armSprites.oracleArm == null)
            armSprites.oracleArm = oracleArm;
    }

    private void Start()
    {
        metalMaterial = new Material(Shader.Find("Sprites/Default"));
        SortingGroup group = GetComponent<SortingGroup>();
        if (group == null)
            group = gameObject.AddComponent<SortingGroup>();
        group.sortingOrder = shellOrder;
    }

    private void CreateShellLayers(int spanCount)
    {
        foreach (GameObject layer in shellLayers)
            Destroy(layer);
        shellLayers.Clear();

        if (shellMeshes != null)
        {
            foreach (Mesh mesh in shellMeshes)
                Destroy(mesh);
            foreach (Mesh mesh in highlightMeshes)
                Destroy(mesh);
        }

        shellMeshes = new Mesh[spanCount * 2];
        highlightMeshes = new Mesh[spanCount * 2];
        for (int span = 0; span < spanCount; span++)
        {
            for (int half = 0; half < 2; half++)
            {
                int layerIndex = span * 2 + half;
                int slot = span * SpritesPerJoint + 9 + half * 2;
                shellMeshes[layerIndex] = CreateShellLayer(span, half, false, slot,
                    layerIndex == 0);
                highlightMeshes[layerIndex] = CreateShellLayer(span, half, true, slot + 1,
                    false);
            }
        }
    }

    private Mesh CreateShellLayer(int span, int half, bool highlight, int slot, bool useRoot)
    {
        GameObject layer = gameObject;
        if (!useRoot)
        {
            layer = new GameObject($"Arm shell {span}-{half}" + (highlight ? " highlight" : ""));
            layer.transform.SetParent(transform, false);
            shellLayers.Add(layer);
            layer.AddComponent<MeshFilter>();
            layer.AddComponent<MeshRenderer>();
        }

        Mesh mesh = new Mesh { name = layer.name + " mesh" };
        mesh.MarkDynamic();
        layer.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = layer.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = metalMaterial;
        renderer.sortingOrder = slot;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return mesh;
    }

    private void LateUpdate()
    {
        if (oracleArm == null || oracleArm.joints == null || oracleArm.joints.Length < 2 ||
            oracleArm.Elbows == null || oracleArm.Elbows.Length + 1 != oracleArm.joints.Length)
            return;

        Vector3[] joints = oracleArm.joints;
        Vector2[] elbows = oracleArm.Elbows;
        int spans = joints.Length - 1;
        if (shellMeshes == null || shellMeshes.Length != spans * 2)
            CreateShellLayers(spans);
        for (int i = 0; i < spans; i++)
        {
            float halfWidth = JointHalfWidth[Mathf.Min(i, JointHalfWidth.Length - 1)];
            float nominalPixels = SpanNominalPixels(i);
            int rows = Mathf.Max(2, Mathf.RoundToInt(nominalPixels / 10f));
            DrawSpan(i, joints[i], elbows[i], joints[i + 1], halfWidth, nominalPixels, rows);
        }

    }

    private float SpanNominalPixels(int index)
    {
        if (oracleArm.segmentLengths != null && index < oracleArm.segmentLengths.Length)
            return Mathf.Max(10f, oracleArm.segmentLengths[index] * pixelsPerUnit);
        return 300f;
    }

    private void DrawSpan(int index, Vector2 joint, Vector2 elbow, Vector2 next,
        float num3, float nominalPixels, int rows)
    {
        Vector2 d1 = Direction(joint, elbow);
        Vector2 d2 = Direction(elbow, next);
        Vector2 mid = Vector3.Slerp(d1, d2, 0.5f);
        if (mid.sqrMagnitude < 1e-8f)
            mid = new Vector2(-d1.y, d1.x);

        // Each shell ends inside the hinge hardware, leaving the pin exposed.
        Vector2 start = joint + d1 * Pixel(Mathf.Lerp(nominalPixels * 0.05f, 4f, 0.5f));
        Vector2 end = next - d2 * Pixel(Mathf.Lerp(nominalPixels * 0.025f, 4f, 0.5f));
        float firstLength = Vector2.Distance(start, elbow);
        float secondLength = Vector2.Distance(elbow, end);

        Vector2 cA = start + d1 * (firstLength * 0.2f);
        Vector2 cB = elbow - mid * (firstLength * 0.2f);
        Vector2 cA2 = elbow + mid * (secondLength * 0.2f);
        Vector2 cB2 = end - d2 * (secondLength * 0.2f);

        DrawShellHalf(index * 2, index, start, cA, elbow, cB, d1, mid, num3, rows, true);
        DrawShellHalf(index * 2 + 1, index, elbow, cA2, end, cB2, mid, d2, num3, rows, false);
    }

    private void DrawShellHalf(int layerIndex, int span, Vector2 a, Vector2 b, Vector2 c,
        Vector2 d, Vector2 startDirection, Vector2 endDirection, float width, int rows,
        bool firstHalf)
    {
        shellVertices.Clear();
        highlightVertices.Clear();
        shellTriangles.Clear();
        highlightTriangles.Clear();
        DrawHalf(span, a, b, c, d, startDirection, endDirection, width, rows, firstHalf);
        ApplyMesh(shellMeshes[layerIndex], shellVertices, shellTriangles, baseMetalColor);
        ApplyMesh(highlightMeshes[layerIndex], highlightVertices, highlightTriangles, highlightColor);
    }

    private void DrawHalf(int index, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Vector2 startDirection, Vector2 endDirection, float num3, int rows, bool firstHalf)
    {
        Vector2 previous = a;
        Vector2 previousDirection = startDirection;
        float previousWidth = 0.5f;

        int previousShellRow = -1;
        int previousHighlightRow = -1;

        for (int row = 1; row <= rows; row++)
        {
            float t = row / (float)(rows - 1);
            float num5 = Profile(t);
            if (t == 1f)
                num5 = 0.5f;

            float offset = 0f;
            if ((firstHalf && t > 0.75f) || (!firstHalf && t < 0.25f))
            {
                num5 *= 0.5f;
                offset = num5 * num3 * ((index % 2 == 0) ? 1f : -1f);
            }

            Vector2 point = Bezier(a, b, c, d, t);
            Vector2 direction = t < 1f
                ? (Bezier(a, b, c, d, (row + 1f) / (rows - 1)) - point).normalized
                : endDirection;
            if (direction.sqrMagnitude < 1e-10f)
                direction = previousDirection;

            float joinWidth = num3 * (num5 + previousWidth) * 0.5f;
            Vector2 middle = (previous + point) * 0.5f;
            Vector2 previousPerp = new Vector2(-previousDirection.y, previousDirection.x);
            Vector2 perp = new Vector2(-direction.y, direction.x);

            Vector2 j0 = middle + previousPerp * Pixel(offset + joinWidth);
            Vector2 j1 = middle + previousPerp * Pixel(offset - joinWidth);
            Vector2 r0 = point + perp * Pixel(offset + num3 * num5);
            Vector2 r1 = point + perp * Pixel(offset - num3 * num5);

            int shellRow = AppendRow(shellVertices, j0, j1, r0, r1);
            int highlightRow = AppendRow(highlightVertices,
                middle + previousPerp * Pixel(offset + joinWidth * 0.5f),
                middle + previousPerp * Pixel(offset - joinWidth * 0.5f),
                point + perp * Pixel(offset + num3 * num5 * 0.5f),
                point + perp * Pixel(offset - num3 * num5 * 0.5f));

            if (previousShellRow >= 0)
            {
                Stitch(shellTriangles, previousShellRow, shellRow);
                Stitch(highlightTriangles, previousHighlightRow, highlightRow);
            }
            RowQuad(shellTriangles, shellRow);
            RowQuad(highlightTriangles, highlightRow);

            previousShellRow = shellRow;
            previousHighlightRow = highlightRow;
            previous = point;
            previousDirection = direction;
            previousWidth = num5;
        }
    }

    private int AppendRow(List<Vector3> vertices, Vector2 joinLeft, Vector2 joinRight,
        Vector2 ringLeft, Vector2 ringRight)
    {
        int first = vertices.Count;
        vertices.Add(transform.InverseTransformPoint(joinLeft));
        vertices.Add(transform.InverseTransformPoint(joinRight));
        vertices.Add(transform.InverseTransformPoint(ringLeft));
        vertices.Add(transform.InverseTransformPoint(ringRight));
        return first;
    }

    private static void Stitch(List<int> triangles, int previousRow, int row)
    {
        // Connect the previous row's ring pair to this row's join pair.
        triangles.Add(previousRow + 2);
        triangles.Add(previousRow + 3);
        triangles.Add(row + 0);
        triangles.Add(row + 0);
        triangles.Add(previousRow + 3);
        triangles.Add(row + 1);
    }

    private static void RowQuad(List<int> triangles, int row)
    {
        // Row layout: [join left, join right, ring left, ring right].
        triangles.Add(row + 0);
        triangles.Add(row + 1);
        triangles.Add(row + 2);
        triangles.Add(row + 2);
        triangles.Add(row + 1);
        triangles.Add(row + 3);
    }

    private void ApplyMesh(Mesh mesh, List<Vector3> vertices, List<int> triangles, Color color)
    {
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        int count = vertices.Count;
        Color[] colors = new Color[count];
        for (int i = 0; i < count; i++)
            colors[i] = color;
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
    }

    // num5(t) from ArmJointGraphics.DrawSprites.
    private static float Profile(float t)
    {
        float sine = Mathf.Sin(t * Mathf.PI);
        float startBump = Mathf.Sin(Mathf.InverseLerp(0f, 0.3f, t) * Mathf.PI);
        float endBump = Mathf.Sin(Mathf.InverseLerp(0.7f, 1f, t) * Mathf.PI);
        return 0.6f + 0.5f * (1f - sine) + 0.3f * Mathf.Max(startBump, endBump);
    }

    private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
    {
        Vector2 ab = Vector2.Lerp(a, b, t);
        Vector2 bd = Vector2.Lerp(b, d, t);
        Vector2 dc = Vector2.Lerp(d, c, t);
        return Vector2.Lerp(Vector2.Lerp(ab, bd, t), Vector2.Lerp(bd, dc, t), t);
    }

    private static Vector2 Direction(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        if (delta.sqrMagnitude < 1e-10f)
            return Vector2.down;
        return delta.normalized;
    }

    private float Pixel(float gamePixels)
    {
        return gamePixels * gamePixelScale / Mathf.Max(1f, pixelsPerUnit);
    }

    private void OnDestroy()
    {
        if (shellMeshes != null)
        {
            foreach (Mesh mesh in shellMeshes)
                Destroy(mesh);
            foreach (Mesh mesh in highlightMeshes)
                Destroy(mesh);
        }
        if (metalMaterial != null)
            Destroy(metalMaterial);
    }
}
