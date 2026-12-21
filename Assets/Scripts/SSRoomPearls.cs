using System.Collections.Generic;
using UnityEngine;

// Oracle.SetUpMarbles and PebblesPearl.Update for the standard SS_AI room.
[DefaultExecutionOrder(-110)]
[RequireComponent(typeof(SSOraclePetBrain))]
public sealed class SSRoomPearls : MonoBehaviour
{
    private const string ResourcePath = "IteratorPearls/";
    private const float Tick = 1f / 40f;
    private const int SourceWidth = 48;
    private const int SourceHeight = 36;

    private sealed class Marble
    {
        public IteratorPearl Pearl;
        public int OrbitParent; // -2: halo, -1: fixed point, otherwise collection index.
        public int Circle;
        public Vector2 RoomPosition;
        public float Radius;
        public float Angle;
        public float Speed;
        public float FlattenAngle;
        public float FlattenFactor;
    }

    private readonly List<Marble> marbles = new List<Marble>(38);
    private readonly List<IteratorPearl> loosePearls = new List<IteratorPearl>();
    private readonly Sprite[] glyphs = new Sprite[14];
    private SSOraclePetBrain brain;
    private OracleHaloGraphics halo;
    private Sprite bodySprite;
    private Sprite starSprite;
    private Sprite glimmerSprite;
    private Sprite swarmerFinSprite;
    private Sprite swarmerCapSprite;
    private string[] solidRows;
    private IteratorPearl heldPearl;
    private bool ownsPress;
    internal StudyPearlLearning Study { get; private set; }
    internal ShowMediaSettings MediaSettings { private get; set; }
    private Vector2 grabOffset;
    private Vector2 grabOrigin;
    private Vector2 pressScreen;
    private bool movedPearl;
    private float accumulator;
    private Vector2 lastOrbitCenter;
    private Vector2 orbitCenter;
    private BoxCollider2D puppetCollider;

    internal bool OwnsPress => ownsPress;
    internal bool HasPearls => marbles.Count > 0;
    internal int Count => marbles.Count;
    internal int HeldPearlNumber => heldPearl != null ? heldPearl.Number : 0;
    internal IteratorPearl RoomPearl(int index) => marbles[index].Pearl;
    internal Sprite BodySprite => bodySprite;
    internal Sprite Highlight => starSprite;
    internal Sprite SwarmerFinSprite => swarmerFinSprite;
    internal Sprite SwarmerCapSprite => swarmerCapSprite;
    internal Sprite LightSpot => glimmerSprite ??= CreateGlimmerSprite();

    internal Vector2 GetMarblePosition(int number) =>
        number > 0 && number <= marbles.Count && marbles[number - 1].Pearl != null
            ? marbles[number - 1].Pearl.Position : Vector2.zero;

    private void Start()
    {
        brain = GetComponent<SSOraclePetBrain>();
        halo = GetComponentInChildren<OracleHaloGraphics>();
        puppetCollider = GetComponent<BoxCollider2D>();
        TextAsset solid = Resources.Load<TextAsset>(ResourcePath + "SS_AI_SolidTiles");
        if (solid != null)
            solidRows = solid.text.Split('\n');

        Texture2D body = Resources.Load<Texture2D>(ResourcePath + "JetFishEyeA");
        Texture2D star = Resources.Load<Texture2D>(ResourcePath + "tinyStar");
        Texture2D strip = Resources.Load<Texture2D>(ResourcePath + "Glyphs");
        Texture2D swarmerFin = Resources.Load<Texture2D>(ResourcePath + "deerEyeA2");
        Texture2D swarmerCap = Resources.Load<Texture2D>(ResourcePath + "JetFishEyeB");
        if (brain.targetCamera == null || body == null || star == null || strip == null ||
            swarmerFin == null || swarmerCap == null)
            return;
        bodySprite = Sprite.Create(body, new Rect(0, 0, body.width, body.height), Vector2.one * 0.5f, 1f);
        starSprite = Sprite.Create(star, new Rect(0, 0, star.width, star.height), Vector2.one * 0.5f, 1f);
        swarmerFinSprite = Sprite.Create(swarmerFin, new Rect(0, 0, swarmerFin.width, swarmerFin.height),
            new Vector2(0f, 0.5f), 1f);
        swarmerCapSprite = Sprite.Create(swarmerCap, new Rect(0, 0, swarmerCap.width, swarmerCap.height),
            Vector2.one * 0.5f, 1f);
        for (int i = 0; i < glyphs.Length; i++)
            glyphs[i] = Sprite.Create(strip, new Rect(i * 15, 0, 15, 15), Vector2.zero, 1f,
                0, SpriteMeshType.FullRect);

        lastOrbitCenter = GetOrbitCenter();
        SetUpMarbles();
        Study = gameObject.AddComponent<StudyPearlLearning>();
    }

    public IteratorPearl CreateDataPearl(Vector2 worldPosition, Color color)
    {
        if (bodySprite == null)
            throw new System.InvalidOperationException("Room pearl textures are not initialized.");
        IteratorPearl pearl = CreatePearl(worldPosition, color, 0, null);
        loosePearls.Add(pearl);
        return pearl;
    }

    internal void RemoveDataPearl(IteratorPearl pearl)
    {
        if (loosePearls.Remove(pearl) && pearl != null)
            Destroy(pearl.gameObject);
    }

    private void SetUpMarbles()
    {
        Vector2 initialOrbitPosition = new Vector2(500f, 300f);
        for (int i = 0; i < 6; i++)
            AddMarble(initialOrbitPosition + Direction(Random.Range(0f, 360f)) * 20f,
                i == 5 ? 2 : i == 2 || i == 3 ? 1 : 0, -2, 35f);
        for (int i = 0; i < 2; i++)
            AddMarble(initialOrbitPosition + Direction(Random.Range(0f, 360f)) * 20f,
                i == 1 ? 2 : 0, -2, 100f, 1);

        AddMarble(new Vector2(220f, 300f), 1);
        Vector2 axis = Direction(-32.7346f);
        Vector2 across = Vector2.Perpendicular(axis);
        for (int row = 0; row < 3; row++)
        for (int column = 0; column < 5; column++)
        {
            if (row == 2 && column == 2)
                continue;
            int color = (row == 2 && column == 0) || (row == 1 && column == 3) ? 2 : 1;
            AddMarble(new Vector2(280f, 130f) + across * (row * 17f) + axis * (column * 17f), color);
        }

        AddMarble(new Vector2(687f, 318f), 1);
        AddMarble(new Vector2(687f, 318f), 0, marbles.Count - 1, 18f);
        AddMarble(new Vector2(650f, 567f), 2);
        int upperPearl = marbles.Count - 1;
        AddMarble(new Vector2(640f, 577f), 1, upperPearl, 38f);
        AddMarble(new Vector2(640f, 577f), 2, upperPearl, 38f);
        AddMarble(new Vector2(317f, 100f), 2);
        AddMarble(new Vector2(747f, 474f), 0);
        AddMarble(new Vector2(314f, 600f), 2);
        AddMarble(new Vector2(308f, 611f), 2);
        AddMarble(new Vector2(751f, 231f), 1);
        AddMarble(new Vector2(760f, 224f), 1);
        AddMarble(new Vector2(720f, 234f), 0);
        AddMarble(new Vector2(309f, 452f), 0);
        AddMarble(new Vector2(309f, 452f), 1, marbles.Count - 1, 42f, speed: 0.8f);
        AddMarble(new Vector2(309f, 452f), 0, marbles.Count - 1, 12f);
    }

    private void AddMarble(Vector2 position, int color, int parent = -1, float radius = 0f,
        int circle = 0, float speed = 3f)
    {
        int number = marbles.Count + 1;
        Random.State state = Random.state;
        Random.InitState(12842 + number);
        Random.Range(1, 1);
        Sprite glyph = glyphs[Random.Range(0, glyphs.Length)];
        Random.state = state;
        Color tint = color == 0 ? new Color32(255, 122, 2, 255) :
            color == 1 ? new Color(0.7f, 0.7f, 0.7f) : new Color(0.01f, 0.01f, 0.01f);
        marbles.Add(new Marble
        {
            Pearl = CreatePearl(brain.RoomToWorld(position), tint, number, glyph),
            RoomPosition = position,
            OrbitParent = parent,
            Circle = circle,
            Radius = radius,
            Angle = Random.Range(0f, 360f),
            Speed = speed,
            FlattenAngle = Random.Range(0f, 360f),
            FlattenFactor = Random.Range(0.5f, 1f)
        });
    }

    private IteratorPearl CreatePearl(Vector2 position, Color color, int number, Sprite glyph)
    {
        GameObject item = new GameObject(number == 0 ? "DataPearl" : $"PebblesPearl {number}");
        item.transform.SetParent(transform, false);
        IteratorPearl pearl = item.AddComponent<IteratorPearl>();
        Sprite glow = number == 0 ? LightSpot : null;
        pearl.Initialize(position, brain.GamePixel, color, number, bodySprite, starSprite, glyph, glow);
        return pearl;
    }

    private static Sprite CreateGlimmerSprite()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var colors = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 offset = (new Vector2(x, y) + Vector2.one * 0.5f) * (2f / size) - Vector2.one;
            float alpha = Mathf.Pow(Mathf.Clamp01(1f - offset.sqrMagnitude), 3.5f);
            colors[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(colors);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size,
            0, SpriteMeshType.FullRect);
    }

    internal bool CanGrabAt(Vector2 point) => (Study == null || !Study.Active) && FindPearlAt(point) != null;

    private IteratorPearl FindPearlAt(Vector2 point)
    {
        if (brain == null)
            return null;
        if (brain.Ambient.TryGrab(point, out IteratorPearl presented))
            return presented;
        if (puppetCollider != null && puppetCollider.OverlapPoint(point))
            return null;
        float closest = 12f * brain.GamePixel;
        IteratorPearl candidate = null;
        foreach (Marble marble in marbles)
            Consider(marble.Pearl);
        foreach (IteratorPearl pearl in loosePearls)
            Consider(pearl);
        return candidate;

        void Consider(IteratorPearl pearl)
        {
            if (pearl == null || pearl.Held)
                return;
            float distance = Vector2.Distance(point, pearl.transform.position);
            if (distance >= closest)
                return;
            closest = distance;
            candidate = pearl;
        }
    }

    private void Update()
    {
        if (brain == null || brain.IsBeingDragged || !HasPearls)
            return;
        Vector2 pointer = brain.CursorWorldPoint;
        if (!Input.GetMouseButton(0))
        {
            if (heldPearl != null)
            {
                bool dragged = movedPearl || Vector2.Distance(Input.mousePosition, pressScreen) >= 4f;
                bool transferred = dragged && Study != null &&
                    Study.TryReceive(heldPearl, pointer + grabOffset, grabOrigin);
                if (!transferred)
                    heldPearl.Release();
            }
            heldPearl = null;
            ownsPress = false;
            Study?.UpdateReceivingHint(null, pointer);
        }
        else if (heldPearl != null)
        {
            movedPearl |= Vector2.Distance(Input.mousePosition, pressScreen) >= 4f;
            Study?.UpdateReceivingHint(movedPearl ? heldPearl : null, pointer + grabOffset);
        }

        if (!Input.GetMouseButtonDown(0) ||
            (Study != null && (Study.Active || Study.ContainsPointer(Input.mousePosition))) ||
            (MediaSettings != null && MediaSettings.ContainsPointer(Input.mousePosition)))
            return;
        heldPearl = FindPearlAt(pointer);
        if (heldPearl == null)
            return;
        ownsPress = true;
        brain.Ambient.Interrupt(heldPearl);
        pressScreen = Input.mousePosition;
        movedPearl = false;
        grabOrigin = heldPearl.Position;
        grabOffset = (Vector2)heldPearl.transform.position - pointer;
        heldPearl.PickUp();
    }

    private void LateUpdate()
    {
        if (brain == null || !HasPearls)
            return;
        float radius = 5f * brain.GamePixel;
        Vector2 min = brain.RoomToWorld(Vector2.zero) + Vector2.one * radius;
        Vector2 max = brain.RoomToWorld(brain.RoomSizePixels) - Vector2.one * radius;
        if (heldPearl != null)
        {
            Vector2 pointer = brain.CursorWorldPoint + grabOffset;
            heldPearl.HoldAt(new Vector2(Mathf.Clamp(pointer.x, min.x, max.x),
                Mathf.Clamp(pointer.y, min.y, max.y)));
        }
        Vector2 newOrbitCenter = GetOrbitCenter();
        float deltaTime = Mathf.Min(Time.deltaTime, 0.1f);
        accumulator += deltaTime;
        while (accumulator >= Tick)
        {
            accumulator -= Tick;
            orbitCenter = Vector2.Lerp(lastOrbitCenter, newOrbitCenter,
                1f - accumulator / Mathf.Max(Tick, deltaTime));
            brain.Ambient.TickOrbit();
            foreach (Marble marble in marbles)
            {
                if (marble.Pearl != null)
                {
                    Vector2 target = GetTarget(marble, out float speed);
                    if (brain.Ambient.TryPearlTarget(marble.Pearl, out Vector2 inspectionPoint))
                    {
                        if (brain.Ambient.Orbiting) marble.Pearl.OrbitStep(inspectionPoint);
                        else marble.Pearl.Step(inspectionPoint, min, max, true);
                    }
                    else marble.Pearl.Step(target, min, max);
                    marble.Angle = Mathf.Repeat(marble.Angle + speed * (marble.Circle == 0 ? 1f : -1f), 360f);
                }
            }
            foreach (IteratorPearl pearl in loosePearls)
                if (pearl != null)
                    pearl.Step(Study?.HomeFor(pearl), min, max);
        }
        lastOrbitCenter = newOrbitCenter;
        float fraction = accumulator / Tick;
        foreach (Marble marble in marbles)
            if (marble.Pearl != null)
                marble.Pearl.Render(fraction);
        foreach (IteratorPearl pearl in loosePearls)
            if (pearl != null)
                pearl.Render(fraction);
    }

    private Vector2 GetTarget(Marble marble, out float speed)
    {
        speed = marble.Speed;
        if (marble.Pearl.Held)
            return marble.Pearl.Position;
        if (marble.OrbitParent == -1)
            return brain.RoomToWorld(marble.RoomPosition);
        IteratorPearl parent = marble.OrbitParent == -2 ? null : marbles[marble.OrbitParent].Pearl;
        if (marble.OrbitParent >= 0 && parent == null)
            return brain.RoomToWorld(marble.RoomPosition);
        Vector2 center = parent != null ? parent.Position : orbitCenter;
        Vector2 groupCenter = parent != null ? parent.Position : (Vector2)transform.position;
        Marble leader = marble;
        float radius = marble.Radius;
        int count = 1;
        int index = 0;
        foreach (Marble other in marbles)
        {
            if (other == marble || other.Pearl == null || other.Pearl.Held ||
                other.OrbitParent != marble.OrbitParent || other.Circle != marble.Circle ||
                Vector2.Distance(other.Pearl.Position, groupCenter) >= other.Radius * brain.GamePixel * 4f)
                continue;
            count++;
            radius += other.Radius;
            if (other.Pearl.Number < marble.Pearl.Number)
                index++;
            if (other.Pearl.Number < leader.Pearl.Number)
                leader = other;
        }
        Vector2 offset = Direction(leader.Angle + index * (360f / count));
        Vector2 flattenAxis = Direction(leader.FlattenAngle);
        offset -= flattenAxis * Vector2.Dot(offset, flattenAxis) * (1f - leader.FlattenFactor);
        speed = leader.Speed;
        return center + offset * (radius / count * Mathf.Lerp(1f / leader.FlattenFactor, 1f, 0.5f) * brain.GamePixel);
    }

    private Vector2 GetOrbitCenter() =>
        halo != null ? halo.OrbitCenter : (Vector2)brain.head.position;

    internal IteratorPearl PickMarble() => HasPearls ? marbles[Random.Range(0, marbles.Count)].Pearl : null;

    internal bool CanObserve(IteratorPearl pearl)
    {
        if (pearl == null || pearl.Held || pearl.Number <= 0 || pearl.Number > marbles.Count ||
            marbles[pearl.Number - 1].OrbitParent == -2)
            return false;
        return Vector2.Distance(brain.WorldToRoom(pearl.Position), new Vector2(250f, 150f)) >= 100f;
    }

    internal bool IsSolid(Vector2 roomPoint)
    {
        if (solidRows == null)
            return false;
        Vector2 uv = roomPoint / brain.RoomSizePixels;
        int x = Mathf.Clamp((int)(uv.x * SourceWidth), 0, SourceWidth - 1);
        int y = Mathf.Clamp((int)(uv.y * SourceHeight), 0, SourceHeight - 1);
        return IsSolidTile(x, y);
    }

    internal int TerrainProximity(Vector2 roomPoint, int maximum)
    {
        if (solidRows == null)
            return maximum;
        Vector2 uv = roomPoint / brain.RoomSizePixels;
        int x = Mathf.Clamp((int)(uv.x * SourceWidth), 0, SourceWidth - 1);
        int y = Mathf.Clamp((int)(uv.y * SourceHeight), 0, SourceHeight - 1);
        if (IsSolidTile(x, y))
            return 0;
        for (int distance = 1; distance < maximum; distance++)
        {
            for (int dx = -distance; dx <= distance; dx++)
                if (IsSolidTile(x + dx, y - distance) || IsSolidTile(x + dx, y + distance))
                    return distance;
            for (int dy = 1 - distance; dy < distance; dy++)
                if (IsSolidTile(x - distance, y + dy) || IsSolidTile(x + distance, y + dy))
                    return distance;
        }
        return maximum;
    }

    private bool IsSolidTile(int x, int y) => x < 0 || x >= SourceWidth || y < 0 || y >= SourceHeight ||
        (y < solidRows.Length && x < solidRows[y].Length && solidRows[y][x] == '#');

    internal static Vector2 Direction(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
    }

    private void OnDisable()
    {
        heldPearl?.Release();
        heldPearl = null;
        ownsPress = false;
    }

    private void OnDestroy()
    {
        Destroy(bodySprite);
        Destroy(starSprite);
        if (glimmerSprite != null)
        {
            Destroy(glimmerSprite.texture);
            Destroy(glimmerSprite);
        }
        foreach (Sprite glyph in glyphs)
            Destroy(glyph);
    }
}
