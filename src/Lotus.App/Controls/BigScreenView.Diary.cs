using Lotus.Core.Diary;
using Lotus.Core.Games;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

// The "Diário" tab: the player's own diary ("Meu diário" in the regular Lotus), to look at with the controller. Nothing
// is edited here. A grid of the games (filters by status), each one opening a page with everything the player wrote.
// Home keeps a short timeline of the latest games played.
public sealed partial class BigScreenView
{
    private DiaryEntry? shownEntry;
    private string diaryFilter = "";
    private ScrollViewer? readScroll; // the written review on an entry page: Up/Down scroll it while it has the focus

    private IReadOnlyList<DiaryEntry> DiaryEntries() => [.. H.WantList()];
    private string Soft(string key, string fallback) { try { return T[key]; } catch (Exception) { return fallback; } }
    private string? DateText(DateTime? d) => d?.ToString("d", Culture);

    // ---------------- Timeline (Home) ----------------
    private IReadOnlyList<DiaryEntry> Timeline(int count) =>
        [.. DiaryEntries().Where(e => e.Sessions.Count > 0).OrderByDescending(e => e.Sessions.Max(s => s.Start)).Take(count)];

    private Button TimelineTile(DiaryEntry entry, IReadOnlyList<GameEntry> games)
    {
        var last = entry.Sessions.Max(s => s.Start);
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var installed = InstalledFor(entry, games);
        var cover = CoverBody(entry.Name, installed?.CoverPath ?? entry.Cover, 56, 84, entry.AppId);
        cover.CornerRadius = new CornerRadius(8);
        grid.Children.Add(cover);
        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = entry.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 });
        text.Children.Add(new TextBlock { Text = T.Format("BsTimelineLast", At(last)), FontSize = 14, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = Played(entry.Minutes) + "  •  " + SessionsText(entry.Sessions.Count), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = RoseInk });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        var body = new Border { Width = 320, Height = 108, Padding = new Thickness(12), CornerRadius = new CornerRadius(16), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = grid };
        var tag = "timeline:" + entry.Key;
        var b = Focusable(body, body.CornerRadius, 1.05, () => OpenEntry(entry, body, tag), tag, () => (entry.Name, T.Format("BsTimelineLast", At(last))),
            () => ShowEntryArt(entry)); // the background follows this game too, when its art exists
        AutomationProperties.SetName(b, entry.Name);
        return b;
    }

    private static GameEntry? InstalledFor(DiaryEntry entry, IReadOnlyList<GameEntry> games) =>
        games.FirstOrDefault(g => Same(g.Key, entry.Key) || (entry.AppId is { } id && g.Store == GameStores.Steam && g.Id == id));
    private string SessionsText(int n) => n == 1 ? T["BsDiaryOneSession"] : T.Format("BsDiarySessions", n);

    private void OpenEntry(DiaryEntry entry, FrameworkElement? from, string tag)
    {
        lastOpenedTag = tag;
        shownEntry = entry;
        PrepareFlight(from);
        Go(Page.Entry);
    }

    // A small round shortcut at the end of the games on Home (the tabs above already lead to the library).
    private Button RoundLibraryButton(int count)
    {
        var body = new Border
        {
            Width = 76, Height = 76, CornerRadius = new CornerRadius(38), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1),
            Child = new FontIcon { Glyph = "", FontSize = 26, Foreground = RoseInk },
        };
        var b = Focusable(body, body.CornerRadius, 1.1, () => Go(Page.Library), "more:library", () => (T["BsSeeLibrary"], T.Format("BsGamesCount", count)));
        b.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(b, T["BsSeeLibrary"]);
        return b;
    }

    // ---------------- Diary tab ----------------
    private void BuildDiary()
    {
        DiaryPage.Children.Clear();
        var all = DiaryEntries();
        var root = new Grid { RowSpacing = 22 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var head = new StackPanel { Spacing = 8 };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        titleRow.Children.Add(PageTitle(T["BsDiaryTab"]));
        titleRow.Children.Add(new TextBlock { Text = T["BsDiaryReadOnly"], FontSize = 15, Foreground = Faint, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 11) });
        head.Children.Add(titleRow);
        var minutes = all.Sum(e => e.Minutes);
        head.Children.Add(MetaLine([T.Format("BsGamesCount", all.Count), minutes > 0 ? T.Format("BsDiaryPlayed", Played(minutes)) : null,
            T.Format("BsDiaryDone", all.Count(e => e.Status == DiaryStatus.Completed)), T.Format("BsDiaryFeatsCount", all.Sum(e => e.Feats.Count))], 17));
        root.Children.Add(head);

        if (all.Count == 0)
        {
            var empty = EmptyState("", T["BsDiaryEmptyTitle"], T["BsDiaryEmptyBody"]);
            Grid.SetRow(empty, 2); root.Children.Add(empty);
            DiaryPage.Children.Add(root);
            defaultFocus = null;
            SetHints([("LB", "BsHintTabs"), ("B", "BsHintBack")]);
            Stage.Show(null, Moving);
            return;
        }

        var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(-8, -6, -8, -6) };
        var options = new List<(string Id, string Label)> { ("", T.Format("BsAll", all.Count)) };
        foreach (var s in Enum.GetValues<DiaryStatus>())
            if (all.Count(e => e.Status == s) is > 0 and var n) options.Add((s.ToString(), StatusText(s) + " · " + n));
        if (!options.Any(o => o.Id == diaryFilter)) diaryFilter = "";
        foreach (var (id, label) in options)
        {
            var target = id;
            filters.Children.Add(Chip(label, id == diaryFilter, () => { diaryFilter = target; focusTag = "dfilter:" + target; Sound(ElementSoundKind.Invoke); Refresh(keepFocus: false); }, "dfilter:" + target));
        }
        Grid.SetRow(filters, 1);
        root.Children.Add(filters);

        var shown = all.Where(e => diaryFilter.Length == 0 || e.Status.ToString() == diaryFilter)
            .OrderByDescending(e => e.Sessions.Count > 0 ? e.Sessions.Max(s => s.Start) : e.Updated.LocalDateTime).ToList();
        var games = H.Games.InstalledGames();
        var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 244, ItemHeight = 356, Margin = new Thickness(34, 36, 34, 40) };
        foreach (var e in shown) wrap.Children.Add(DiaryTile(e, games));
        var scroll = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Margin = new Thickness(-34, -30, -34, 0) };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);
        DiaryPage.Children.Add(root);
        Cascade(wrap.Children.Cast<UIElement>().Take(14));
        defaultFocus = shown.Count > 0 ? "entry:" + shown[0].Key : "dfilter:";
        if (shown.FirstOrDefault() is { } first) ShowEntryArt(first);
        SetHints([("A", "BsHintOpen"), ("LB", "BsHintTabs"), ("B", "BsHintBack")]);
    }

    private Button DiaryTile(DiaryEntry entry, IReadOnlyList<GameEntry> games)
    {
        var cover = InstalledFor(entry, games)?.CoverPath ?? entry.Cover ?? (entry.AppId is { } id ? Lotus.Core.Catalog.CatalogText.Portrait(id) : null);
        var body = CoverBody(entry.Name, cover, 204, 306, entry.AppId);
        if (body.Child is Grid grid)
        {
            grid.Children.Add(Corner(SmallBadge("", StatusText(entry.Status), rose: entry.Status is DiaryStatus.Playing or DiaryStatus.Completed), HorizontalAlignment.Left, VerticalAlignment.Bottom));
            if (entry.Rating is { } r) grid.Children.Add(Corner(SmallBadge("", r.ToString("0.#", Culture), rose: false), HorizontalAlignment.Right, VerticalAlignment.Top));
        }
        var tag = "entry:" + entry.Key;
        var b = Focusable(body, body.CornerRadius, 1.08, () => OpenEntry(entry, body, tag), tag,
            () => (entry.Name, string.Join("  •  ", new[] { StatusText(entry.Status), entry.Minutes > 0 ? Played(entry.Minutes) : null, entry.Rating is { } r ? T.Format("BsDiaryRating", r.ToString("0.#", Culture)) : null }.Where(x => x is not null))),
            () => ShowEntryArt(entry));
        b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(b, entry.Name);
        return b;
    }

    private void ShowEntryArt(DiaryEntry entry) => ShowHero(entry.Key, entry.AppId, entry.Wide ?? entry.Cover);

    // ---------------- One game of the diary ----------------
    private void BuildEntry(DiaryEntry entry)
    {
        EntryPage.Children.Clear();
        entry = H.DiaryEntry(entry.Key) ?? entry; // the latest version (the regular Lotus may have changed it)
        var root = new Grid { RowSpacing = 26 };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new Grid { ColumnSpacing = 52, VerticalAlignment = VerticalAlignment.Center };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        var games = H.Games.InstalledGames();
        var installed = InstalledFor(entry, games);
        var cover = CoverBody(entry.Name, installed?.CoverPath ?? entry.Cover, 240, 360, entry.AppId);
        cover.Shadow = shadow; cover.Translation = new System.Numerics.Vector3(0, 0, 48);
        top.Children.Add(cover);
        var info = new StackPanel { Spacing = 16, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 1000, HorizontalAlignment = HorizontalAlignment.Left };
        info.Children.Add(Status("", StatusText(entry.Status)));
        info.Children.Add(TitleArt(entry.Name, entry.AppId is { } appId ? () => Task.FromResult<string?>(Lotus.Core.Catalog.CatalogText.Logo(appId)) : null, 56, 120));
        info.Children.Add(MetaLine([entry.Minutes > 0 ? T.Format("BsDiaryPlayed", Played(entry.Minutes)) : null, entry.Sessions.Count > 0 ? SessionsText(entry.Sessions.Count) : null,
            entry.Rating is { } r ? T.Format("BsDiaryRating", r.ToString("0.#", Culture)) : null,
            entry.Started is not null || entry.Finished is not null ? T.Format("BsDiaryDates", DateText(entry.Started) ?? "?", DateText(entry.Finished) ?? "…") : null]));
        if (installed is not null)
        {
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Margin = new Thickness(0, 6, 0, 0) };
            actions.Children.Add(Pill("A", T["BsDetails"], false, () => Go(Page.Game, installed), ""));
            info.Children.Add(actions);
        }
        info.Children.Add(Body(T["BsDiaryReadOnly"], 14, muted: true));
        Grid.SetColumn(info, 1);
        top.Children.Add(info);
        root.Children.Add(top);

        // What the player wrote and marked, card by card (the row scrolls sideways).
        var cards = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, Margin = new Thickness(30) };
        cards.Children.Add(ReviewCard(entry));
        if (entry.Categories.Count > 0)
        {
            var list = new StackPanel { Spacing = 8 };
            foreach (var (key, value) in entry.Categories) list.Children.Add(ScoreLine(Soft("DyCat" + key, key), value));
            cards.Children.Add(InfoCard("", T["DyCategories"], list, 340));
        }
        if (entry.Moods.Count > 0 || entry.Difficulty is { Length: > 0 })
        {
            var list = new StackPanel { Spacing = 10 };
            if (entry.Moods.Count > 0) list.Children.Add(Tags(entry.Moods.Select(m => Soft("DyMood" + m, m))));
            if (entry.Difficulty is { Length: > 0 } d) list.Children.Add(Body(T["DyDifficulty"] + ": " + Soft("DyDiff" + d, d), 15, muted: true));
            cards.Children.Add(InfoCard("", T["DyMoods"], list, 360));
        }
        if (entry.Feats.Count > 0) cards.Children.Add(InfoCard("", T["DyFeats"], Tags(entry.Feats.Select(f => Soft("DyFeat" + f, f))), 380));
        if (entry.Runs.Count > 0)
        {
            var list = new StackPanel { Spacing = 8 };
            foreach (var run in entry.Runs.Take(5))
                list.Children.Add(Body(string.Join("  •  ", new[] { T.Format("BsDiaryDates", DateText(run.Started) ?? "?", DateText(run.Finished) ?? "…"), run.Minutes > 0 ? Played(run.Minutes) : null, run.Platform }.Where(x => !string.IsNullOrEmpty(x))), 15, muted: true));
            cards.Children.Add(InfoCard("", T["DyRuns"], list, 400));
        }
        if (entry.Sessions.Count > 0)
        {
            var list = new StackPanel { Spacing = 8 };
            foreach (var s in entry.Sessions.OrderByDescending(s => s.Start).Take(6))
            {
                var line = new Grid { ColumnSpacing = 14 };
                line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                line.Children.Add(new TextBlock { Text = At(s.Start), FontSize = 15, Foreground = Ink });
                var len = new TextBlock { Text = Played(s.Minutes), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Muted };
                Grid.SetColumn(len, 1); line.Children.Add(len);
                list.Children.Add(line);
            }
            cards.Children.Add(InfoCard("", T["BsDiaryRecentHint"], list, 380));
        }
        var cardScroll = new ScrollViewer { Content = cards, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, Margin = new Thickness(-30) };
        Grid.SetRow(cardScroll, 1);
        root.Children.Add(cardScroll);
        EntryPage.Children.Add(root);
        Cascade(cards.Children, step: 60, start: 160);
        ShowEntryArt(entry);
        Land(cover);
        defaultFocus = installed is not null ? "badge:A" : "entry:review";
        SetHints(installed is not null ? [("A", "BsHintSelect"), ("B", "BsHintBack")] : [("B", "BsHintBack")]);
    }

    // The player's review: the whole text, scrolled with Up/Down while the card has the focus.
    private Border ReviewCard(DiaryEntry entry)
    {
        var note = entry.Review.Trim();
        var text = Body(note.Length > 0 ? note : T["BsDiaryNoReview"], 16, muted: note.Length == 0);
        readScroll = new ScrollViewer { Content = text, MaxHeight = 190, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollMode = ScrollMode.Enabled, HorizontalScrollMode = ScrollMode.Disabled };
        var inner = new StackPanel { Spacing = 10 };
        inner.Children.Add(readScroll);
        if (note.Length > 400) inner.Children.Add(new TextBlock { Text = T["BsDiaryScrollHint"], FontSize = 13, Foreground = Faint });
        var body = new Border { Padding = new Thickness(4), CornerRadius = new CornerRadius(14), Child = inner };
        var b = Focusable(body, body.CornerRadius, 1.0, () => { }, "entry:review", () => (T["DyReview"], T["BsDiaryScrollHint"]));
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(b, T["DyReview"]);
        return InfoCard("", T["DyReview"], b, 560);
    }

    // While the review has the focus, Up/Down read it before leaving it.
    private bool ScrollReview(bool down)
    {
        if (page != Page.Entry || readScroll is null || Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(XamlRoot) is not Button { Tag: "entry:review" }) return false;
        var offset = readScroll.VerticalOffset;
        if (down ? offset >= readScroll.ScrollableHeight - 1 : offset <= 0) return false;
        readScroll.ChangeView(null, Math.Clamp(offset + (down ? 110 : -110), 0, readScroll.ScrollableHeight), null, !Moving);
        return true;
    }

    private static Grid ScoreLine(string label, double value)
    {
        var g = new Grid { ColumnSpacing = 14 };
        g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.Children.Add(new TextBlock { Text = label, FontSize = 15, Foreground = Ink });
        var v = new TextBlock { Text = value.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture), FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = RoseInk };
        Grid.SetColumn(v, 1); g.Children.Add(v);
        return g;
    }

    private static VariableSizedWrapGrid Tags(IEnumerable<string> items)
    {
        var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal };
        foreach (var i in items)
            wrap.Children.Add(new Border { Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(12, 5, 12, 6), CornerRadius = new CornerRadius(14), Background = Solid(0x40, 0xD6, 0x30, 0x6F), Child = new TextBlock { Text = i, FontSize = 14, Foreground = Ink } });
        return wrap;
    }
}
