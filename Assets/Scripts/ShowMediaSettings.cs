using UnityEngine;
using UnityEngine.EventSystems;

[DefaultExecutionOrder(-120)]
[RequireComponent(typeof(SSOraclePetBrain), typeof(Collider2D))]
public sealed class ShowMediaSettings : MonoBehaviour
{
    private const string Preference = "ShowMedia.";
    private const float Step = 1f / 40f;
    private const float EdgeMargin = 24f;
    // Inside the side pillars and the floor/ceiling in the SS_AI depth map.
    private static readonly Rect Receiver = Rect.MinMaxRect(0.255f, 0.17f, 0.775f, 0.815f);

    private SSOraclePetBrain brain;
    private SSRoomPearls pearls;
    private Collider2D puppet;
    private OracleArm arm;
    private OracleUmbilical cable;
    private OracleHaloGraphics halo;
    private TransparentWindow window;
    private Camera view;
    private ShowMediaSettingsView panel;
    private NativeShowMedia slides;
    private EventSystem eventSystem;
    private GameObject ownedEventSystem;
    private bool open;
    private bool browsing;
    private Vector2 browseCenter;
    internal AmbientActivity Activities => brain.Ambient;
    internal bool Occupied => open || (slides != null && slides.IsPlaying);
    private bool preferencesChanged;
    private int viewportWidth;
    private int viewportHeight;
    private Vector2 targetPosition;
    private Vector2 position;
    private Vector2 lastPosition;
    private float alpha;
    private float lastAlpha;
    private float accumulator;

    internal int Placement { get; private set; }
    internal bool HaloVisible { get; private set; }
    internal bool Pulses { get; private set; }
    internal bool AlwaysOnTop { get; private set; }
    internal bool PointerReaction => brain.ReactToPointer;
    internal bool ResumeMeditation => brain.ResumeAfterMeditation;

    private void Start()
    {
        brain = GetComponent<SSOraclePetBrain>();
        puppet = GetComponent<Collider2D>();
        pearls = GetComponent<SSRoomPearls>();
        arm = FindAnyObjectByType<OracleArm>();
        cable = FindAnyObjectByType<OracleUmbilical>();
        halo = GetComponentInChildren<OracleHaloGraphics>();
        window = FindAnyObjectByType<TransparentWindow>();
        view = brain.targetCamera;
        if (view == null)
        {
            enabled = false;
            return;
        }

        if (pearls != null)
            pearls.MediaSettings = this;
        Placement = Mathf.Clamp(PlayerPrefs.GetInt(Preference + "Placement"), 0, 2);
        HaloVisible = PlayerPrefs.GetInt(Preference + "Halo", 1) != 0;
        Pulses = PlayerPrefs.GetInt(Preference + "Pulses", 1) != 0;
        AlwaysOnTop = PlayerPrefs.GetInt(Preference + "Topmost", 1) != 0;
        if (halo != null)
        {
            halo.ShowHalo = HaloVisible;
            halo.ShowPulses = Pulses;
        }
        if (window != null)
            window.SetAlwaysOnTop(AlwaysOnTop);
        brain.SetPointerReaction(PlayerPrefs.GetInt(Preference + "Pointer", 1) != 0);
        brain.ResumeAfterMeditation = PlayerPrefs.GetInt(Preference + "Meditation",
            brain.ResumeAfterMeditation ? 1 : 0) != 0;
    }

    public bool ContainsPointer(Vector2 screenPoint) => open && panel != null && panel.ContainsPointer(screenPoint);

    internal NativeShowMedia Slides => slides ??= new NativeShowMedia(brain, pearls, arm, cable, halo);

    internal Vector2 ViewingCenter()
    {
        Vector2 body = brain.WorldToRoom(brain.head.position);
        Vector2 size = brain.RoomSizePixels;
        Vector2 left = size * new Vector2(0.39f, 0.50f);
        Vector2 right = size * new Vector2(0.64f, 0.50f);
        Vector2 half = size * new Vector2(0.14f, 0.21f);
        Vector2 cursor = brain.WorldToRoom(brain.CursorWorldPoint);
        return Score(left, half, cursor, body) < Score(right, half, cursor, body) ? left : right;
    }

    internal void BeginBrowse()
    {
        panel ??= new ShowMediaSettingsView(this, view, brain.RoomSizePixels);
        browsing = true;
        PlacePanel();
        browseCenter = position = lastPosition = targetPosition;
        alpha = lastAlpha = accumulator = 0f;
        MovePanel(position);
        panel.Show();
    }

    internal Vector2 Browse(int page, Vector2 focus)
    {
        panel.ShowPage(page);
        targetPosition = ClampCenter(browseCenter - focus * 0.4f);
        return brain.RoomToWorld(position + focus);
    }

    internal void EndBrowse()
    {
        if (!browsing) return;
        browsing = false;
        panel.Hide();
    }

    private void Update()
    {
        bool studying = pearls != null && pearls.Study != null && pearls.Study.Active;
        if (!studying && Input.GetMouseButtonDown(1) && !brain.IsBeingDragged &&
            (pearls == null || pearls.Study == null || !pearls.Study.ContainsPointer(Input.mousePosition)) &&
            !Input.GetMouseButton(0) && ContainsPuppet(Input.mousePosition))
        {
            bool takeOver = browsing;
            int page = takeOver ? panel.CurrentPage : 0;
            Activities.Interrupt();
            if (Occupied)
                Close();
            else
            {
                Open();
                if (takeOver)
                    panel.ShowPage(page);
            }
        }
        else if (!studying && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }

        slides?.Update();
        if (panel == null || !panel.IsVisible)
            return;
        if (viewportWidth != view.pixelWidth || viewportHeight != view.pixelHeight)
        {
            PlacePanel();
            position = lastPosition = targetPosition;
        }

        accumulator += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        while (accumulator >= Step)
        {
            accumulator -= Step;
            lastAlpha = alpha;
            lastPosition = position;
            alpha = Mathf.MoveTowards(alpha, open || browsing ? 1f : 0f, 0.125f);
            // ShowMedia first interpolates toward the selected room point, then
            // adds a fixed step. The controls lock to that point once visible.
            position = Vector2.MoveTowards(Vector2.Lerp(position, targetPosition, 0.1f),
                targetPosition, 10f);
        }

        float interpolation = accumulator / Step;
        Vector2 shownPosition = Vector2.Lerp(lastPosition, position, interpolation);
        MovePanel(shownPosition);
        panel.SetVisibility(Mathf.Lerp(lastAlpha, alpha, interpolation),
            open && shownPosition == targetPosition);
        if (open)
            brain.LookAtMedia(brain.RoomToWorld(targetPosition));
        else if (!browsing && alpha == 0f && lastAlpha == 0f)
            panel.Hide();
    }

    internal bool ContainsPuppet(Vector2 screenPoint)
    {
        if (view == null)
            return false;

        Vector2 pointer = view.ScreenToWorldPoint(screenPoint);
        Vector2 nearest = puppet.bounds.ClosestPoint(pointer);
        return (pointer - nearest).sqrMagnitude <= 0.05f * 0.05f ||
               Vector2.Distance(pointer, brain.head.position) <= 0.10f;
    }

    private void Open()
    {
        eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            ownedEventSystem = new GameObject("Projection input", typeof(EventSystem),
                typeof(StandaloneInputModule));
            eventSystem = ownedEventSystem.GetComponent<EventSystem>();
        }

        panel ??= new ShowMediaSettingsView(this, view, brain.RoomSizePixels);
        if (!panel.IsVisible)
        {
            PlacePanel();
            position = lastPosition = ClampCenter(Vector2.MoveTowards(targetPosition,
                brain.WorldToRoom(transform.position), 26f));
            alpha = lastAlpha = accumulator = 0f;
            MovePanel(position);
            panel.Show();
        }
        eventSystem.SetSelectedGameObject(panel.FirstControl);
        open = true;
        brain.SetShowMedia(true);
    }

    internal void Close()
    {
        if (brain != null && brain.Ambient != null && Activities.Active)
            Activities.Interrupt(escape: Input.GetKeyDown(KeyCode.Escape));
        slides?.Stop();
        ClosePanel();
    }

    internal void PlayOriginalSlides()
    {
        if (Slides.IsReady)
        {
            ClosePanel();
            slides.Play();
        }
    }

    private void ClosePanel()
    {
        if (!open)
            return;
        open = false;
        if (eventSystem != null)
            eventSystem.SetSelectedGameObject(null);
        if (brain != null)
            brain.SetShowMedia(false);
        SavePreferences();
    }

    private void MovePanel(Vector2 roomPosition)
    {
        Vector2 world = brain.RoomToWorld(roomPosition);
        panel.Rect.position = new Vector3(world.x, world.y, transform.position.z);
    }

    private Vector2 PanelSizeInRoom => panel.Rect.sizeDelta * panel.Rect.localScale.x *
        (brain.RoomSizePixels / (brain.RoomToWorld(brain.RoomSizePixels) - brain.RoomToWorld(Vector2.zero)));

    private Vector2 ClampCenter(Vector2 roomPoint)
    {
        Vector2 size = brain.RoomSizePixels;
        Vector2 half = PanelSizeInRoom * 0.5f;
        Vector2 min = Receiver.min * size + half;
        Vector2 max = Receiver.max * size - half;
        return new Vector2(Mathf.Clamp(roomPoint.x, min.x, max.x), Mathf.Clamp(roomPoint.y, min.y, max.y));
    }

    private float MarginX => Mathf.Min(EdgeMargin, viewportWidth * 0.05f);
    private float MarginY => Mathf.Min(EdgeMargin, viewportHeight * 0.05f);

    private void PlacePanel()
    {
        viewportWidth = Mathf.Max(1, view.pixelWidth);
        viewportHeight = Mathf.Max(1, view.pixelHeight);
        float screenScale = Mathf.Min(viewportHeight / 1080f, 1.55f);
        screenScale = Mathf.Min(screenScale, (viewportWidth * Receiver.width - 2f * MarginX) /
            ShowMediaSettingsView.ImageSize.x, (viewportHeight * Receiver.height - 2f * MarginY) /
            ShowMediaSettingsView.ImageSize.y);
        panel.SetScale(screenScale * (browsing ? 0.78f : 1f) * 2f * view.orthographicSize / viewportHeight);

        Vector2 size = brain.RoomSizePixels;
        Vector2 half = PanelSizeInRoom * 0.5f;
        Vector2 visitor = brain.WorldToRoom(brain.CursorWorldPoint);
        Vector2 body = brain.WorldToRoom(transform.position);
        Vector2 left = ClampCenter(new Vector2(Mathf.Min(body.x - half.x - 45f, size.x * 0.42f), body.y));
        Vector2 right = ClampCenter(new Vector2(Mathf.Max(body.x + half.x + 45f, size.x * 0.58f), body.y));
        Vector2 best = right;
        float bestScore = float.PositiveInfinity;
        Vector2[] candidates = { left, right };
        for (int side = 0; side < candidates.Length; side++)
        {
            if (Placement != 0 && side != Placement - 1)
                continue;
            foreach (float height in new[] { body.y, size.y * 0.33f, size.y * 0.67f })
            {
                Vector2 point = ClampCenter(new Vector2(candidates[side].x, height));
                float score = Score(point, half, visitor, body);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = point;
                }
            }
        }
        targetPosition = best;
        if (browsing)
            browseCenter = best;
    }

    private float Score(Vector2 point, Vector2 half, Vector2 visitor, Vector2 body)
    {
        Rect bounds = new Rect(point - half, half * 2f);
        float score = Mathf.Abs(Vector2.Distance(point, visitor) - 250f);
        score -= Vector2.Distance(point, brain.WorldToRoom(brain.Destination)) * 0.5f;
        score += NearPanelCost(body, 72f) * 30f + NearPanelCost(brain.WorldToRoom(brain.head.position), 78f) * 30f;
        score += NearPanelCost(visitor, 15f) * 10f;
        if (arm != null && arm.joints != null)
        {
            for (int i = 0; i < arm.joints.Length; i++)
            {
                score += NearPanelCost(brain.WorldToRoom(arm.joints[i]), 100f) * 10f;
                if (i > 0)
                    score += NearPanelCost(brain.WorldToRoom(Vector3.Lerp(arm.joints[i - 1], arm.joints[i], 0.5f)), 35f) * 6f;
            }
        }
        if (cable != null && cable.trunkPos != null)
            for (int i = 0; i < cable.trunkPos.Length; i += 3)
                score += NearPanelCost(brain.WorldToRoom(cable.trunkPos[i]), 100f);
        return score;

        float NearPanelCost(Vector2 candidate, float clearance)
        {
            Vector2 nearest = new Vector2(Mathf.Clamp(candidate.x, bounds.xMin, bounds.xMax),
                Mathf.Clamp(candidate.y, bounds.yMin, bounds.yMax));
            return Mathf.Max(0f, clearance - Vector2.Distance(candidate, nearest));
        }
    }

    internal void CyclePlacement()
    {
        Placement = (Placement + 1) % 3;
        PlacePanel();
        // An explicit side change moves the entire panel and its controls together.
        lastPosition = position = targetPosition;
        MovePanel(position);
        preferencesChanged = true;
    }

    internal void ToggleHalo()
    {
        HaloVisible = !HaloVisible;
        if (halo != null)
            halo.ShowHalo = HaloVisible;
        preferencesChanged = true;
    }

    internal void TogglePulses()
    {
        Pulses = !Pulses;
        if (halo != null)
            halo.ShowPulses = Pulses;
        preferencesChanged = true;
    }

    internal void ToggleAlwaysOnTop()
    {
        AlwaysOnTop = !AlwaysOnTop;
        if (window != null)
            window.SetAlwaysOnTop(AlwaysOnTop);
        preferencesChanged = true;
    }

    internal void TogglePointerReaction()
    {
        brain.SetPointerReaction(!PointerReaction);
        preferencesChanged = true;
    }

    internal void ToggleMeditation()
    {
        brain.ResumeAfterMeditation = !ResumeMeditation;
        preferencesChanged = true;
    }

    private void SavePreferences()
    {
        if (!preferencesChanged)
            return;
        PlayerPrefs.SetInt(Preference + "Placement", Placement);
        PlayerPrefs.SetInt(Preference + "Halo", HaloVisible ? 1 : 0);
        PlayerPrefs.SetInt(Preference + "Pulses", Pulses ? 1 : 0);
        PlayerPrefs.SetInt(Preference + "Topmost", AlwaysOnTop ? 1 : 0);
        PlayerPrefs.SetInt(Preference + "Pointer", PointerReaction ? 1 : 0);
        PlayerPrefs.SetInt(Preference + "Meditation", ResumeMeditation ? 1 : 0);
        PlayerPrefs.Save();
        preferencesChanged = false;
    }

    private void OnApplicationQuit() => SavePreferences();

    private void OnDisable()
    {
        Close();
        panel?.Hide();
    }

    private void OnDestroy()
    {
        slides?.Dispose();
        panel?.Dispose();
        if (ownedEventSystem != null)
            Destroy(ownedEventSystem);
    }
}
