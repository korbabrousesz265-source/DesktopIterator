using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[DefaultExecutionOrder(110)]
public sealed partial class StudyPearlLearning : MonoBehaviour
{
    private const float HandoffSeconds = 0.27f;
    private const float OpenSeconds = 0.55f;
    private const float CloseSeconds = 0.20f;
    private const int VisiblePearls = 5;
    private static readonly Color PearlColor = new Color32(119, 243, 211, 255);

    private readonly List<(string id, IteratorPearl pearl)> studyPearls = new List<(string, IteratorPearl)>();
    private readonly StudyScheduler scheduler = new StudyScheduler();
    private SSOraclePetBrain brain;
    private SSRoomPearls room;
    private ShowMediaSettings media;
    private PuppetAnimator animator;
    private StudyStore store;
    private StudyProjection view;
    private IteratorPearl held;
    private Vector2 handoffFrom;
    private Vector2 returnTo;
    private float handoff;
    private float projection;
    private float nextReminderCheck;
    private float nextPearlRefresh;
    private float reminderEnds;
    private IteratorPearl reminderPearl;
    private string visibleReminderDay;
    private string preferredCard;
    private bool closing;
    private bool refreshPearls = true;
    private bool reminderAttention;

    internal bool Active => held != null;
    internal bool ReminderVisible => reminderEnds > 0f;
    internal bool ContainsPointer(Vector2 screenPoint) => view != null && view.Contains(screenPoint);

    private void Awake()
    {
        brain = GetComponent<SSOraclePetBrain>();
        room = GetComponent<SSRoomPearls>();
        media = GetComponent<ShowMediaSettings>();
        animator = GetComponent<PuppetAnimator>();
        store = new StudyStore(System.IO.Path.Combine(Application.persistentDataPath, "Study"));
    }

    private StudyProjection View => view ??= new StudyProjection(transform);
    private bool Ready => brain != null && brain.targetCamera != null && animator != null &&
                          animator.HandRight != null && room != null && room.HasPearls;

    internal void UpdateReceivingHint(IteratorPearl pearl, Vector2 pointer)
    {
        if (!Ready || Active || pearl == null || brain.IsBeingDragged)
        {
            view?.ShowTarget(Vector2.zero, false);
            return;
        }
        Vector2 origin = ToScreen(brain.head.position);
        if (Vector2.Distance(origin, ToScreen(pointer)) <= ReceiveRadius * 2f)
            View.ShowTarget(origin, CanReceive(pointer));
        else
            view?.ShowTarget(Vector2.zero, false);
    }

    private float ReceiveRadius => Mathf.Clamp(Screen.height * 0.052f, 30f, 68f);
    private bool CanReceive(Vector2 pointer) =>
        Vector2.Distance(ToScreen(pointer), ToScreen(brain.head.position)) <= ReceiveRadius;

    internal bool TryReceive(IteratorPearl pearl, Vector2 pointer, Vector2 origin)
    {
        if (!Ready || Active || brain.IsBeingDragged || !CanReceive(pointer))
            return false;
        Open(pearl, pointer, origin);
        return true;
    }

    private void Open(IteratorPearl pearl, Vector2 from, Vector2 origin)
    {
        media?.Close();
        HideReminder();
        brain.SetShowMedia(true);
        held = pearl;
        held.PickUp();
        returnTo = origin;
        handoffFrom = from;
        held.HoldAt(from);
        held.Render(1f);
        handoff = projection = 0f;
        closing = false;
        preferredCard = studyPearls.Find(item => item.pearl == pearl).id;
        View.ShowTarget(Vector2.zero, false);
        ShowToday();
    }

    private void Update()
    {
        if (!Ready)
            return;
        if (Active)
        {
            brain.LookAtMedia(held.Position);
            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
            return;
        }

        if ((refreshPearls || Time.unscaledTime >= nextPearlRefresh) && !room.OwnsPress && !brain.IsBeingDragged)
        {
            RefreshPearls();
            refreshPearls = false;
            nextPearlRefresh = Time.unscaledTime + 60f;
        }
        if (reminderEnds > 0f)
        {
            if (Time.unscaledTime >= reminderEnds ||
                visibleReminderDay != StudyQueue.LocalDay(DateTimeOffset.UtcNow) ||
                brain.IsBeingDragged || room.OwnsPress || brain.Mode == SSOraclePetBrain.BehaviorMode.ShowMedia)
                HideReminder();
            else
            {
                view.PositionReminder(ToScreen(brain.head.position));
                if (reminderAttention && reminderPearl != null)
                    brain.LookAtMedia(reminderPearl.Position);
                reminderAttention = reminderEnds - Time.unscaledTime > 9f;
            }
        }

        if (Time.unscaledTime < nextReminderCheck || room.OwnsPress || brain.IsBeingDragged ||
            brain.Mode == SSOraclePetBrain.BehaviorMode.ShowMedia || Input.GetMouseButton(0) || Input.GetMouseButton(1))
            return;
        nextReminderCheck = Time.unscaledTime + 5f;
        CheckReminder(DateTimeOffset.UtcNow);
    }

    private void LateUpdate()
    {
        if (!Active)
            return;

        float dt = Time.unscaledDeltaTime;
        handoff = Mathf.MoveTowards(handoff, closing && projection <= 0f ? 0f : 1f, dt / HandoffSeconds);
        if (closing || handoff >= 1f)
            projection = Mathf.MoveTowards(projection, closing ? 0f : 1f, dt / (closing ? CloseSeconds : OpenSeconds));

        Vector2 hand = animator.HandRight.position;
        float arrival = Mathf.SmoothStep(0, 1, handoff);
        Vector2 position = Vector2.Lerp(closing ? returnTo : handoffFrom, hand, arrival);
        position.y += Mathf.Sin(arrival * Mathf.PI) * brain.GamePixel * 8f;
        held.HoldAt(position);
        held.Render(1f);
        view.Animate(ToScreen(position), ToScreen(brain.head.position), projection, !closing);
        if (closing && handoff <= 0f)
            Release();
    }

    private void Close()
    {
        if (!closing && handoff < 1f)
        {
            // Reversing an unfinished handoff keeps the pearl on the same path.
            returnTo = handoffFrom;
        }
        closing = true;
    }

    private void Release()
    {
        if (held == null)
            return;
        held.PickUp();
        held.Release();
        held = null;
        drafts = null;
        returnToImport = null;
        status = null;
        closing = false;
        view?.Animate(Vector2.zero, Vector2.zero, 0f, false);
        brain.SetShowMedia(false);
        refreshPearls = true;
    }

    private void RefreshPearls()
    {
        var queue = new StudyQueue(store.Data, DateTimeOffset.UtcNow);
        var desired = queue.Cards.Concat(store.Data.cards.Where(card => !card.paused))
            .Select(card => card.id).Distinct().Take(VisiblePearls).ToList();
        foreach (var item in studyPearls)
            if (!desired.Contains(item.id))
                room.RemoveDataPearl(item.pearl);
        studyPearls.RemoveAll(item => !desired.Contains(item.id));
        foreach (string id in desired)
        {
            if (studyPearls.Exists(item => item.id == id))
                continue;
            studyPearls.Add((id, room.CreateDataPearl(PearlHome(studyPearls.Count), PearlColor)));
        }
    }

    internal Vector2? HomeFor(IteratorPearl pearl)
    {
        int index = studyPearls.FindIndex(item => item.pearl == pearl);
        return index < 0 ? null : PearlHome(index);
    }

    private Vector2 PearlHome(int index)
    {
        Camera camera = brain.targetCamera;
        return camera.ScreenToWorldPoint(new Vector3(Screen.width - 44f - index * 28f, 48f,
            Mathf.Abs(camera.transform.position.z - transform.position.z)));
    }

    private Vector2 ToScreen(Vector2 world) =>
        brain.targetCamera.WorldToScreenPoint(new Vector3(world.x, world.y, transform.position.z));

    private void CheckReminder(DateTimeOffset now)
    {
        StudyPreferences prefs = store.Data.preferences;
        string day = StudyQueue.LocalDay(now);
        if (!prefs.reminders || now.LocalDateTime.TimeOfDay.TotalMinutes < prefs.minuteOfDay)
            return;
        bool sameDay = prefs.reminderDay == day;
        long ticks = now.UtcDateTime.Ticks;
        if (sameDay && (prefs.muted || prefs.shown >= 2 ||
            (prefs.shown > 0 && (prefs.snoozeUntil == 0 || prefs.snoozeUntil > ticks))))
            return;

        var queue = new StudyQueue(store.Data, now);
        int due = queue.Cards.Count(card => card.lastReview != 0);
        int count = prefs.remindForNew ? queue.Cards.Count : due;
        if (count == 0)
            return;
        if (!store.Edit(data =>
            {
                data.preferences.reminderDay = day;
                data.preferences.shown = sameDay ? prefs.shown + 1 : 1;
                data.preferences.snoozeUntil = 0;
                data.preferences.muted = false;
            }))
            return;

        RefreshPearls();
        reminderPearl = studyPearls.Find(item => item.id == queue.Cards[0].id).pearl ?? room.PickMarble();
        brain.Ambient.Interrupt();
        visibleReminderDay = day;
        reminderEnds = Time.unscaledTime + 14f;
        reminderAttention = true;
        View.ShowReminder(ToScreen(brain.head.position), $"今天有 {count} 颗珍珠等你回忆",
            () =>
            {
                if (reminderPearl != null)
                    Open(reminderPearl, reminderPearl.Position, reminderPearl.Position);
            },
            () => DismissReminder(false), () => DismissReminder(true));
    }

    private void DismissReminder(bool mute)
    {
        if (store.Edit(data =>
            {
                data.preferences.muted = mute;
                data.preferences.snoozeUntil = mute ? 0 : DateTimeOffset.UtcNow.AddMinutes(15).UtcDateTime.Ticks;
            }))
            HideReminder();
    }

    private void HideReminder()
    {
        reminderEnds = 0;
        reminderAttention = false;
        reminderPearl = null;
        view?.HideReminder();
    }

    private void OnDisable()
    {
        HideReminder();
        Release();
    }

    private void OnDestroy() => view?.Destroy();
}
