using System;
using UnityEngine;

// Read the animated torso in Update before the arm and cable render in LateUpdate.
[DefaultExecutionOrder(10)]
public class OracleArm : MonoBehaviour
{
    [Header("Oracle target")]
    public Transform puppetBody;
    [SerializeField] private Transform backAttachment;
    [Tooltip("World offset from the puppet root when there is no back attachment.")]
    public Vector2 connectionOffset = new Vector2(0f, -0.17f);
    public Vector2 AttachmentPosition
    {
        get
        {
            GetBodyPoints(out _, out Vector2 lower);
            return lower;
        }
    }

    [Header("Rain World room frame")]
    [Tooltip("SSOracleBehavior's standard room frame, expressed in 20 px tiles.")]
    public Vector2Int roomSizeInTiles = new Vector2Int(48, 36);
    public float roomPixelsPerUnit = 100f;
    [Tooltip("Carriage speed along the edge in world units per second.")]
    [Min(0.1f)] public float carriageSpeed = 9f;
    [SerializeField, Min(0f)] private float carriagePivotInset = 0.27f;
    public float currentTrackPos = 2.5f;
    public float RenderTrackPosition => renderTrack;
    public bool IsCarriageMoving => carriageMoving;
    public Vector2 CarriageContact => FramePosition(renderTrack);

    [Header("Extended span lengths")]
    public float[] segmentLengths = { 3f, 1.5f, 0.9f, 0.3f };
    // Four simulated joints plus the render socket. All consumers use this render pose.
    public Vector3[] joints { get; private set; }
    public Vector2[] Elbows { get; private set; }

    private readonly Vector2[] cornerPositions = new Vector2[4];
    private Vector2[] positions;
    private Vector2[] previousPositions;
    private Vector2[] velocities;
    private float[] remainingReach;
    private float[] bendSigns;
    private float[] lastChords;
    private float[] cogTurns;
    private float[] lastCogTurns;
    private Camera mainCam;
    private PuppetBodyGraphics bodyGraphics;
    private PuppetAnimator puppetPose;
    private SSOraclePetBrain brain;
    private bool carriageMoving;
    private float carriageGoal;
    private float candidateTrack;
    private float candidateAge;
    private float previousTrack;
    private float renderTrack;
    private float accumulator;
    private Vector2 lastUpperBody;
    private Vector2 lastLowerBody;
    private Vector3? dragTarget;

    private const float Step = 1f / 40f;
    private const float BaseGoalDwell = 0.18f;
    private const float BaseGoalTolerance = 0.30f;
    private const float BaseStartDistance = 1.45f;
    private const float BaseStopDistance = 0.22f;

    private float GamePixel => 1f / Mathf.Max(1f, roomPixelsPerUnit);

    private void Start()
    {
        mainCam = Camera.main;
        if (puppetBody != null)
        {
            bodyGraphics = puppetBody.GetComponentInChildren<PuppetBodyGraphics>();
            puppetPose = puppetBody.GetComponent<PuppetAnimator>();
            brain = puppetBody.GetComponent<SSOraclePetBrain>();
        }
    }

    private void Update()
    {
        if (puppetBody == null || segmentLengths == null || segmentLengths.Length == 0)
            return;

        if (mainCam == null)
            mainCam = Camera.main;
        RefreshRoomFrame();
        if (positions == null || positions.Length != segmentLengths.Length)
            InitializeChain();

        Vector3? drag = dragTarget;
        dragTarget = null;
        GetBodyPoints(out Vector2 upperBody, out Vector2 lowerBody);
        Vector2 socketOffset = lowerBody - (Vector2)puppetBody.position;
        Vector2 requestedSocket = drag.HasValue ? (Vector2)drag.Value + socketOffset : lowerBody;
        // Leave a little travel in the tail constraint when a mouse drag reaches full extension.
        UpdateReach();
        float maxReach = Mathf.Max(0.01f, remainingReach[0] - 0.09f);
        float frameTime = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);
        accumulator += frameTime;

        while (accumulator >= Step)
        {
            accumulator -= Step;
            previousTrack = currentTrackPos;
            Vector2 root = MoveCarriage(requestedSocket, maxReach, drag.HasValue);
            Vector2 stepSocket = LimitReach(root, requestedSocket, maxReach);
            Vector2 dragDelta = stepSocket - lowerBody;
            float blend = 1f - accumulator / Mathf.Max(Step, frameTime);
            SimulateJoints(root,
                Vector2.Lerp(lastUpperBody, upperBody + dragDelta, blend),
                Vector2.Lerp(lastLowerBody, stepSocket, blend));
        }

        float fraction = accumulator / Step;
        renderTrack = MoveOnTrack(previousTrack, currentTrackPos,
            Mathf.Abs(TrackDelta(previousTrack, currentTrackPos)) * fraction);
        Vector2 renderRoot = CarriagePivot(renderTrack);
        if (drag.HasValue || Vector2.Distance(renderRoot, requestedSocket) > maxReach)
        {
            Vector2 bodyPosition = LimitReach(renderRoot, requestedSocket, maxReach) - socketOffset;
            puppetBody.position = new Vector3(bodyPosition.x, bodyPosition.y,
                drag.HasValue ? drag.Value.z : puppetBody.position.z);
        }
        GetBodyPoints(out lastUpperBody, out lastLowerBody);
        WriteRenderPose(renderRoot, fraction);
    }

    private void InitializeChain()
    {
        int count = segmentLengths.Length;
        positions = new Vector2[count];
        previousPositions = new Vector2[count];
        velocities = new Vector2[count];
        remainingReach = new float[count];
        bendSigns = new float[count];
        cogTurns = new float[count];
        lastCogTurns = new float[count];
        lastChords = new float[count];
        joints = new Vector3[count + 1];
        Elbows = new Vector2[count];

        UpdateReach();
        currentTrackPos = ClosestTrackPosition(AttachmentPosition);
        previousTrack = renderTrack = candidateTrack = carriageGoal = currentTrackPos;
        candidateAge = accumulator = 0f;
        carriageMoving = false;

        // PreviewCapture can set a seed without changing the random state used by the pet.
        System.Random random = PreviewCapture.ArmSeed is int seed ? new System.Random(seed) : new System.Random();
        Vector2 root = CarriagePivot(currentTrackPos);
        GetBodyPoints(out lastUpperBody, out lastLowerBody);
        for (int i = 0; i < count; i++)
        {
            positions[i] = previousPositions[i] = root;
            bendSigns[i] = random.Next(2) == 0 ? -1f : 1f;
            lastCogTurns[i] = cogTurns[i] = (float)random.NextDouble();
            lastChords[i] = i == count - 1 ? Vector2.Distance(root, lastLowerBody) : 0f;
        }

        // Let the original all-at-the-base initial state unfold before drawing the desktop pet.
        for (int i = 0; i < 40; i++)
            SimulateJoints(root, lastUpperBody, lastLowerBody);
        Array.Copy(positions, previousPositions, count);
        Array.Copy(cogTurns, lastCogTurns, count);
        WriteRenderPose(root, 0f);
    }

    private void GetBodyPoints(out Vector2 upper, out Vector2 lower)
    {
        // SS draws the last span into the second body chunk, under the gown.
        if (bodyGraphics != null && bodyGraphics.TryGetBodyChunks(out upper, out lower))
            return;

        Vector2 up = puppetPose != null && puppetPose.head != null && puppetPose.body != null
            ? ((Vector2)puppetPose.head.position - (Vector2)puppetPose.body.position).normalized
            : (Vector2)(puppetBody != null ? puppetBody.up : transform.up);
        lower = backAttachment != null ? (Vector2)backAttachment.position
            : puppetBody != null ? (Vector2)puppetBody.position + connectionOffset
            : (Vector2)transform.position + connectionOffset;
        upper = lower + up * (9f * GamePixel);
    }

    private void SimulateJoints(Vector2 root, Vector2 upper, Vector2 lower)
    {
        int tail = positions.Length - 1;
        Array.Copy(positions, previousPositions, positions.Length);
        for (int i = 0; i <= tail; i++)
        {
            positions[i] += velocities[i];
            velocities[i] *= 0.7f;
            if (i == 0)
                positions[i] = root;

            if (i > 0 && i < tail)
            {
                if (i == 1 && (carriageMoving || RoomTileIsSolid(SolveElbow(0, positions[0], positions[1]))))
                    SteerFirstJoint();
                ResolveRoomCollision(ref positions[i], ref velocities[i]);
            }

            if (i < tail)
                ApplySpanConstraint(i, tail);
            else if (i > 0)
                TetherTail(i, upper, lower);
        }

        // Mouse input can move the anchored body faster than the original room behavior.
        // Distribute only overextension while preserving the solver's pose within reach.
        for (int i = 1; i <= tail; i++)
            positions[i] = KeepLinkInReach(positions[i], positions[i - 1], lower, i);

        for (int i = 0; i <= tail; i++)
        {
            float chord = Vector2.Distance(positions[i], i == tail ? lower : positions[i + 1]);
            lastCogTurns[i] = cogTurns[i];
            float direction = i % 2 == 0 ? -1f : 1f;
            cogTurns[i] += (lastChords[i] - chord) / Length(i) * direction * 2f;
            lastChords[i] = chord;
        }
    }

    private void SteerFirstJoint()
    {
        Vector2 anchor = positions[0];
        Vector2 next = positions[2];
        Vector2 preferred = InverseKinematic(anchor, next, Length(0), Length(1), bendSigns[1]);
        Vector2 other = InverseKinematic(anchor, next, Length(0), Length(1), -bendSigns[1]);
        int score = BendCollisionScore(anchor, preferred);
        if (score > BendCollisionScore(anchor, other))
            bendSigns[1] = -bendSigns[1];
        else if (score == 0)
            velocities[1] += Vector2.ClampMagnitude(preferred - positions[1], 100f * GamePixel) * 0.018f;
    }

    private int BendCollisionScore(Vector2 anchor, Vector2 joint)
    {
        int score = RoomTileIsSolid(joint) ? 10 : 0;
        Vector2 elbow = SolveElbow(0, anchor, Vector2.Lerp(joint, anchor, 0.2f));
        return score + (RoomTileIsSolid(elbow) ? 1 : 0);
    }

    private void ApplySpanConstraint(int index, int tail)
    {
        Vector2 difference = positions[index + 1] - positions[index];
        float distance = difference.magnitude;
        Vector2 direction = distance > 0.00001f ? difference / distance : Vector2.zero;
        float minimumRatio = 0.5f;
        if (index > 0)
        {
            Vector2 previous = (positions[index] - positions[index - 1]).normalized;
            minimumRatio = Mathf.Lerp(1f, 0.2f, (Vector2.Dot(previous, direction) + 1f) * 0.5f);
        }

        float length = Length(index);
        float constrained = Mathf.Clamp(distance, length * minimumRatio, length);
        float weight = index == 0 ? 0f : index == tail - 1 ? 1f : 0.5f;
        Vector2 correction = direction * (distance - constrained);
        positions[index] += correction * weight;
        velocities[index] += correction * weight;
        velocities[index + 1] -= correction * (1f - weight);
    }

    private void TetherTail(int index, Vector2 upper, Vector2 lower)
    {
        float length = Length(index);
        Vector2 up = (upper - lower).normalized;
        Vector2 target = lower - up * (length * 0.5f)
            + (positions[index] - lower).normalized * (length * 0.5f);
        Vector2 attraction = Vector2.ClampMagnitude(target - positions[index], 50f * GamePixel) * 0.024f;
        positions[index] += attraction;
        velocities[index] += attraction;

        Vector2 outward = (positions[index] - upper).normalized;
        Vector2 correction = upper + (outward == Vector2.zero ? -up : outward) * length - positions[index];
        positions[index] += correction;
        velocities[index] += correction;
    }

    private void WriteRenderPose(Vector2 root, float blend)
    {
        joints[0] = root;
        Vector2 socket = AttachmentPosition;
        for (int i = 1; i < positions.Length; i++)
        {
            Vector2 position = Vector2.Lerp(previousPositions[i], positions[i], blend);
            joints[i] = KeepLinkInReach(position, joints[i - 1], socket, i);
        }
        joints[positions.Length] = socket;
        for (int i = 0; i < Elbows.Length; i++)
            Elbows[i] = SolveElbow(i, joints[i], joints[i + 1]);
    }

    public float GetCogTurns(int index) =>
        Mathf.Lerp(lastCogTurns[index], cogTurns[index], accumulator / Step);

    private Vector2 MoveCarriage(Vector2 target, float maxReach, bool dragging)
    {
        Vector2 root = CarriagePivot(currentTrackPos);
        float distance = Vector2.Distance(root, target);
        float goal = ClosestTrackPosition(target);
        bool atReachLimit = distance > maxReach;
        bool restingGoal = false;
        bool restingGoalStable = false;
        if (!dragging && !atReachLimit && brain != null &&
            brain.TryGetRestingBaseGoal(out Vector2 restTarget, out restingGoalStable))
        {
            float restTrack = ClosestTrackPosition(restTarget);
            // The desktop rail has different proportions. Keep the socket reachable.
            if (Vector2.Distance(CarriagePivot(restTrack), target) <= maxReach)
            {
                goal = restTrack;
                restingGoal = true;
            }
        }

        if (Mathf.Abs(TrackDelta(candidateTrack, goal)) > BaseGoalTolerance)
        {
            candidateTrack = goal;
            candidateAge = 0f;
        }
        else
        {
            candidateAge = Mathf.Min(BaseGoalDwell, candidateAge + Step);
        }

        // Hold the base during small pose changes or a flick across the rail.
        // At full reach the carriage starts immediately for either input source.
        bool goalIsStable = candidateAge >= BaseGoalDwell;
        if (atReachLimit)
        {
            carriageGoal = goal;
            carriageMoving = true;
        }
        else if (restingGoal)
        {
            float threshold = (carriageMoving ? 50f : 350f) * GamePixel;
            carriageMoving = restingGoalStable &&
                Vector2.Distance(FramePosition(currentTrackPos), FramePosition(goal)) > threshold;
            if (carriageMoving)
                carriageGoal = goal;
        }
        else if (goalIsStable)
        {
            float threshold = carriageMoving ? BaseStopDistance : BaseStartDistance;
            carriageMoving = Mathf.Abs(TrackDelta(currentTrackPos, goal)) > threshold;
            if (carriageMoving)
                carriageGoal = goal;
        }

        if (!carriageMoving)
            return root;

        float nextTrack = MoveOnTrack(currentTrackPos, carriageGoal, carriageSpeed * Step);
        Vector2 nextRoot = CarriagePivot(nextTrack);
        float nextDistance = Vector2.Distance(nextRoot, target);
        if (!dragging && distance <= maxReach && nextDistance > maxReach + 0.001f)
        {
            carriageMoving = false;
            return root;
        }
        currentTrackPos = nextTrack;
        if (Mathf.Abs(TrackDelta(currentTrackPos, carriageGoal)) < 0.001f)
            carriageMoving = false;
        return nextRoot;
    }

    private void RefreshRoomFrame()
    {
        if (mainCam != null && mainCam.orthographic)
        {
            Vector3 bottomLeft = mainCam.ViewportToWorldPoint(new Vector3(0f, 0f, -mainCam.transform.position.z));
            Vector3 topRight = mainCam.ViewportToWorldPoint(new Vector3(1f, 1f, -mainCam.transform.position.z));
            cornerPositions[0] = new Vector2(bottomLeft.x, topRight.y);
            cornerPositions[1] = new Vector2(topRight.x, topRight.y);
            cornerPositions[2] = new Vector2(topRight.x, bottomLeft.y);
            cornerPositions[3] = new Vector2(bottomLeft.x, bottomLeft.y);
            return;
        }
        float pixelScale = 1f / Mathf.Max(1f, roomPixelsPerUnit);
        float tileSize = 20f * pixelScale;

        Vector2 roomCenter = mainCam != null
            ? (Vector2)mainCam.transform.position
            : Vector2.zero;
        roomCenter.x -= roomSizeInTiles.x * tileSize * 0.5f;
        roomCenter.y -= roomSizeInTiles.y * tileSize * 0.5f;

        // These are the room-tile anchors used by OracleArm's standard SS frame.
        cornerPositions[0] = roomCenter + new Vector2(10.5f, 31.5f) * tileSize;
        cornerPositions[1] = roomCenter + new Vector2(38.5f, 31.5f) * tileSize;
        cornerPositions[2] = roomCenter + new Vector2(38.5f, 3.5f) * tileSize;
        cornerPositions[3] = roomCenter + new Vector2(10.5f, 3.5f) * tileSize;
    }

    private Vector2 SolveElbow(int span, Vector2 start, Vector2 end)
    {
        float piece = Length(span) / 3f;
        float innerPiece = span == segmentLengths.Length - 1 ? piece : 2f * piece;
        return InverseKinematic(end, start, piece, innerPiece, span % 2 == 0 ? 1f : -1f);
    }

    private static Vector2 InverseKinematic(Vector2 start, Vector2 target, float first, float second, float sign)
    {
        Vector2 delta = target - start;
        float distance = Mathf.Max(delta.magnitude, 0.00001f);
        float cosine = (distance * distance + first * first - second * second) / (2f * distance * first);
        float angle = Mathf.Atan2(delta.x, delta.y) + Mathf.Acos(Mathf.Clamp(cosine, 0.2f, 0.98f)) * sign;
        return start + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * first;
    }

    private float Length(int index) => Mathf.Max(0.01f, segmentLengths[index]);

    private void UpdateReach()
    {
        float reach = 0f;
        for (int i = remainingReach.Length - 1; i >= 0; i--)
        {
            reach += Length(i);
            remainingReach[i] = reach;
        }
    }

    private Vector2 KeepLinkInReach(Vector2 point, Vector2 upstream, Vector2 socket, int index)
    {
        float link = Length(index - 1);
        float remaining = remainingReach[index];
        Vector2 fromUpstream = point - upstream;
        Vector2 fromSocket = point - socket;
        if (fromUpstream.sqrMagnitude <= link * link && fromSocket.sqrMagnitude <= remaining * remaining)
            return point;

        // Find the closest admissible point in the two reach disks.
        Vector2 limited = upstream + Vector2.ClampMagnitude(fromUpstream, link);
        if ((limited - socket).sqrMagnitude <= remaining * remaining)
            return limited;

        limited = socket + Vector2.ClampMagnitude(fromSocket, remaining);
        if ((limited - upstream).sqrMagnitude <= link * link)
            return limited;

        Vector2 span = socket - upstream;
        float distance = span.magnitude;
        if (distance < 0.00001f)
            return upstream + Vector2.ClampMagnitude(fromUpstream, Mathf.Min(link, remaining));
        Vector2 direction = span / distance;
        float along = (distance * distance + link * link - remaining * remaining) / (2f * distance);
        along = Mathf.Clamp(along, -link, link);
        Vector2 normal = new Vector2(-direction.y, direction.x);
        float height = Mathf.Sqrt(Mathf.Max(0f, link * link - along * along));
        return upstream + direction * along + normal * (height * Mathf.Sign(Vector2.Dot(fromUpstream, normal)));
    }

    private static Vector2 LimitReach(Vector2 root, Vector2 target, float maximum)
    {
        return root + Vector2.ClampMagnitude(target - root, maximum);
    }

    // SS_AI tiles x=10..38, y=3..31 occupy the viewport. The eight corner slopes
    // form four diagonal faces, two tiles long. The ceiling shortcuts end at the viewport.
    private Vector2 ToRoomTiles(Vector2 point)
    {
        Vector2 bottomLeft = cornerPositions[3];
        Vector2 size = cornerPositions[1] - bottomLeft;
        return new Vector2((point.x - bottomLeft.x) * 29f / size.x, (point.y - bottomLeft.y) * 29f / size.y);
    }

    private bool RoomTileIsSolid(Vector2 point)
    {
        Vector2 tile = ToRoomTiles(point);
        if (tile.x < 0f || tile.x >= 29f || tile.y < 0f || tile.y >= 29f)
            return true;

        // Solid corner tiles (10,3), (38,3), (10,31), (38,31). Slope tiles
        // themselves are not Solid in Room.GetTile.
        return (tile.x < 1f || tile.x >= 28f) && (tile.y < 1f || tile.y >= 28f);
    }

    private void ResolveRoomCollision(ref Vector2 point, ref Vector2 velocity)
    {
        Vector2 bottomLeft = cornerPositions[3];
        Vector2 topRight = cornerPositions[1];
        float radius = GamePixel;
        float y = Mathf.Clamp(point.y, bottomLeft.y + radius, topRight.y - radius);
        if (point.y != y)
            velocity.y = 0f;
        float x = Mathf.Clamp(point.x, bottomLeft.x + radius, topRight.x - radius);
        if (point.x != x)
            velocity.x = 0f;
        point = new Vector2(x, y);

        Vector2 tile = ToRoomTiles(point);
        bool left = tile.x < 14.5f;
        bool bottom = tile.y < 14.5f;
        float cornerX = left ? tile.x : 29f - tile.x;
        float cornerY = bottom ? tile.y : 29f - tile.y;
        if (cornerX + cornerY >= 2f)
            return;

        float worldY = (2f - cornerX - cornerY) * (topRight.y - bottomLeft.y) / 29f + radius;
        point.y += bottom ? worldY : -worldY;
        if ((bottom && velocity.y < 0f) || (!bottom && velocity.y > 0f))
            velocity.y = 0f;
    }

    private float ClosestTrackPosition(Vector2 position)
    {
        float bestDistance = float.PositiveInfinity;
        float bestTrack = currentTrackPos;
        for (int i = 0; i < cornerPositions.Length; i++)
        {
            Vector2 start = cornerPositions[i];
            Vector2 end = cornerPositions[(i + 1) % cornerPositions.Length];
            Vector2 segment = end - start;
            float t = segment.sqrMagnitude < 0.0001f
                ? 0f
                : Mathf.Clamp01(Vector2.Dot(position - start, segment) / segment.sqrMagnitude);
            float distance = (position - (start + segment * t)).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTrack = i + t;
            }
        }
        return Mathf.Repeat(bestTrack, 4f);
    }

    private float MoveOnTrack(float current, float target, float distance)
    {
        float delta = TrackDelta(current, target);
        return TrackAtDistance(DistanceOnTrack(current) + Mathf.Clamp(delta, -distance, distance));
    }

    private float TrackDelta(float from, float to)
    {
        float perimeter = TrackLength();
        return Mathf.Repeat(DistanceOnTrack(to) - DistanceOnTrack(from) + perimeter * 0.5f, perimeter)
            - perimeter * 0.5f;
    }

    private float EdgeLength(int edge)
    {
        return Vector2.Distance(cornerPositions[edge], cornerPositions[(edge + 1) % 4]);
    }

    private float TrackLength()
    {
        return Mathf.Max(0.001f, 2f * (EdgeLength(0) + EdgeLength(1)));
    }

    private float DistanceOnTrack(float track)
    {
        track = Mathf.Repeat(track, 4f);
        int edge = Mathf.FloorToInt(track);
        float distance = (track - edge) * EdgeLength(edge);
        for (int i = 0; i < edge; i++)
            distance += EdgeLength(i);
        return distance;
    }

    private float TrackAtDistance(float distance)
    {
        distance = Mathf.Repeat(distance, TrackLength());
        for (int edge = 0; edge < 4; edge++)
        {
            float edgeLength = EdgeLength(edge);
            if (distance < edgeLength)
                return edge + distance / edgeLength;
            distance -= edgeLength;
        }
        return 0f;
    }

    private Vector2 FramePosition(float trackPosition)
    {
        float track = Mathf.Repeat(trackPosition, 4f);
        int trackEdge = Mathf.FloorToInt(track);
        return Vector2.Lerp(cornerPositions[trackEdge], cornerPositions[(trackEdge + 1) % 4], track - trackEdge);
    }

    public void RequestDragPosition(Vector3 position)
    {
        dragTarget = position;
    }

    public Vector2 GetCarriageTangent() => CarriageTangent(renderTrack);

    private Vector2 CarriagePivot(float track)
    {
        Vector2 tangent = CarriageTangent(track);
        Vector2 inward = new Vector2(tangent.y, -tangent.x);
        return FramePosition(track) + inward * carriagePivotInset;
    }

    private Vector2 CarriageTangent(float track)
    {
        // Blend the carriage orientation while its rail contact follows the corner.
        const float blendDistance = 0.42f;
        float distance = DistanceOnTrack(track);
        Vector2 before = FramePosition(TrackAtDistance(distance - blendDistance));
        Vector2 after = FramePosition(TrackAtDistance(distance + blendDistance));
        return (after - before).normalized;
    }

    public Vector2 GetArmElbowAnchor()
    {
        // The existing trunk guide is tied to the first joint after the base.
        if (joints != null && joints.Length > 1)
            return joints[1];
        return transform.position;
    }

    public Vector2 GetSecondJointAnchor()
    {
        if (joints != null && joints.Length > 2)
            return joints[2];
        return GetArmElbowAnchor();
    }
}
