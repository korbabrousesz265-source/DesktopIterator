using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FsrsSharp.Configuration;
using FsrsSharp.Core;
using FsrsSharp.Models;
using UnityEngine;

[Serializable]
internal sealed class StudyCard
{
    public string id = Guid.NewGuid().ToString("N");
    public string source;
    public string question;
    public string answer;
    public bool paused;
    public long due;
    public long lastReview;
    public double stability;
    public double difficulty;
    public int state;
    public int step = -1;
}

[Serializable]
internal sealed class StudyReview
{
    public string cardId;
    public string localDay;
    public long time;
    public long due;
    public int rating;
    public int previousState;
}

[Serializable]
internal sealed class StudyPreferences
{
    public bool reminders = true;
    public bool remindForNew;
    public int minuteOfDay = 19 * 60;
    public int newLimit = 10;
    public int reviewLimit = 100;
    public string reminderDay;
    public bool muted;
    public int shown;
    public long snoozeUntil;
}

[Serializable]
internal sealed class StudyLibrary
{
    public int version = 1;
    public List<StudyCard> cards = new List<StudyCard>();
    public List<StudyReview> reviews = new List<StudyReview>();
    public StudyPreferences preferences = new StudyPreferences();
}

internal sealed class StudyStore
{
    private readonly string path;
    private string savedJson;
    private bool readOnly;
    internal StudyLibrary Data { get; private set; } = new StudyLibrary();
    internal string Error { get; private set; }

    internal StudyStore(string folder)
    {
        path = Path.Combine(folder, "study-pearls.json");
        if (!File.Exists(path) && !File.Exists(path + ".bak"))
            return;

        try
        {
            string json = File.ReadAllText(path);
            Data = Read(json);
            savedJson = json;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is ArgumentException)
        {
            // An unreadable or newer library stays on disk for recovery.
            readOnly = true;
            Error = "无法读取珍珠库。请检查学习数据目录中的原文件和备份。";
            Debug.LogWarning($"Study library: {error.Message}");
        }
    }

    private static StudyLibrary Read(string json)
    {
        StudyLibrary data = JsonUtility.FromJson<StudyLibrary>(json);
        if (data == null || data.version != 1 || data.cards == null || data.reviews == null ||
            data.preferences == null || data.cards.Any(card => card == null || !Guid.TryParse(card.id, out _) ||
                card.due < 0 || card.due > DateTime.MaxValue.Ticks ||
                card.lastReview < 0 || card.lastReview > DateTime.MaxValue.Ticks ||
                !Enum.IsDefined(typeof(State), card.state)) ||
            data.cards.Select(card => card.id).Distinct().Count() != data.cards.Count ||
            data.reviews.Any(review => review == null))
            throw new InvalidDataException("Study library format is unsupported or damaged.");
        return data;
    }

    internal bool Edit(Action<StudyLibrary> change)
    {
        if (readOnly)
            return false;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var writeLock = new FileStream(path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            string current = File.Exists(path) ? File.ReadAllText(path) : null;
            if (current != savedJson)
            {
                Error = "珍珠库已在另一个实例中更新。请重启桌宠后继续编辑。";
                return false;
            }
            StudyLibrary next = JsonUtility.FromJson<StudyLibrary>(JsonUtility.ToJson(Data));
            change(next);
            string json = JsonUtility.ToJson(next, true);
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            if (current != null)
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
            Data = next;
            savedJson = json;
            Error = null;
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            Error = "保存学习数据失败。请检查磁盘空间或目录权限后重试。";
            Debug.LogWarning($"Study library: {error.Message}");
            return false;
        }
    }
}

internal sealed class StudyQueue
{
    internal readonly List<StudyCard> Cards;
    internal readonly int Due;
    internal readonly int Overdue;
    internal readonly int New;
    internal readonly int Reviewed;

    internal StudyQueue(StudyLibrary library, DateTimeOffset now, string preferredId = null)
    {
        string day = LocalDay(now);
        long time = now.UtcDateTime.Ticks;
        long midnight = now.LocalDateTime.Date.ToUniversalTime().Ticks;
        var today = library.reviews.Where(review => review.localDay == day).ToList();
        var available = library.cards.Where(card => !card.paused).ToList();
        var due = available.Where(card => card.lastReview != 0 && card.due <= time).ToList();
        var fresh = available.Where(card => card.lastReview == 0).ToList();
        Due = due.Count;
        Overdue = due.Count(card => card.due < midnight);
        New = fresh.Count;
        Reviewed = today.Select(review => review.cardId).Distinct().Count();

        int newSlots = Math.Max(0, library.preferences.newLimit -
            today.Count(review => review.previousState == (int)State.New));
        int reviewSlots = Math.Max(0, library.preferences.reviewLimit -
            today.Count(review => review.previousState == (int)State.Review));
        var orderedDue = due.OrderByDescending(card => card.id == preferredId).ThenBy(card => card.due);
        // Learning and relearning steps remain available when the daily limits are reached.
        Cards = orderedDue.Where(card => card.state != (int)State.Review)
            .Concat(orderedDue.Where(card => card.state == (int)State.Review).Take(reviewSlots))
            .OrderByDescending(card => card.id == preferredId).ThenBy(card => card.due)
            .Concat(fresh.OrderByDescending(card => card.id == preferredId).Take(newSlots))
            .ToList();
    }

    internal static string LocalDay(DateTimeOffset time) =>
        time.LocalDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

internal sealed class StudyScheduler
{
    private readonly Scheduler scheduler = new Scheduler(new FsrsConfig { EnableFuzzing = false });

    internal void Review(StudyLibrary library, string cardId, Rating rating, DateTimeOffset now)
    {
        StudyCard card = library.cards.Find(item => item.id == cardId);
        State previous = card.lastReview == 0 ? State.New : (State)card.state;
        var memory = new Card(Guid.Parse(card.id), previous, card.step < 0 ? (int?)null : card.step,
            card.lastReview == 0 ? (double?)null : card.stability,
            card.lastReview == 0 ? (double?)null : card.difficulty,
            card.due == 0 ? now : new DateTimeOffset(card.due, TimeSpan.Zero),
            card.lastReview == 0 ? (DateTimeOffset?)null : new DateTimeOffset(card.lastReview, TimeSpan.Zero));
        Card next = scheduler.ReviewCard(memory, rating, now).Card;
        card.lastReview = now.UtcDateTime.Ticks;
        card.due = next.Due.UtcDateTime.Ticks;
        card.state = (int)next.State;
        card.step = next.Step ?? -1;
        card.stability = next.Stability.Value;
        card.difficulty = next.Difficulty.Value;
        library.reviews.Add(new StudyReview
        {
            cardId = cardId,
            localDay = StudyQueue.LocalDay(now),
            time = card.lastReview,
            due = card.due,
            rating = (int)rating,
            previousState = (int)previous
        });
    }
}
