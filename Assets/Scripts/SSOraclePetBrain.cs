using UnityEngine;

[DefaultExecutionOrder(-100)]
public sealed class SSOraclePetBrain : MonoBehaviour
{
    public enum BehaviorMode
    {
        Idle,
        Meditate,
        KeepDistance,
        Investigate,
        ShowMedia
    }

    [Header("目标与感知范围")]
    public Transform head;
    public Camera targetCamera;
    [SerializeField] private OracleArm arm;
    [Min(0.1f)] public float noticeRadius = 2.1f;
    [Min(0.1f)] public float trackedRadius = 2.65f;
    [Min(1f)] public float investigateRadiusPixels = 150f;
    [Min(0f)] public float leaveGraceDuration = 0.65f;
    [Min(0.01f)] public float returnDuration = 0.7f;
    [Min(0f)] public float attentionEaseIn = 0.22f;

    [Header("房间坐标适配")]
    public Vector2Int roomSizeInTiles = new Vector2Int(48, 36);
    [Min(1f)] public float roomPixelsPerUnit = 100f;
    [Tooltip("Source room keeps candidate body positions inside the rail rectangle. This inset keeps the desktop puppet inside the visible viewport.")]
    [Min(0f)] public float viewportInset = 0.5f;
    [SerializeField] private bool remixMeditation;

    [Header("鼠标互动")]
    [SerializeField, Min(0.01f)] private float idleHoverDuration = 0.6f;
    [SerializeField, Min(0.01f)] private float meditateHoverDuration = 1.2f;
    [SerializeField, Min(0.01f)] private float observationDuration = 2f;
    [SerializeField, Min(0.01f)] private float closeHoverDuration = 0.45f;

    public BehaviorMode Mode { get; private set; } = BehaviorMode.Idle;
    public BehaviorMode RestingMode { get; private set; } = BehaviorMode.Idle;
    public float AttentionWeight { get; private set; }
    public Vector3 GazePoint { get; private set; }
    public bool EyesClosed => Mode == BehaviorMode.Meditate || (Ambient != null && Ambient.Thinking);
    internal AmbientActivity Ambient { get; private set; }
    internal IteratorPearl ObservedPearl => observedPearl;
    public bool IsBeingDragged { get; private set; }
    internal bool ReactToPointer { get; private set; } = true;
    internal bool ResumeAfterMeditation
    {
        get => remixMeditation;
        set => remixMeditation = value;
    }
    internal Vector2 Destination => IsBeingDragged ? currentGetTo : nextPos;
    internal float SettledDuration => settledDuration;
    internal Vector2 CursorWorldPoint => targetCamera != null ? GetCursorWorldPoint() : Vector2.zero;
    internal Vector2 RoomSizePixels => new Vector2(Mathf.Max(1, roomSizeInTiles.x), Mathf.Max(1, roomSizeInTiles.y)) * 20f;
    internal int ObservedPearlNumber => observedPearl != null ? observedPearl.Number : 0;

    private const float SourceTicksPerSecond = 40f;
    private const float SourceDestinationHandleMin = 0.3f;
    private const float SourceDestinationHandleMax = 0.65f;
    private const float SettleDuration = 20f / SourceTicksPerSecond;
    private const float HoverTolerancePixels = 12f;
    private const float MinimumApproachPixels = 12f;
    private const float FaceClearancePixels = 34f;
    private const float RetreatStepPixels = 45f;
    private const float GlanceWeight = 0.17f;
    private const float ManualReplanDistance = 0.85f;
    private const float ManualReplanCooldown = 0.18f;

    private Vector2 currentGetTo;
    private Vector2 lastPos;
    private Vector2 nextPos;
    private Vector2 lastPosHandle;
    private Vector2 nextPosHandle;
    private Vector2 returningFromPoint;
    private Vector2 hoverAnchor;
    private Vector2 approachAnchor;
    private Vector2 lastObservedBodyPosition;
    private float pathProgression = 1f;
    private float lostCursorTimer;
    private float attentionReturnTimer;
    private float movementAccumulator;
    private float hoverTimer;
    private float closeHoverTimer;
    private float observationTimer;
    private float settledDuration;
    private float manualReplanTimer;
    private bool encounterHandled;
    private bool retreatUsed;
    private bool approachPending;
    private bool syncAfterDrag;
    private SSRoomPearls roomPearls;
    private IteratorPearl observedPearl;
    private float pearlObservationAngle;
    private float resumeAmbientTimer;
    private bool pausingForCursor;

    internal float GamePixel => 1f / Mathf.Max(1f, roomPixelsPerUnit);
    internal Vector2 ConstrainBodyPosition(Vector2 point) => ClampToRoom(point);
    private float InvestigateRadius => investigateRadiusPixels * GamePixel;

    private void Awake()
    {
        if (head == null)
            head = transform;
        if (targetCamera == null)
            targetCamera = Camera.main;

        roomPearls = GetComponent<SSRoomPearls>();
        Ambient = gameObject.AddComponent<AmbientActivity>();
        RestingMode = Random.value < 0.5f ? BehaviorMode.Meditate : BehaviorMode.Idle;
        Mode = RestingMode;
        pearlObservationAngle = Random.Range(0f, 360f);
        GazePoint = head.position;
        returningFromPoint = GazePoint;
        HoldCurrentPosition();
        if (arm == null)
            arm = FindAnyObjectByType<OracleArm>();
        if (Mode == BehaviorMode.Meditate && targetCamera != null)
            SetNewDestination(MeditationPosition());
    }

    private void Update()
    {
        if (head == null || targetCamera == null)
            return;

        if (Mode == BehaviorMode.ShowMedia)
            return;

        if (Ambient.Active && !IsBeingDragged)
        {
            movementAccumulator += Mathf.Min(Time.deltaTime, 0.1f);
            while (movementAccumulator >= 1f / SourceTicksPerSecond)
            {
                movementAccumulator -= 1f / SourceTicksPerSecond;
                AdvanceRoomPath();
            }
            LookAtMedia(Ambient.Focus);
            return;
        }

        if (syncAfterDrag)
        {
            HoldCurrentPosition();
            GazePoint = head.position;
            AttentionWeight = 0f;
            return;
        }

        if (IsBeingDragged)
        {
            manualReplanTimer = Mathf.Max(0f, manualReplanTimer - Time.deltaTime);
            movementAccumulator += Mathf.Min(Time.deltaTime, 0.1f);
            float manualStep = 1f / SourceTicksPerSecond;
            while (movementAccumulator >= manualStep)
            {
                movementAccumulator -= manualStep;
                AdvanceRoomPath();
            }
            GazePoint = head.position;
            AttentionWeight = 0f;
            return;
        }

        float interactionStep = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
        Vector2 cursorPoint = GetCursorWorldPoint();
        resumeAmbientTimer = Mathf.Max(0f, resumeAmbientTimer - interactionStep);
        bool pauseForFace = ReactToPointer && Mode == BehaviorMode.Idle && pathProgression >= 1f &&
            Vector2.Distance(head.position, cursorPoint) <= FaceClearancePixels * GamePixel;
        bool pauseForPearlDrag = roomPearls != null && roomPearls.OwnsPress;
        bool pauseAmbient = pauseForFace || pauseForPearlDrag;
        if (pauseAmbient && !pausingForCursor && Mode == BehaviorMode.Idle)
            HoldCurrentPosition();
        pausingForCursor = pauseAmbient;
        bool cursorNearby = ReactToPointer && UpdateCursorInteraction(cursorPoint, interactionStep);

        movementAccumulator += Mathf.Min(Time.deltaTime, 0.1f);
        float sourceStep = 1f / SourceTicksPerSecond;
        while (movementAccumulator >= sourceStep)
        {
            movementAccumulator -= sourceStep;
            AdvanceRoomPath();
            UpdateRestingMovement();
        }
        UpdateGaze(cursorPoint, cursorNearby, interactionStep);
    }

    private void LateUpdate()
    {
        // Sample after OracleArm.Update, which may constrain the body's actual position.
        if (syncAfterDrag && !IsBeingDragged)
        {
            syncAfterDrag = false;
            HoldCurrentPosition();
        }

        Vector2 position = transform.position;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.25f);
        float stillTolerance = Mathf.Max(0.001f, 3f * GamePixel * dt);
        bool carriageStill = arm == null || !arm.isActiveAndEnabled || !arm.IsCarriageMoving;
        bool still = !IsBeingDragged && pathProgression >= 1f && carriageStill &&
                     Vector2.Distance(position, lastObservedBodyPosition) <= stillTolerance;
        settledDuration = still ? Mathf.Min(SettleDuration, settledDuration + dt) : 0f;
        lastObservedBodyPosition = position;
    }

    public void BeginManualDrag()
    {
        Ambient.Interrupt();
        syncAfterDrag = false;
        IsBeingDragged = true;
        manualReplanTimer = 0f;
        observedPearl = null;
        HoldCurrentPosition();
        if (arm != null)
            arm.HoldBodyAtCurrentPosition();
    }

    public void SetManualDestination(Vector2 destination)
    {
        if (!IsBeingDragged)
            return;

        destination = ClampToRoom(destination);
        if (Vector2.Distance(nextPos, destination) < 0.02f)
            return;

        if (pathProgression >= 1f ||
            (manualReplanTimer <= 0f &&
             Vector2.Distance(nextPos, destination) >= ManualReplanDistance))
        {
            SetNewDestination(destination, destination - (Vector2)transform.position);
            manualReplanTimer = ManualReplanCooldown;
        }
        else
            nextPos = destination;
    }

    internal void SetShowMedia(bool showing)
    {
        if (showing)
            Ambient.Interrupt();
        HoldCurrentPosition();
        observedPearl = null;
        approachPending = encounterHandled = retreatUsed = false;
        hoverTimer = closeHoverTimer = observationTimer = attentionReturnTimer = lostCursorTimer = 0f;
        if (showing)
            Mode = BehaviorMode.ShowMedia;
        else
        {
            resumeAmbientTimer = 0.45f;
            ReturnToRestingMode();
        }
    }

    internal void LookAtMedia(Vector2 position)
    {
        GazePoint = position;
        AttentionWeight = Mathf.MoveTowards(AttentionWeight, 0.65f, Time.unscaledDeltaTime * 4f);
    }

    internal void StartViewing()
    {
        observedPearl = null;
        HoldCurrentPosition();
        arm?.HoldBodyAtCurrentPosition();
    }

    internal void AdjustViewingPosition(Vector2 target)
    {
        Vector2 delta = target - (Vector2)transform.position;
        if (delta.sqrMagnitude > 0.01f)
            SetNewDestination(target, delta);
    }

    internal void FinishViewing(IteratorPearl taken)
    {
        HoldCurrentPosition();
        arm?.HoldBodyAtCurrentPosition();
        resumeAmbientTimer = 0.7f;
        returningFromPoint = taken != null ? taken.Position : (Vector2)GazePoint;
        attentionReturnTimer = returnDuration;
    }

    internal void AdvanceShowMediaMovement(Vector2? destination)
    {
        AdvanceRoomPath();
        if (destination.HasValue)
            SetNewDestination(destination.Value);
    }

    internal void SetPointerReaction(bool enabled)
    {
        ReactToPointer = enabled;
        hoverTimer = closeHoverTimer = 0f;
        approachPending = encounterHandled = retreatUsed = false;
    }

    public void EndManualDrag()
    {
        if (!IsBeingDragged)
            return;
        IsBeingDragged = false;
        if (arm != null)
            arm.HoldBodyAtCurrentPosition();
        syncAfterDrag = true;
        RestingMode = BehaviorMode.Idle;
        Mode = BehaviorMode.Idle;
        resumeAmbientTimer = 1f;
        // Dropping the puppet consumes the approach; a new face dwell can still trigger one retreat.
        encounterHandled = true;
        retreatUsed = false;
        approachPending = false;
        lostCursorTimer = 0f;
        hoverTimer = closeHoverTimer = observationTimer = attentionReturnTimer = 0f;
        HoldCurrentPosition();
        GazePoint = head.position;
        AttentionWeight = 0f;
    }

    private void HoldCurrentPosition()
    {
        lastObservedBodyPosition = currentGetTo = lastPos = nextPos = transform.position;
        lastPosHandle = nextPosHandle = Vector2.zero;
        movementAccumulator = settledDuration = 0f;
        pathProgression = 1f;
    }

    internal void SetPreviewRestingMode(BehaviorMode mode)
    {
        Mode = RestingMode = mode;
        HoldCurrentPosition();
    }

    internal void SetPreviewRoute(Vector2 start, Vector2 destination)
    {
        Mode = RestingMode = BehaviorMode.Idle;
        resumeAmbientTimer = 10f;
        transform.position = new Vector3(start.x, start.y, transform.position.z);
        HoldCurrentPosition();
        SetNewDestination(destination, destination - start);
    }

    private bool UpdateCursorInteraction(Vector2 cursorPoint, float dt)
    {
        if (roomPearls != null && roomPearls.OwnsPress)
        {
            hoverTimer = closeHoverTimer = 0f;
            approachPending = false;
            return false;
        }

        float cursorDistance = Vector2.Distance(transform.position, cursorPoint);
        bool nearby = cursorDistance <= noticeRadius;
        bool tracked = cursorDistance <= Mathf.Max(noticeRadius, trackedRadius);
        bool observing = Mode == BehaviorMode.Investigate || Mode == BehaviorMode.KeepDistance;
        bool settled = settledDuration >= SettleDuration;

        if (!tracked)
        {
            lostCursorTimer = Mathf.Min(leaveGraceDuration, lostCursorTimer + dt);
            hoverTimer = closeHoverTimer = 0f;
            if (lostCursorTimer >= leaveGraceDuration)
            {
                approachPending = false;
                if (observing && settled)
                    ReturnToRestingMode();
                if (!observing || settled)
                    encounterHandled = retreatUsed = false;
            }
            return false;
        }
        lostCursorTimer = 0f;

        if (nearby && !encounterHandled)
        {
            if (hoverTimer <= 0f || !WithinHoverTolerance(cursorPoint, hoverAnchor))
            {
                hoverAnchor = cursorPoint;
                hoverTimer = dt;
            }
            else
            {
                hoverTimer += dt;
            }

            float dwell = Mode == BehaviorMode.Meditate ? meditateHoverDuration : idleHoverDuration;
            if (hoverTimer >= dwell)
            {
                encounterHandled = true;
                approachPending = true;
                approachAnchor = cursorPoint;
                observationTimer = attentionReturnTimer = 0f;
                observedPearl = null;
                if (Mode == BehaviorMode.Idle)
                    HoldCurrentPosition();
                Mode = BehaviorMode.Investigate;
            }
        }
        else
        {
            hoverTimer = 0f;
        }

        // A brief pass over the face is a glance. Sustained contact gets one small retreat.
        if (Mode != BehaviorMode.Meditate && !retreatUsed &&
            Vector2.Distance(head.position, cursorPoint) <= FaceClearancePixels * GamePixel)
        {
            closeHoverTimer += dt;
            if (settled && closeHoverTimer >= closeHoverDuration)
            {
                retreatUsed = true;
                if (TryRetreat(cursorPoint))
                {
                    encounterHandled = true;
                    approachPending = false;
                    observationTimer = attentionReturnTimer = 0f;
                    observedPearl = null;
                    Mode = BehaviorMode.KeepDistance;
                    return nearby;
                }
            }
        }
        else
        {
            closeHoverTimer = 0f;
        }

        if (!settled)
            return nearby;

        if (Mode == BehaviorMode.KeepDistance)
            Mode = BehaviorMode.Investigate;

        if (Mode == BehaviorMode.Investigate)
        {
            if (approachPending)
            {
                approachPending = false;
                if (nearby && WithinHoverTolerance(cursorPoint, approachAnchor) && TryApproach(cursorPoint))
                    return nearby;
            }

            observationTimer += dt;
            if (observationTimer >= observationDuration)
                ReturnToRestingMode();
        }

        return nearby;
    }

    private bool WithinHoverTolerance(Vector2 cursorPoint, Vector2 anchor) =>
        Vector2.Distance(cursorPoint, anchor) <= HoverTolerancePixels * GamePixel;

    private void UpdateGaze(Vector2 cursorPoint, bool cursorNearby, float dt)
    {
        float targetWeight;
        if (Mode == BehaviorMode.KeepDistance || Mode == BehaviorMode.Investigate)
        {
            if (lostCursorTimer <= 0f)
                GazePoint = cursorPoint;
            targetWeight = 1f;
        }
        else
        {
            Vector3 restingGaze = head.position;
            targetWeight = 0f;
            if (Mode == BehaviorMode.Meditate)
                restingGaze += Vector3.down * (40f * GamePixel);
            else if (Ambient.FollowingTaken)
            {
                restingGaze = Ambient.TakenPosition;
                targetWeight = 1f;
            }
            else if (cursorNearby && !retreatUsed)
            {
                restingGaze = cursorPoint;
                targetWeight = GlanceWeight;
            }
            else if (observedPearl != null && !observedPearl.Held && !pausingForCursor)
            {
                restingGaze = observedPearl.Position;
                targetWeight = 1f;
            }

            if (attentionReturnTimer > 0f)
            {
                attentionReturnTimer = Mathf.Max(0f, attentionReturnTimer - dt);
                float progress = 1f - attentionReturnTimer / Mathf.Max(0.01f, returnDuration);
                GazePoint = Vector3.Lerp(returningFromPoint, restingGaze, Mathf.SmoothStep(0f, 1f, progress));
            }
            else
            {
                GazePoint = restingGaze;
            }
        }

        float duration = targetWeight > AttentionWeight
            ? Mathf.Max(0.01f, attentionEaseIn)
            : Mathf.Max(0.01f, returnDuration);
        AttentionWeight = Mathf.MoveTowards(AttentionWeight, targetWeight, dt / duration);
    }

    private void AdvanceRoomPath()
    {
        float distancePixels = Vector2.Distance(lastPos, nextPos) / GamePixel;
        float denominator = Mathf.Lerp(40f + pathProgression * 80f, distancePixels / 5f, 0.5f);
        pathProgression = Mathf.Min(1f, pathProgression + 1f / Mathf.Max(1f, denominator));

        // The source Custom.Bezier signature is (start, control1, end, control2),
        // while this helper takes the conventional (p0, p1, p2, p3) order.
        currentGetTo = CubicBezier(lastPos, ClampToRoom(lastPos + lastPosHandle),
            ClampToRoom(nextPos + nextPosHandle), nextPos, pathProgression);
        currentGetTo = ClampToRoom(currentGetTo);
    }

    private bool TryApproach(Vector2 cursorPoint)
    {
        Vector2 fromCursor = (Vector2)transform.position - cursorPoint;
        if (fromCursor.magnitude <= InvestigateRadius + MinimumApproachPixels * GamePixel)
            return false;

        // Use the source's 150-pixel observation point once per encounter.
        // Look for a point off to the side, with a radial point as the edge fallback.
        Vector2 radial = fromCursor.normalized * InvestigateRadius;
        Vector2 side = cursorPoint + Rotate(radial, 18f);
        if (!IsInsideRoomInset(side))
            side = cursorPoint + Rotate(radial, -18f);
        if (!IsInsideRoomInset(side))
            side = cursorPoint + radial;
        if (!IsInsideRoomInset(side))
            return false;

        SetNewDestination(side, cursorPoint - side);
        return true;
    }

    private bool TryRetreat(Vector2 cursorPoint)
    {
        Vector2 away = (Vector2)head.position - cursorPoint;
        if (away.sqrMagnitude < 0.0001f)
        {
            GetRoomBounds(out Vector2 min, out Vector2 max);
            away = transform.position.x < (min.x + max.x) * 0.5f ? Vector2.right : Vector2.left;
        }
        away.Normalize();

        Vector2 position = transform.position;
        Vector2 step = away * (RetreatStepPixels * GamePixel);
        Vector2 destination = ClampToRoom(position + step);
        if (Vector2.Dot(destination - position, away) < 0.5f * step.magnitude)
        {
            Vector2 left = ClampToRoom(position + Rotate(step, 45f));
            Vector2 right = ClampToRoom(position + Rotate(step, -45f));
            destination = Vector2.Dot(left - position, away) >= Vector2.Dot(right - position, away) ? left : right;
        }
        if (Vector2.Dot(destination - position, away) < MinimumApproachPixels * GamePixel)
            return false;

        SetNewDestination(destination, destination - position);
        return true;
    }

    private void UpdateRestingMovement()
    {
        if (Mode == BehaviorMode.Meditate)
        {
            pearlObservationAngle = 0f;
            Vector2 destination = MeditationPosition();
            if (nextPos != destination)
                SetNewDestination(destination);
            if (remixMeditation && Random.value < 0.001f)
                Mode = RestingMode = BehaviorMode.Idle;
            return;
        }

        if (Mode != BehaviorMode.Idle || roomPearls == null || pausingForCursor || resumeAmbientTimer > 0f)
            return;

        pearlObservationAngle = Mathf.Repeat(pearlObservationAngle + 1f, 360f);
        if (observedPearl == null)
            observedPearl = roomPearls.PickMarble();
        if (!roomPearls.CanObserve(observedPearl))
        {
            observedPearl = null;
            return;
        }

        Vector2 pearlPosition = observedPearl.Position;
        Vector2 direction = SSRoomPearls.Direction(pearlObservationAngle);
        Vector2 destinationNearPearl = pearlPosition - direction * (50f * GamePixel);
        if (Vector2.Distance(nextPos, pearlPosition) < 100f * GamePixel)
        {
            nextPos = ClampToRoom(destinationNearPearl);
        }
        else
            SetNewDestination(destinationNearPearl, sourceArrivalDirection: direction);

        if (pathProgression >= 1f && Random.value < 0.005f)
            observedPearl = null;
    }

    private void ReturnToRestingMode()
    {
        returningFromPoint = GazePoint;
        attentionReturnTimer = returnDuration;
        Mode = RestingMode;
        if (Mode == BehaviorMode.Meditate && targetCamera != null)
        {
            Vector2 destination = MeditationPosition();
            if (nextPos != destination)
                SetNewDestination(destination);
        }
    }

    private Vector2 MeditationPosition()
    {
        return ClampToRoom(RoomToWorld(new Vector2(490f, 350f))); // MiddleOfTile(24, 17).
    }

    internal Vector2 RoomToWorld(Vector2 roomPoint)
    {
        Vector2 viewport = roomPoint / RoomSizePixels;
        float depth = Mathf.Abs(transform.position.z - targetCamera.transform.position.z);
        return targetCamera.ViewportToWorldPoint(new Vector3(viewport.x, viewport.y, depth));
    }

    internal Vector2 WorldToRoom(Vector2 worldPoint) =>
        (Vector2)targetCamera.WorldToViewportPoint(worldPoint) * RoomSizePixels;

    private bool IsInsideRoomInset(Vector2 position)
    {
        GetRoomBounds(out Vector2 min, out Vector2 max);
        return position.x >= min.x && position.x <= max.x && position.y >= min.y && position.y <= max.y;
    }

    private Vector2 ClampToRoom(Vector2 position)
    {
        GetRoomBounds(out Vector2 min, out Vector2 max);
        return new Vector2(Mathf.Clamp(position.x, min.x, max.x), Mathf.Clamp(position.y, min.y, max.y));
    }

    private Vector2 ClampToRoom(Vector3 position) => ClampToRoom((Vector2)position);

    private void GetRoomBounds(out Vector2 min, out Vector2 max)
    {
        float z = Mathf.Abs(transform.position.z - targetCamera.transform.position.z);
        Vector3 bottomLeft = targetCamera.ViewportToWorldPoint(new Vector3(0f, 0f, z));
        Vector3 topRight = targetCamera.ViewportToWorldPoint(new Vector3(1f, 1f, z));
        float inset = Mathf.Max(0f, viewportInset);
        min = new Vector2(bottomLeft.x + inset, bottomLeft.y + inset);
        max = new Vector2(topRight.x - inset, topRight.y - inset);
        if (max.x < min.x)
            min.x = max.x = (bottomLeft.x + topRight.x) * 0.5f;
        if (max.y < min.y)
            min.y = max.y = (bottomLeft.y + topRight.y) * 0.5f;
    }

    private Vector2 GetCursorWorldPoint()
    {
        Vector3 screen = Input.mousePosition;
        screen.z = Mathf.Abs(transform.position.z - targetCamera.transform.position.z);
        Vector3 world = targetCamera.ScreenToWorldPoint(screen);
        return new Vector2(world.x, world.y);
    }

    private void SetNewDestination(Vector2 destination, Vector2? arrivalDirection = null,
        Vector2? sourceArrivalDirection = null)
    {
        lastPos = currentGetTo;
        nextPos = ClampToRoom(destination);
        float distance = Vector2.Distance(lastPos, nextPos);
        Vector2 departure = Random.insideUnitCircle.normalized;
        Vector2 arrival = sourceArrivalDirection ?? Vector2.up;
        if (arrivalDirection.HasValue)
        {
            Vector2 forward = (nextPos - lastPos).normalized;
            departure = Rotate(forward, Random.Range(-12f, 12f));
            // Keep both handles facing forward on short mouse gestures.
            arrival = Vector2.Dot(arrivalDirection.Value.normalized, forward) >= 0.8f
                ? arrivalDirection.Value.normalized
                : forward;
        }
        float departureLength = Random.Range(SourceDestinationHandleMin, SourceDestinationHandleMax);
        float arrivalLength = Random.Range(SourceDestinationHandleMin, SourceDestinationHandleMax);
        if (arrivalDirection.HasValue)
            arrivalLength = Mathf.Min(arrivalLength, 0.95f - departureLength);
        lastPosHandle = departure * (departureLength * distance);
        nextPosHandle = -arrival * (arrivalLength * distance);
        settledDuration = 0f;
        pathProgression = 0f;
    }

    private static Vector2 Rotate(Vector2 vector, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cosine = Mathf.Cos(radians);
        float sine = Mathf.Sin(radians);
        return new Vector2(vector.x * cosine - vector.y * sine, vector.x * sine + vector.y * cosine);
    }

    private static Vector2 CubicBezier(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        float u = 1f - t;
        return u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
    }
}
