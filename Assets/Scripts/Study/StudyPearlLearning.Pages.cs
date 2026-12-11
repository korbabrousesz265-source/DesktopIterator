using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using FsrsSharp.Models;

public sealed partial class StudyPearlLearning
{
    private const int LibraryPageSize = 7;
    private readonly Queue<string> session = new Queue<string>();
    private List<StudyCard> drafts;
    private int draftIndex;
    private int libraryPage;
    private int sessionReviewed;
    private bool answerVisible;
    private string status;

    private void Begin(string title, string context = null, bool dockActions = false) =>
        View.BeginPage(title, Close, store.Error ?? status, context, dockActions);

    private void Navigate(Action active)
    {
        View.Actions(("今日", () => NavigateTo(ShowToday), active == (Action)ShowToday),
            ("珍珠库", () => NavigateTo(ShowLibrary), active == (Action)ShowLibrary),
            ("导入资料", () => NavigateTo(ShowImport), active == (Action)ShowImport),
            ("提醒设置", () => NavigateTo(ShowSettings), active == (Action)ShowSettings));
    }

    private void NavigateTo(Action page)
    {
        status = null;
        page();
    }

    private void ShowToday()
    {
        Begin("今日复习");
        Navigate(ShowToday);
        var queue = new StudyQueue(store.Data, DateTimeOffset.UtcNow, preferredCard);
        View.TodaySummary(queue.Due, queue.Overdue, queue.New, queue.Cards.Count, queue.Reviewed);
        View.Actions(("开始复习", queue.Cards.Count > 0 ? (Action)StartReview : null, true));
        if (store.Data.cards.Count == 0)
        {
            View.Note("导入 Markdown，或手动写一张问答卡。");
            View.Actions(("导入 Markdown", () => NavigateTo(ShowImport), false),
                ("手动制卡", () => EditCard(new StudyCard { source = "手动创建" }, false), false));
            return;
        }
        if (queue.Cards.Count != 0)
            return;

        View.Note(queue.Due > 0 || queue.New > 0
            ? "今天的额度已用完。余下的卡片会保留在珍珠库。"
            : "目前没有到期卡片。");
        long now = DateTimeOffset.UtcNow.UtcDateTime.Ticks;
        long next = store.Data.cards.Where(card => !card.paused && card.due > now)
            .Select(card => card.due).DefaultIfEmpty().Min();
        if (next > 0)
            View.Note($"下一次复习 · {LocalTime(next)}");
    }

    private void StartReview()
    {
        status = null;
        sessionReviewed = 0;
        session.Clear();
        foreach (StudyCard card in new StudyQueue(store.Data, DateTimeOffset.UtcNow, preferredCard).Cards)
            session.Enqueue(card.id);
        answerVisible = false;
        ShowReview();
    }

    private void ShowReview(bool animateAnswer = false)
    {
        if (session.Count == 0)
        {
            status = sessionReviewed > 0 ? $"本轮已复习 {sessionReviewed} 张珍珠。" : null;
            ShowToday();
            return;
        }
        StudyCard card = store.Data.cards.Find(item => item.id == session.Peek());
        Begin("回忆珍珠", $"{sessionReviewed + 1} / {sessionReviewed + session.Count}", dockActions: true);
        View.Note(SourceName(card));
        View.Note(card.question, true);
        if (answerVisible)
        {
            View.Note("答案");
            View.Note(card.answer, true, animateAnswer);
            View.BottomActions(("返回今日", () => NavigateTo(ShowToday), false),
                ("忘记", () => Score(Rating.Again), false),
                ("困难", () => Score(Rating.Hard), false),
                ("记得", () => Score(Rating.Good), true),
                ("简单", () => Score(Rating.Easy), false));
        }
        else
        {
            View.BottomActions(("返回今日", () => NavigateTo(ShowToday), false),
                ("揭示答案", () =>
                {
                    answerVisible = true;
                    ShowReview(animateAnswer: true);
                }, true));
        }
    }

    private void Score(Rating rating)
    {
        if (!answerVisible || session.Count == 0)
            return;
        string id = session.Peek();
        if (store.Edit(data => scheduler.Review(data, id, rating, DateTimeOffset.UtcNow)))
        {
            session.Dequeue();
            sessionReviewed++;
            answerVisible = false;
            status = $"已保存 · 下次 {LocalTime(store.Data.cards.Find(card => card.id == id).due)}";
        }
        ShowReview();
    }

    private void ShowImport() => RenderFileImport("");

    private void RenderFileImport(string path)
    {
        Begin("导入资料");
        Navigate(ShowImport);
        ShowMarkdownFormats();
        var file = View.Input("Markdown 文件路径（可从资源管理器复制）", path);
        View.Actions(("预览文件", () => ReadMarkdown(file.text), true),
            ("粘贴 Markdown", () => NavigateTo(() => RenderPasteImport("")), false));
        View.Actions(("手动制卡", () => EditCard(new StudyCard { source = "手动创建" }, false), false));
    }

    private void RenderPasteImport(string markdown)
    {
        Begin("粘贴 Markdown");
        Navigate(ShowImport);
        ShowMarkdownFormats();
        var paste = View.Input("Markdown 内容", markdown, true);
        View.Actions(("预览粘贴内容", () => Preview(StudyMarkdown.Parse(paste.text, "粘贴的 Markdown"),
            () => RenderPasteImport(paste.text)), true));
    }

    private void ShowMarkdownFormats()
    {
        View.Note("问答用 问题::答案。使用 ::: 同时生成反向卡。");
        View.Note("多行问答用单独一行 ? 分隔，?? 同时生成反向卡。填空用 ==答案==。");
    }

    private void ReadMarkdown(string path)
    {
        try
        {
            string file = path.Trim().Trim('"');
            string extension = Path.GetExtension(file);
            if (!string.Equals(extension, ".md", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".markdown", StringComparison.OrdinalIgnoreCase))
                throw new IOException("请输入 .md 或 .markdown 文件的路径。");
            Preview(StudyMarkdown.Read(file), () => RenderFileImport(path));
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is ArgumentException)
        {
            status = $"无法导入文件 · {error.Message}";
            RenderFileImport(path);
        }
    }

    private void Preview(List<StudyCard> cards, Action returnToSource)
    {
        if (cards.Count == 0)
        {
            status = "没有识别到卡片。可使用上面的格式，或手动制卡。";
            returnToSource();
            return;
        }
        drafts = cards;
        draftIndex = 0;
        status = null;
        ShowDraft();
    }

    private void ShowDraft()
    {
        if (drafts.Count == 0)
        {
            NavigateTo(ShowImport);
            return;
        }
        StudyCard draft = drafts[draftIndex];
        Begin("导入预览", $"{draftIndex + 1} / {drafts.Count}");
        View.Note(SourceName(draft));
        var question = View.Input("题面", draft.question, true);
        var answer = View.Input("答案", draft.answer, true);
        question.onValueChanged.AddListener(value => draft.question = value);
        answer.onValueChanged.AddListener(value => draft.answer = value);
        View.Actions(("上一张", draftIndex > 0 ? (Action)(() => MoveDraft(-1)) : null, false),
            ("下一张", draftIndex + 1 < drafts.Count ? (Action)(() => MoveDraft(1)) : null, false),
            ("移除这张", () =>
            {
                drafts.RemoveAt(draftIndex);
                draftIndex = Math.Max(0, Math.Min(draftIndex, drafts.Count - 1));
                ShowDraft();
            }, false));
        View.Actions(($"保存 {drafts.Count} 张", SaveDrafts, true), ("取消", () => NavigateTo(ShowImport), false));
    }

    private void MoveDraft(int direction)
    {
        draftIndex += direction;
        status = null;
        ShowDraft();
    }

    private void SaveDrafts()
    {
        int invalid = drafts.FindIndex(card => !Normalize(card));
        if (invalid >= 0)
        {
            draftIndex = invalid;
            status = "题面和答案都需要填写。";
            ShowDraft();
            return;
        }
        var known = new HashSet<(string, string, string)>(store.Data.cards.Select(CardKey));
        List<StudyCard> added = drafts.Where(card => known.Add(CardKey(card))).ToList();
        if (added.Count > 0 && !store.Edit(data => data.cards.AddRange(added)))
        {
            ShowDraft();
            return;
        }
        status = added.Count == drafts.Count ? $"已保存 {added.Count} 张珍珠。" :
            $"已保存 {added.Count} 张，跳过 {drafts.Count - added.Count} 张重复卡片。";
        drafts = null;
        ShowToday();
    }

    private static (string, string, string) CardKey(StudyCard card) => (card.source, card.question, card.answer);

    private void ShowLibrary()
    {
        Begin("珍珠库");
        Navigate(ShowLibrary);
        int total = store.Data.cards.Count;
        libraryPage = Math.Min(libraryPage, Math.Max(0, (total - 1) / LibraryPageSize));
        View.Note($"共 {total} 张珍珠");
        View.Actions(("新建卡片", () => EditCard(new StudyCard { source = "手动创建" }, false), true));
        foreach (StudyCard card in store.Data.cards.Skip(libraryPage * LibraryPageSize).Take(LibraryPageSize))
        {
            string title = card.question ?? "";
            title = title.Replace('\r', ' ').Replace('\n', ' ');
            if (title.Length > 25)
                title = title.Substring(0, 25) + "…";
            string due = card.paused ? "已暂停" : card.lastReview == 0 ? "新卡" : LocalTime(card.due);
            View.LibraryEntry(title, due, () => EditCard(card, true));
        }
        if (total > LibraryPageSize)
            View.Actions(("上一页", libraryPage > 0 ? (Action)(() => MoveLibrary(-1)) : null, false),
                ("下一页", (libraryPage + 1) * LibraryPageSize < total ? (Action)(() => MoveLibrary(1)) : null, false));
    }

    private void MoveLibrary(int direction)
    {
        libraryPage += direction;
        NavigateTo(ShowLibrary);
    }

    private void EditCard(StudyCard card, bool existing)
    {
        status = null;
        RenderEditor(card.question, card.answer);

        void RenderEditor(string currentQuestion, string currentAnswer)
        {
            Begin(existing ? "编辑珍珠" : "新建珍珠");
            View.Note(card.source);
            var question = View.Input("题面", currentQuestion ?? "", true);
            var answer = View.Input("答案", currentAnswer ?? "", true);
            View.Actions(("保存", () =>
            {
                string q = question.text.Trim();
                string a = answer.text.Trim();
                if (q.Length == 0 || a.Length == 0)
                {
                    status = "题面和答案都需要填写。";
                    RenderEditor(q, a);
                    return;
                }
                if (store.Edit(data =>
                    {
                        StudyCard target = existing ? data.cards.Find(item => item.id == card.id) :
                            new StudyCard { source = card.source };
                        target.question = q;
                        target.answer = a;
                        if (!existing)
                            data.cards.Add(target);
                    }))
                    NavigateTo(ShowLibrary);
                else
                    RenderEditor(q, a);
            }, true), ("返回", () => NavigateTo(ShowLibrary), false));
            if (!existing)
                return;
            View.Actions((card.paused ? "恢复复习" : "暂停复习", () =>
                {
                    if (store.Edit(data => data.cards.Find(item => item.id == card.id).paused = !card.paused))
                        NavigateTo(ShowLibrary);
                    else
                        RenderEditor(question.text, answer.text);
                }, false), ("删除", () => ConfirmDelete(card), false));
        }
    }

    private void ConfirmDelete(StudyCard card)
    {
        Begin("删除珍珠");
        View.Note(card.question, true);
        View.Note("删除后将移除此卡和它的复习记录。");
        View.Actions(("确认删除", () =>
        {
            if (store.Edit(data =>
                {
                    data.cards.RemoveAll(item => item.id == card.id);
                    data.reviews.RemoveAll(review => review.cardId == card.id);
                }))
                NavigateTo(ShowLibrary);
            else
                ConfirmDelete(card);
        }, true), ("取消", () => EditCard(card, true), false));
    }

    private void ShowSettings()
    {
        StudyPreferences prefs = store.Data.preferences;
        string time = $"{prefs.minuteOfDay / 60:00}:{prefs.minuteOfDay % 60:00}";
        RenderSettings(prefs.reminders, prefs.remindForNew, time, prefs.newLimit.ToString(), prefs.reviewLimit.ToString());
    }

    private void RenderSettings(bool enabled, bool newCards, string when, string newLimit, string reviewLimit)
    {
        Begin("提醒设置");
        Navigate(ShowSettings);
        var time = View.Input("本地提醒时间（24 小时制）", when);
        var fresh = View.Input("每日新卡上限", newLimit);
        var reviews = View.Input("每日到期复习上限", reviewLimit);
        View.Actions((enabled ? "每日提醒：开" : "每日提醒：关",
            () => RenderSettings(!enabled, newCards, time.text, fresh.text, reviews.text), enabled),
            (newCards ? "有新卡时提醒：开" : "有新卡时提醒：关",
                () => RenderSettings(enabled, !newCards, time.text, fresh.text, reviews.text), newCards));
        View.Actions(("保存设置", () =>
        {
            if (!DateTime.TryParseExact(time.text.Trim(), "HH:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime clock) ||
                !int.TryParse(fresh.text, out int newCount) || newCount < 0 || newCount > 9999 ||
                !int.TryParse(reviews.text, out int reviewCount) || reviewCount < 0 || reviewCount > 9999)
            {
                status = "请输入 HH:mm 格式的时间和 0–9999 的数量。";
                RenderSettings(enabled, newCards, time.text, fresh.text, reviews.text);
                return;
            }
            bool saved = store.Edit(data =>
            {
                data.preferences.reminders = enabled;
                data.preferences.remindForNew = newCards;
                data.preferences.minuteOfDay = clock.Hour * 60 + clock.Minute;
                data.preferences.newLimit = newCount;
                data.preferences.reviewLimit = reviewCount;
            });
            status = saved ? "提醒设置已保存。" : null;
            RenderSettings(enabled, newCards, time.text, fresh.text, reviews.text);
        }, true));
        View.Note("桌宠运行时提醒。点「稍后」可在 15 分钟后再提醒一次。");
    }

    private static bool Normalize(StudyCard card)
    {
        card.question = card.question.Trim();
        card.answer = card.answer.Trim();
        return card.question.Length > 0 && card.answer.Length > 0;
    }

    private static string SourceName(StudyCard card) => Path.GetFileName(card.source);
    private static string LocalTime(long ticks) =>
        new DateTimeOffset(ticks, TimeSpan.Zero).ToLocalTime().ToString("M 月 d 日 HH:mm");
}
