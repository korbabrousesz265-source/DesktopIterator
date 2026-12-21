using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Runs after pearl input, before the brain advances its current path.
[DefaultExecutionOrder(-105)]
public sealed class AmbientActivity : MonoBehaviour
{
    internal enum Activity { Observe, Wall, Inspect, Project, Menu, Neurons, Discharge }
    private const string Prefix = "Ambient.";
    private static readonly string[] Options = { "On", "Wall", "Menu", "Inspect", "Project", "Icons", "Sound", "Neurons", "Discharge" };
    private static readonly string[] Rates = { "低", "标准", "高" };
    private static readonly float[] Multipliers = { 2f, 1f, 0.5f };
    private static readonly Vector2[][] Points =
    {
        new[] { new Vector2(-0.16f, 0.14f), new Vector2(0.18f, -0.11f), Vector2.zero },
        new[] { new Vector2(-0.13f, -0.18f), new Vector2(0.15f, 0.16f), new Vector2(0.07f, -0.18f) },
        new[] { Vector2.zero, new Vector2(0.18f, 0.12f), new Vector2(-0.15f, -0.14f) }
    };
    private readonly bool[] options = new bool[Options.Length];
    private readonly List<IteratorPearl> selected = new List<IteratorPearl>(3);
    private readonly Dictionary<string, int> views = new Dictionary<string, int>();
    private readonly Dictionary<int, int> playbackVisits = new Dictionary<int, int>();
    private SSOraclePetBrain brain;
    private SSRoomPearls room;
    private PuppetAnimator pose;
    private ShowMediaSettings media;
    private AmbientPearlDisplay display;
    private AmbientNeuronSwarm neuronSwarm;
    private PearlDischarge discharge;
    private readonly Vector2[] dischargePositions = new Vector2[AmbientNeuronSwarm.Count];
    private Activity activity;
    private int rate;
    private float nextDraw;
    private float quietSince;
    private string lastGateReason;
    private Vector3 lastPointerScreen;
    private Vector2 lastPointerWorld;
    private bool hasPointerSample;
    private float elapsed;
    private float duration;
    private float thoughtStart;
    private float thoughtEnd;
    private float glance;
    private float pointerDwell;
    private float scanAt;
    private float scale;
    private float imageStarted;
    private float movementAt;
    private float releaseAt;
    private float projectionAt;
    private int hand;
    private int imageIndex;
    private int imageCount;
    private int firstImage;
    private int page;
    private int focusIndex;
    private int lastFrame;
    private Vector2 wallCenter;
    private Vector2 wallTarget;
    private Vector2 imageFocus;
    private bool holding;
    internal bool Orbiting => Active && orbit && elapsed >= 0.65f && elapsed < releaseAt;
    private bool orbit;
    private bool swapped;
    private bool processing;
    private bool continueToProjection;
    private bool returnToFirst;
    private string previousContent;
    private IteratorPearl takenPearl;
    private float followUntil;
    private Activity? forced;
    private bool previewTag;
    private int previewPearl;
    internal bool Active { get; private set; }
    internal string CurrentActivity => Active
        ? (orbit ? (activity == Activity.Neurons ? "NeuronDischarge" : "PearlDischarge") : activity.ToString())
        : "None";
    internal IteratorPearl CurrentPearl => selected.Count == 0 ? null : selected[0];
    internal float LastDraw { get; private set; } = -1f;
    internal Vector2 Focus { get; private set; }
    internal bool Thinking => Active && glance <= 0 && elapsed >= thoughtStart && elapsed < thoughtEnd;
    internal string RateLabel => Rates[rate];
    internal bool Enabled(int index) => options[index];
    internal bool FollowingTaken => takenPearl != null && Time.unscaledTime < followUntil;
    internal Vector2 TakenPosition => takenPearl.Position;

    private void Awake()
    {
        brain = GetComponent<SSOraclePetBrain>();
        room = GetComponent<SSRoomPearls>();
        media = GetComponent<ShowMediaSettings>();
        pose = GetComponent<PuppetAnimator>();
        for (int i = 0; i < Options.Length; i++)
            options[i] = PlayerPrefs.GetInt(Prefix + Options[i], i == 6 ? 0 : 1) != 0;
        rate = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Rate", 1), 0, 2);
        quietSince = Time.unscaledTime;
    }

    internal void Toggle(int index)
    {
        options[index] = !options[index];
        PlayerPrefs.SetInt(Prefix + Options[index], options[index] ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal void CycleRate()
    {
        rate = (rate + 1) % Rates.Length;
        PlayerPrefs.SetInt(Prefix + "Rate", rate);
        PlayerPrefs.Save();
    }

    private bool IsQuiet()
    {
        return Time.unscaledTime - quietSince >= 10f;
    }

    private void TrackLocalPointerInput()
    {
        Vector3 screen = Input.mousePosition;
        Vector2 world = brain.CursorWorldPoint;
        bool moved = hasPointerSample && (screen - lastPointerScreen).sqrMagnitude >= 9f;
        bool pressed = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
        bool nearNow = brain.ReactToPointer && Vector2.Distance(world, brain.head.position) <= brain.trackedRadius;
        bool nearPrevious = hasPointerSample && brain.ReactToPointer &&
                            Vector2.Distance(lastPointerWorld, brain.head.position) <= brain.trackedRadius;
        if ((nearNow || nearPrevious) && (moved || pressed))
            quietSince = Time.unscaledTime;
        lastPointerScreen = screen;
        lastPointerWorld = world;
        hasPointerSample = true;
    }

    private void LogGate(string reason)
    {
        if (reason == lastGateReason) return;
        lastGateReason = reason;
        Debug.Log($"Ambient gate={reason}, mode={(brain != null ? brain.Mode.ToString() : "missing")}, localQuiet={Time.unscaledTime - quietSince:F1}s");
    }

    internal void Preview(Activity requested, bool tag, int number, bool sound)
    {
        forced = requested;
        previewTag = tag;
        previewPearl = number;
        if (sound) options[6] = true;
    }

    private void Update()
    {
        if (room == null || media == null || brain == null || pose == null || brain.targetCamera == null)
        {
            LogGate("missing-reference");
            return;
        }
        if (!room.HasPearls)
        {
            LogGate("room-has-no-pearls");
            return;
        }
        bool blocked = brain.IsBeingDragged || room.OwnsPress || media.Occupied ||
            (room.Study != null && (room.Study.Active || room.Study.ReminderVisible));
        if (blocked)
        {
            quietSince = Time.unscaledTime;
            string reason = brain.IsBeingDragged ? "drag" : room.OwnsPress ? "pearl-press" : media.Occupied ? "media-ui" :
                room.Study.Active ? "study" : "study-reminder";
            LogGate(reason);
            if (Active) Interrupt();
            return;
        }
        if (!options[0] && !forced.HasValue && !Active)
        {
            quietSince = Time.unscaledTime;
            LogGate("autonomous-activities-disabled");
            return;
        }
        TrackLocalPointerInput();
        if (!Active)
        {
            if (brain.Mode != SSOraclePetBrain.BehaviorMode.Idle && brain.Mode != SSOraclePetBrain.BehaviorMode.Meditate)
            {
                LogGate($"resting-mode-{brain.Mode}");
                return;
            }
            if (Time.unscaledTime < nextDraw)
            {
                LogGate("cooldown");
                return;
            }
            if (!forced.HasValue && !IsQuiet())
            {
                LogGate("local-input-wait");
                return;
            }
            Activity choice = forced ?? Choose();
            LastDraw = Time.unscaledTime;
            bool preview = forced.HasValue;
            forced = null;
            Debug.Log($"Ambient draw mode={brain.Mode}, choice={choice}, neuronEnabled={options[7]}, pearlDischargeEnabled={options[8]}");
            if (choice == Activity.Observe || !Begin(choice, preview))
            {
                if (choice != Activity.Observe)
                    Debug.Log($"Ambient rejected activity={choice}, reason=begin-failed");
                Schedule(false);
                return;
            }
            LogGate("activity-active");
        }

        float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
        bool near = brain.ReactToPointer && Vector2.Distance(brain.CursorWorldPoint, brain.head.position) < 0.85f;
        if (near && pointerDwell == 0) glance = 0.28f;
        pointerDwell = near ? pointerDwell + dt : 0f;
        if (pointerDwell > 0.5f && pointerDwell < 1.6f) glance = 0.12f;
        glance = Mathf.Max(0f, glance - dt);
        if (glance == 0 || orbit || activity == Activity.Project && processing) elapsed += dt;
        if (elapsed >= duration)
        {
            Finish(null, false, "duration");
            return;
        }
        if (activity == Activity.Wall || activity == Activity.Menu)
            WatchWall(dt);
        else
            Examine();
        if (glance > 0) Focus = brain.CursorWorldPoint;
    }

    private Activity Choose()
    {
        int wall = options[1] ? 20 : 0;
        int inspect = options[3] ? 15 : 0;
        int project = options[4] && (options[5] || PearlProgram.Available) ? 15 : 0;
        int menu = options[2] ? 5 : 0;
        int neurons = options[7] ? 12 : 0;
        int discharge = options[8] ? 12 : 0;
        int total = wall + inspect + project + menu + neurons + discharge;
        if (total <= 0) return Activity.Observe;
        int value = Random.Range(0, total);
        if (value < wall) return Activity.Wall;
        value -= wall;
        if (value < inspect) return Activity.Inspect;
        value -= inspect;
        if (value < project) return Activity.Project;
        value -= project;
        if (value < menu) return Activity.Menu;
        value -= menu;
        if (value < neurons) return Activity.Neurons;
        return Activity.Discharge;
    }

    private bool Begin(Activity choice, bool preview)
    {
        activity = choice;
        orbit = false;
        elapsed = glance = pointerDwell = imageStarted = 0;
        thoughtStart = thoughtEnd = float.PositiveInfinity;
        processing = swapped = false;
        selected.Clear();
        if (choice == Activity.Wall || choice == Activity.Menu)
        {
            if (choice == Activity.Wall && !media.Slides.IsReady)
            {
                Debug.Log("Ambient rejected activity=Wall, reason=slides-not-ready");
                return false;
            }
            duration = choice == Activity.Menu ? Random.Range(8f, 20f) : Random.Range(15f, 40f);
            scale = Random.Range(0.70f, 0.85f);
            imageCount = preview && choice == Activity.Menu ? 1 : Random.Range(1, 4);
            firstImage = Random.Range(0, 3);
            if (previousContent == "wall:" + firstImage) firstImage = (firstImage + 1) % 3;
            previousContent = "wall:" + firstImage;
            returnToFirst = imageCount == 3 && Random.value < 0.25f;
            page = preview ? 2 : Random.Range(0, 4);
            imageIndex = focusIndex = lastFrame = -1;
            wallCenter = wallTarget = media.ViewingCenter();
            scanAt = 0;
            movementAt = Random.Range(1.1f, 2.4f);
            if (choice == Activity.Menu) media.BeginBrowse();
            if (preview || Random.value < 0.82f)
            {
                thoughtStart = Mathf.Min(duration * 0.4f, Random.Range(3f, 7f));
                thoughtEnd = Mathf.Min(duration - 1, thoughtStart + Random.Range(2f, 5f));
            }
        }
        else if (choice == Activity.Neurons)
        {
            neuronSwarm ??= new AmbientNeuronSwarm(transform, room, brain);
            neuronSwarm.Begin(transform.position);
            orbit = true;
            duration = Random.Range(12f, 20f);
            discharge ??= new PearlDischarge(room);
            discharge.Begin(AmbientNeuronSwarm.Count, preview, "Neuron");
            thoughtStart = 0f;
            thoughtEnd = duration - 0.6f;
            releaseAt = duration - 0.6f;
        }
        else
        {
            bool project = choice == Activity.Project;
            IteratorPearl pearl = PickPearl(project, preview);
            if (pearl == null)
            {
                Debug.Log($"Ambient rejected activity={choice}, reason=no-eligible-pearl");
                return false;
            }
            selected.Add(pearl);
            hand = pearl.Position.x < brain.head.position.x ? 0 : 1;
            holding = Random.value < 0.6f;
            orbit = !project && (choice == Activity.Discharge || preview && previewTag);
            if (orbit) holding = false;
            if (orbit || !project && Random.value < 0.13f)
            {
                int count = orbit ? 5 : Random.Range(2, 4);
                for (int i = 1; i < count; i++)
                {
                    IteratorPearl extra = PickPearl(false, false);
                    if (extra != null) selected.Add(extra);
                }
                holding = false;
            }
            duration = project ? Random.Range(12f, 35f) : Random.Range(8f, 20f);
            if (orbit)
            {
                discharge ??= new PearlDischarge(room);
                discharge.Begin(selected.Count, preview, "Pearl");
                thoughtStart = 0f;
                duration = Random.Range(12f, 20f);
                thoughtEnd = duration - 0.6f;
            }
            continueToProjection = !project && !orbit && selected.Count == 1 && options[4] &&
                CanProject(pearl) && Random.value < 0.3f;
            projectionAt = float.PositiveInfinity;
            if (project)
            {
                if (!LoadProjection(pearl))
                {
                    selected.Clear();
                    Debug.Log($"Ambient rejected activity={choice}, reason=projection-load-failed, pearl={pearl.Number}");
                    return false;
                }
            }
            releaseAt = duration - 0.6f;
        }
        brain.StartViewing();
        Active = true;
        Debug.Log($"Ambient started activity={CurrentActivity}, mode={brain.Mode}, duration={duration:F1}s, pearls={selected.Count}");
        if (preview) Debug.Log($"Ambient preview {choice}, pearl {(selected.Count > 0 ? selected[0].Number : 0)}");
        return true;
    }

    private bool CanProject(IteratorPearl pearl) => pearl.Number <= 20 ? PearlProgram.Exists(pearl.Number) : options[5];

    private bool LoadProjection(IteratorPearl pearl)
    {
        display ??= new AmbientPearlDisplay(transform);
        playbackVisits.TryGetValue(pearl.Number, out int visit);
        string title = pearl.Number <= 20 ? PearlProgram.TitleFor(pearl.Number, visit) : null;
        if (!display.Load(pearl.Number, title, options[6], out string key)) return false;
        if (pearl.Number <= 20) playbackVisits[pearl.Number] = visit + 1;
        views.TryGetValue(key, out int count);
        views[key] = count + 1;
        float interest = count == 0 ? 3f : -2f * count;
        if (key == previousContent) interest -= 3f;
        previousContent = key;
        duration = Mathf.Clamp(duration + interest, 12f, 35f);
        return true;
    }

    private IteratorPearl PickPearl(bool project, bool preview)
    {
        bool Eligible(IteratorPearl p)
        {
            if (p == null || p.Number <= 8 || p.Held || selected.Contains(p)) return false;
            if (preview && previewPearl > 0)
                return p.Number == previewPearl && (!project || CanProject(p));
            if (!project) return true;
            return CanProject(p) && (!preview || p.Number > 20);
        }
        if (Eligible(brain.ObservedPearl) && Random.value < 0.7f) return brain.ObservedPearl;
        IteratorPearl chosen = null;
        int candidates = 0;
        for (int i = 8; i < room.Count; i++)
        {
            IteratorPearl p = room.RoomPearl(i);
            if (Eligible(p) && Random.Range(0, ++candidates) == 0) chosen = p;
        }
        return chosen;
    }

    private void WatchWall(float dt)
    {
        int index = Mathf.Min(imageCount - 1, (int)(elapsed * imageCount / duration));
        if (index != imageIndex && !Thinking)
        {
            imageIndex = index;
            imageStarted = elapsed;
            scanAt = 0;
            lastFrame = -1;
        }
        int group = returnToFirst && imageIndex == 2 ? firstImage : (firstImage + imageIndex) % 3;
        if (elapsed >= scanAt && !Thinking)
        {
            focusIndex = (focusIndex + 1) % 3;
            imageFocus = Points[group][focusIndex];
            wallTarget = media.ViewingCenter() - imageFocus * 95f;
            scanAt = elapsed + Random.Range(2f, 4.5f);
        }
        if (elapsed > movementAt && !Thinking)
        {
            Vector2 direction = (brain.RoomToWorld(wallCenter) - (Vector2)transform.position).normalized;
            brain.AdjustViewingPosition((Vector2)transform.position + direction * Random.Range(0.12f, 0.27f));
            movementAt = float.PositiveInfinity;
        }
        if (activity == Activity.Menu)
        {
            Focus = media.Browse((page + imageIndex) % 4, imageFocus * new Vector2(240f, 165f));
            return;
        }
        wallCenter = Vector2.Lerp(wallCenter, wallTarget, 1f - Mathf.Exp(-4.21f * dt));
        int tick = (int)((elapsed - imageStarted) * 40f);
        int frame = group == 2 ? tick / 15 : 0;
        float opacity = Mathf.Clamp01(Mathf.Min((elapsed - 0.4f) / 0.35f, (duration - elapsed) / 0.4f));
        Focus = media.Slides.ViewImage(group, tick, wallCenter, imageFocus, opacity, scale,
            options[6] && opacity > 0 && frame != lastFrame);
        if (opacity > 0) lastFrame = frame;
    }

    private void Examine()
    {
        if (orbit)
        {
            Focus = (Vector2)transform.position + Vector2.down * (40 * brain.GamePixel);
            return;
        }
        IteratorPearl pearl = selected[0];
        Vector2 center = InspectionPoint();
        Focus = selected[(int)(elapsed / 2.5f) % selected.Count].Position;
        if (!processing && elapsed > 0.85f && Vector2.Distance(pearl.Position, center) < 0.24f)
        {
            processing = true;
            projectionAt = elapsed;
            duration = Mathf.Max(duration, elapsed + 4f);
            releaseAt = duration - 0.6f;
        }
        if (selected.Count > 1 && !swapped && elapsed > duration * 0.5f)
        {
            selected.Reverse();
            swapped = true;
        }
        if (continueToProjection && processing && elapsed >= projectionAt + 2f)
        {
            continueToProjection = false;
            if (LoadProjection(pearl))
            {
                activity = Activity.Project;
                projectionAt = elapsed;
                duration += elapsed;
                releaseAt = duration - 0.6f;
            }
        }
        if (activity == Activity.Project && processing)
        {
            if (display.ProgramDuration > 0)
            {
                releaseAt = projectionAt + display.ProgramDuration;
                duration = releaseAt + 0.6f;
            }
            Focus = display.Draw(brain.targetCamera, pearl, brain.head.position,
                elapsed - projectionAt, releaseAt - elapsed);
        }
    }

    private Vector2 InspectionPoint()
    {
        float sign = hand == 0 ? -1 : 1;
        if (holding)
        {
            Transform palm = hand == 0 ? pose.HandLeft : pose.HandRight;
            if (palm != null) return (Vector2)palm.position + Vector2.up * (brain.GamePixel * 6f);
        }
        Vector2 center = (Vector2)brain.head.position + new Vector2(sign * 0.46f, 0.04f + Mathf.Sin(elapsed * 2) * 0.032f);
        Vector2 min = brain.RoomToWorld(Vector2.zero) + Vector2.one * 0.14f;
        Vector2 max = brain.RoomToWorld(brain.RoomSizePixels) - Vector2.one * 0.14f;
        return Vector2.Min(max, Vector2.Max(min, center));
    }

    internal bool TryHandTarget(int side, out Vector2 target)
    {
        target = default;
        if (!Active || orbit) return false;
        if (Thinking && selected.Count == 0 && side == 1)
        {
            target = (Vector2)brain.head.position + new Vector2(0.035f, -0.065f);
            return true;
        }
        if (selected.Count == 0 || side != hand || elapsed < 0.4f || elapsed >= releaseAt) return false;
        target = (Vector2)pose.body.position + new Vector2(side == 0 ? -0.13f : 0.13f, 0.085f);
        return true;
    }

    internal void TickOrbit()
    {
        if (!Active || !orbit || elapsed < 0.65f) return;
        if (activity == Activity.Neurons)
        {
            neuronSwarm.Step(transform.position, Orbiting, discharge);
            for (int i = 0; i < AmbientNeuronSwarm.Count; i++)
                dischargePositions[i] = neuronSwarm.Position(i);
        }
        else
        {
            for (int i = 0; i < selected.Count; i++)
                dischargePositions[i] = selected[i].Position;
        }
        discharge.Step(dischargePositions, Orbiting);
    }

    internal bool TryPearlTarget(IteratorPearl pearl, out Vector2 target)
    {
        target = default;
        if (!Active || elapsed < 0.65f || elapsed >= releaseAt) return false;
        int index = selected.IndexOf(pearl);
        if (index < 0) return false;
        if (orbit)
        {
            target = discharge.Target(index, transform.position);
            return true;
        }
        target = InspectionPoint();
        if (selected.Count > 1)
            target += new Vector2((index - (selected.Count - 1) * 0.5f) * 0.24f, index % 2 * 0.17f);
        return true;
    }

    internal bool TryGrab(Vector2 point, out IteratorPearl pearl)
    {
        pearl = null;
        if (!Active) return false;
        float nearest = brain.GamePixel * 12f;
        foreach (IteratorPearl item in selected)
        {
            float distance = Vector2.Distance(point, item.transform.position);
            if (distance >= nearest) continue;
            nearest = distance;
            pearl = item;
        }
        return pearl != null;
    }

    internal void Interrupt(IteratorPearl taken = null, bool escape = false)
    {
        quietSince = Time.unscaledTime;
        if (Active) Finish(taken, escape, taken != null ? "pearl-taken" : escape ? "escape" : "interaction");
    }

    private void Finish(IteratorPearl taken, bool escape, string reason)
    {
        string finishedActivity = CurrentActivity;
        Active = false;
        if (activity == Activity.Wall) media.Slides.EndViewing();
        if (activity == Activity.Menu) media.EndBrowse();
        neuronSwarm?.Hide();
        display?.Close();
        discharge?.Hide();
        takenPearl = selected.Contains(taken) ? taken : null;
        followUntil = Time.unscaledTime + 1.2f;
        selected.Clear();
        brain.FinishViewing(takenPearl);
        Debug.Log($"Ambient finished activity={finishedActivity}, reason={reason}, elapsed={elapsed:F1}s");
        Schedule(escape);
    }

    private void Schedule(bool escape)
    {
        float delay = Random.Range(8f, 12f) * Multipliers[rate] * (escape ? 2f : 1f);
        nextDraw = Time.unscaledTime + delay;
        Debug.Log($"Ambient scheduled nextDrawIn={delay:F1}s, rate={Rates[rate]}, escape={escape}");
    }

    private void OnDisable()
    {
        if (Active && brain != null && media != null) Interrupt();
    }

    private void OnDestroy()
    {
        display?.Dispose();
        discharge?.Dispose();
        neuronSwarm?.Dispose();
    }
}
