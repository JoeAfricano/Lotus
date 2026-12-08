using Lotus.Core.Games;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

// Play modes for the big screen's game page: which one the game uses, what each sets, and how to switch (confirmed first).
public sealed record BigScreenModes(string? Current, PlayModes.Plan Pc, PlayModes.Plan Console, bool Running, Func<string, Task<bool>> Use);

// Home (the selected game in full screen and a shelf of games), Library (covers) and the game page.
public sealed partial class BigScreenView
{
    private GameEntry? homeSelected;
    private Grid? heroHost;
    private string libraryFilter = "";
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? heroTimer;

    private IReadOnlyList<GameEntry> Library() => [.. H.Games.InstalledGames().Where(g => g.CanLaunch)
        .OrderByDescending(g => H.Resume.IsPaused(g)).ThenByDescending(g => g.LastPlayed ?? DateTimeOffset.MinValue).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)];

    private (string Title, string Meta) GameCaption(GameEntry g) => (g.Name, string.Join("  •  ", new[]
    {
        g.Store,
        H.Resume.IsPaused(g) ? T["BsPausedChip"] : H.Running() is { } r && Same(r.Key, g.Key) ? T["BsPlaying"] : null,
        g.LastPlayed is { } last ? T.Format("BsLastPlayed", When(last)) : null,
        PlayedText(g),
    }.Where(x => !string.IsNullOrEmpty(x))));

    private string? PlayedText(GameEntry g)
    {
        var entry = H.DiaryEntry(g.Store == GameStores.Steam ? Lotus.Core.Diary.DiaryEntry.SteamKey(g.Id) : g.Key) ?? H.DiaryEntry(g.Key);
        return entry is { Minutes: > 0 } e ? T.Format("BsPlayedTime", Lotus.Core.Diary.DiaryText.Hours(e.Minutes)) : null;
    }

    // ================= Home =================
    private void BuildHome()
    {
        HomePage.Children.Clear();
        var games = Library();
        var paused = H.Resume.Paused;
        var pausedGame = paused is { } p ? games.FirstOrDefault(g => Same(g.Key, p.GameKey)) : null;
        if (homeSelected is not null && !games.Any(g => Same(g.Key, homeSelected.Key))) homeSelected = null;
        homeSelected ??= pausedGame ?? H.Running() ?? games.FirstOrDefault();

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        heroHost = new Grid { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 44) };
        FillHero(homeSelected, animate: false);
        root.Children.Add(heroHost);

        if (games.Count > 0)
        {
            var shelf = new StackPanel { Spacing = 14 };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
            head.Children.Add(Eyebrow(T["BsYourGames"]));
            head.Children.Add(new TextBlock { Text = T.Format("BsGamesCount", games.Count), FontSize = 14, Foreground = Faint, VerticalAlignment = VerticalAlignment.Center });
            shelf.Children.Add(head);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 28, Padding = new Thickness(34, 30, 34, 30) };
            foreach (var g in games.Take(12)) row.Children.Add(WideTile(g));
            row.Children.Add(MoreTile("", T["BsSeeLibrary"], T.Format("BsGamesCount", games.Count), () => Go(Page.Library), "more:library"));
            if (H.Catalog is not null) row.Children.Add(MoreTile("", T["BsDiscover"], T["BsDiscoverHint"], () => Go(Page.Discover), "more:discover"));
            shelf.Children.Add(new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, Margin = new Thickness(-34, -30, -34, -30) });
            // The diary's latest sessions, under the games (compact, so the art above keeps its room).
            if (RecentSessions(5) is { Count: > 0 } recent)
            {
                var diaryHead = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 4, 0, 0) };
                diaryHead.Children.Add(Eyebrow(T["BsDiaryRecent"]));
                diaryHead.Children.Add(new TextBlock { Text = T["BsDiaryRecentHint"], FontSize = 14, Foreground = Faint, VerticalAlignment = VerticalAlignment.Center });
                shelf.Children.Add(diaryHead);
                var sessionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22, Padding = new Thickness(34, 24, 34, 24) };
                foreach (var (entry, session) in recent) sessionsRow.Children.Add(SessionTile(entry, session, games));
                shelf.Children.Add(new ScrollViewer { Content = sessionsRow, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, Margin = new Thickness(-34, -24, -34, -24) });
                Cascade(sessionsRow.Children, step: 34, start: 260);
            }
            Grid.SetRow(shelf, 1);
            root.Children.Add(shelf);
            Cascade(row.Children, step: 34, start: 120);
        }
        HomePage.Children.Add(root);
        defaultFocus = "badge:A";
        SetHints([("A", "BsHintSelect"), ("LB", "BsHintTabs"), ("≡", "BsHintMenu"), ("B", "BsHintExit")]);
    }

    // The top of Home follows the game in focus on the shelf (like a console dashboard), after a short pause so holding
    // a direction does not redraw at every step.
    private void PreviewHome(GameEntry game)
    {
        ShowArt(game);
        if (homeSelected is not null && Same(homeSelected.Key, game.Key)) return;
        homeSelected = game;
        heroTimer ??= CreateHeroTimer();
        heroTimer.Stop(); heroTimer.Start();
    }
    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateHeroTimer()
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromMilliseconds(140); t.IsRepeating = false;
        t.Tick += (_, _) => { if (page == Page.Home && IsOpen) FillHero(homeSelected, animate: true); };
        return t;
    }

    private void FillHero(GameEntry? game, bool animate)
    {
        if (heroHost is null) return;
        heroHost.Children.Clear();
        var text = new StackPanel { Spacing = 18, MaxWidth = 860, HorizontalAlignment = HorizontalAlignment.Left };
        if (game is null)
        {
            text.Children.Add(Eyebrow(T["BsHome"]));
            text.Children.Add(TitleArt(T["BsEmptyTitle"], null, 56));
            text.Children.Add(Body(T["BsEmpty"], 18, muted: true));
            if (H.Catalog is not null) text.Children.Add(Row1(Pill("A", T["BsDiscover"], true, () => Go(Page.Discover), "")));
            heroHost.Children.Add(text);
            return;
        }
        var paused = H.Resume.Paused is { } p && Same(p.GameKey, game.Key) ? p : null;
        var running = H.Running() is { } r && Same(r.Key, game.Key);
        if (paused is not null) text.Children.Add(Status("", T.Format("BsPausedFor", Ago(paused.Since))));
        else if (running) text.Children.Add(Status("", T["BsPlaying"]));
        else text.Children.Add(Eyebrow(Library().FirstOrDefault() is { } first && Same(first.Key, game.Key) && game.LastPlayed is not null ? T["BsLastEyebrow"] : game.Store));
        text.Children.Add(TitleArt(game.Name, () => Lotus.Infrastructure.Games.StoreArt.LogoAsync(game.Key, null)));
        var meta = new List<string?> { game.Store, game.LastPlayed is { } last ? T.Format("BsLastPlayed", When(last)) : null, PlayedText(game) };
        if (paused?.FreedBytes is > 0 and { } freed) meta.Add(T.Format("BsKeptFreed", QuickResume.Gigabytes(freed, Culture)));
        else if (paused?.MemoryBytes is { } bytes) meta.Add(T.Format("BsMemoryUsed", QuickResume.Gigabytes(bytes, Culture)));
        if (running && H.RunningSince() is { } since) meta.Add(T.Format("BsSession", Duration(DateTimeOffset.Now - since)));
        text.Children.Add(MetaLine(meta));
        var check = H.Resume.Check(game);
        var body = paused is not null ? T["BsPausedBody"] : running ? (QuickOn && check.CanPause ? T["BsRunningBody"] : T["BsRunningNoPause"]) : QuickOn ? T["BsComboHint"] : T["BsComboHintOff"];
        text.Children.Add(Body(body, 18, muted: true));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Margin = new Thickness(0, 8, 0, 0) };
        if (paused is not null)
        {
            actions.Children.Add(Pill("A", T["BsContinue"], true, ContinuePaused, ""));
            if (H.CanHibernate()) actions.Children.Add(Pill("X", T["BsShutdownKeep"], false, () => ConfirmShutdownKeep(paused)));
            actions.Children.Add(Pill("Y", T["BsCloseGame"], false, () => ConfirmCloseKept(paused)));
        }
        else if (running)
        {
            actions.Children.Add(Pill("A", T["BsBackToGame"], true, () => H.BackToGame(game), ""));
            if (QuickOn) actions.Children.Add(Pill("X", T["BsPauseHere"], false, () => PauseFlow(game)));
            actions.Children.Add(Pill("Y", T["BsCloseGame"], false, () => ConfirmClose(game.Name, () => H.CloseGame(game))));
        }
        else
        {
            actions.Children.Add(Pill("A", T[H.Games.CanPrepare ? "BsPrepare" : "BsPlay"], true, () => StartGame(game), ""));
            actions.Children.Add(Pill("Y", T["BsDetails"], false, () => Go(Page.Game, game)));
        }
        text.Children.Add(actions);
        heroHost.Children.Add(text);
        ShowArt(game);
        if (animate) { var i = 0; foreach (UIElement child in text.Children) Rise(child, 22, 40 * i++, 360, axisX: true); }
    }
    private static StackPanel Row1(UIElement e) => new() { Orientation = Orientation.Horizontal, Children = { e } };

    private Button WideTile(GameEntry game)
    {
        var body = new Border { Width = 368, Height = 207, CornerRadius = new CornerRadius(16), BorderBrush = Solid(0x1F, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Background = CoverGradient() };
        var grid = new Grid();
        grid.Children.Add(new TextBlock { Text = game.Name, FontFamily = Display, FontSize = 24, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxLines = 2, Margin = new Thickness(20), VerticalAlignment = VerticalAlignment.Bottom });
        var image = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
        _ = SetWideAsync(image, game);
        grid.Children.Add(image);
        if (H.Resume.IsPaused(game)) grid.Children.Add(Corner(SmallBadge("", T["BsPausedChip"], rose: true), HorizontalAlignment.Left, VerticalAlignment.Top));
        else if (H.Running() is { } r && Same(r.Key, game.Key)) grid.Children.Add(Corner(SmallBadge("", T["BsPlaying"], rose: true), HorizontalAlignment.Left, VerticalAlignment.Top));
        body.Child = grid;
        var b = Focusable(body, body.CornerRadius, 1.08, () => { lastOpenedTag = "game:" + game.Key; Go(Page.Game, game, from: body); }, "game:" + game.Key, () => GameCaption(game), () => PreviewHome(game));
        AutomationProperties.SetName(b, game.Name);
        return b;
    }

    private Button MoreTile(string glyph, string title, string detail, Action run, string tag)
    {
        var stack = new StackPanel { Spacing = 10, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(28), Background = Solid(0x40, 0xD6, 0x30, 0x6F), HorizontalAlignment = HorizontalAlignment.Center, Child = new FontIcon { Glyph = glyph, FontSize = 22, Foreground = RoseInk } });
        stack.Children.Add(new TextBlock { Text = title, FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center });
        stack.Children.Add(new TextBlock { Text = detail, FontSize = 14, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center });
        var body = new Border { Width = 240, Height = 207, CornerRadius = new CornerRadius(16), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = stack };
        var b = Focusable(body, body.CornerRadius, 1.06, run, tag, () => (title, detail));
        AutomationProperties.SetName(b, title);
        return b;
    }

    // ================= Library =================
    private void BuildLibrary()
    {
        LibraryPage.Children.Clear();
        var all = Library();
        var root = new Grid { RowSpacing = 22 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        head.Children.Add(PageTitle(T["BsLibrary"]));
        head.Children.Add(new TextBlock { Text = T.Format("BsGamesCount", all.Count), FontSize = 20, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 9) });
        root.Children.Add(head);

        var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(-8, -6, -8, -6) };
        var options = new List<(string Id, string Label, string? Glyph)> { ("", T.Format("BsAll", all.Count), "") };
        foreach (var s in all.Select(g => g.Store).Distinct().OrderBy(s => Array.IndexOf(GameStores.All, s))) options.Add((s, s, null));
        if (H.Resume.Paused is not null) options.Add(("paused", T["BsPausedFilter"], ""));
        if (!options.Any(o => o.Id == libraryFilter)) libraryFilter = "";
        foreach (var (id, label, glyph) in options)
        {
            var target = id;
            filters.Children.Add(Chip(label, id == libraryFilter, () => { libraryFilter = target; focusTag = "filter:" + target; Sound(Microsoft.UI.Xaml.ElementSoundKind.Invoke); Refresh(keepFocus: false); }, "filter:" + target, glyph));
        }
        Grid.SetRow(filters, 1);
        root.Children.Add(filters);

        IReadOnlyList<GameEntry> shown = libraryFilter switch { "" => all, "paused" => [.. all.Where(H.Resume.IsPaused)], var s => [.. all.Where(g => g.Store == s)] };
        var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 244, ItemHeight = 356, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var g in shown) wrap.Children.Add(CoverTile(g));
        var scroll = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new Thickness(34, 30, 34, 40), Margin = new Thickness(-34, -30, -34, 0) };
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);
        LibraryPage.Children.Add(root);
        Cascade(wrap.Children);
        defaultFocus = shown.Count > 0 ? "game:" + shown[0].Key : "filter:";
        if (shown.FirstOrDefault() is { } firstGame) ShowArt(firstGame);
        SetHints([("A", "BsHintOpen"), ("LB", "BsHintTabs"), ("B", "BsHintBack")]);
    }

    private Button CoverTile(GameEntry game)
    {
        var body = CoverBody(game.Name, game.CoverPath, 204, 306, SteamIdOf(game));
        if (body.Child is Grid grid)
        {
            if (H.Resume.IsPaused(game)) grid.Children.Add(Corner(SmallBadge("", T["BsPausedChip"], rose: true), HorizontalAlignment.Left, VerticalAlignment.Top));
            else if (H.Running() is { } r && Same(r.Key, game.Key)) grid.Children.Add(Corner(SmallBadge("", T["BsPlaying"], rose: true), HorizontalAlignment.Left, VerticalAlignment.Top));
        }
        var b = Focusable(body, body.CornerRadius, 1.08, () => { lastOpenedTag = "game:" + game.Key; Go(Page.Game, game, from: body); }, "game:" + game.Key, () => GameCaption(game), () => ShowArt(game));
        b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(b, game.Name);
        return b;
    }

    // ================= Game page =================
    private Border? landing;
    private void BuildGame(GameEntry game)
    {
        GamePage.Children.Clear();
        var paused = H.Resume.IsPaused(game);
        var running = H.Running() is { } r && Same(r.Key, game.Key);
        var root = new Grid { RowSpacing = 30 };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var top = new Grid { ColumnSpacing = 52, VerticalAlignment = VerticalAlignment.Center };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        var cover = CoverBody(game.Name, game.CoverPath, 260, 390, SteamIdOf(game));
        cover.Shadow = shadow; cover.Translation = new System.Numerics.Vector3(0, 0, 48);
        landing = cover;
        top.Children.Add(cover);
        var info = new StackPanel { Spacing = 18, VerticalAlignment = VerticalAlignment.Center };
        if (paused) info.Children.Add(Status("", T["BsPausedChip"]));
        else if (running) info.Children.Add(Status("", T["BsPlaying"]));
        else info.Children.Add(Eyebrow(game.Store));
        info.Children.Add(TitleArt(game.Name, () => Lotus.Infrastructure.Games.StoreArt.LogoAsync(game.Key, null), 60, 130));
        var meta = new List<string?> { game.Store, game.LastPlayed is { } last ? T.Format("BsLastPlayed", When(last)) : null, PlayedText(game) };
        if (QuickOn && H.Resume.Verdict(game) is { } v) meta.Add(T[v ? "BsResumeWorks" : "BsResumeBad"]);
        info.Children.Add(MetaLine(meta));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Margin = new Thickness(0, 10, 0, 0) };
        if (paused) actions.Children.Add(Pill("A", T["BsContinue"], true, ContinuePaused, ""));
        else if (running) actions.Children.Add(Pill("A", T["BsBackToGame"], true, () => H.BackToGame(game), ""));
        else
        {
            actions.Children.Add(Pill("A", T[H.Games.CanPrepare ? "BsPrepare" : "BsPlay"], true, () => StartGame(game), ""));
            if (H.Games.CanPrepare) actions.Children.Add(Pill("X", T["BsOpenOnly"], false, () => StartGame(game, prepare: false)));
        }
        if (paused && H.Resume.Paused is { } kept)
        {
            if (H.CanHibernate()) actions.Children.Add(Pill("X", T["BsShutdownKeep"], false, () => ConfirmShutdownKeep(kept)));
            actions.Children.Add(Pill("Y", T["BsCloseGame"], false, () => ConfirmCloseKept(kept)));
        }
        info.Children.Add(actions);
        Grid.SetColumn(info, 1);
        top.Children.Add(info);
        root.Children.Add(top);

        // Cards: the play mode (Modo PC / Modo Console), what Lotus will do, the quick pause.
        var cards = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22 };
        var modeContent = new StackPanel { Spacing = 12 };
        modeContent.Children.Add(Body(T["BsChecking"], 15, muted: true));
        cards.Children.Add(InfoCard("", T["BsPlayMode"], modeContent, 520));
        _ = FillModesAsync(game, modeContent);
        if (H.Games.CanPrepare && !paused && !running)
        {
            var plan = new StackPanel();
            plan.Children.Add(Body(T["BsChecking"], 15, muted: true));
            cards.Children.Add(InfoCard("", T["BsWillDo"], plan, 440));
            _ = FillPlanAsync(game, plan);
        }
        cards.Children.Add(InfoCard("", T["BsQuickResume"], QuickResumeCard(game), 440));
        cards.Children.Add(DiaryCard(game));
        if (SteamIdOf(game) is { } steamId) cards.Children.Add(PicturesCard(async () => (await H.Details(steamId))?.Screenshots ?? [], steamId));
        var cardScroll = new ScrollViewer { Content = cards, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, Padding = new Thickness(30), Margin = new Thickness(-30) };
        Grid.SetRow(cardScroll, 1);
        root.Children.Add(cardScroll);
        GamePage.Children.Add(root);
        Cascade(cards.Children, step: 60, start: 160);
        ShowArt(game);
        Land(cover);
        defaultFocus = "badge:A";
        SetHints([("A", "BsHintSelect"), ("X", "BsHintOpenOnly"), ("B", "BsHintBack")]);
    }

    private string PauseExplain(PauseCheck check) => check.Block switch
    {
        PauseBlock.AntiCheat => T.Format("BsPauseNoAntiCheat", check.AntiCheat ?? ""),
        PauseBlock.OnlineOnly => T["BsPauseNoOnline"],
        _ => check.CameBackBadly ? T["BsPauseWarnBad"] : T["BsPauseYes"],
    };

    // The quick pause card: what it does for this game and the on/off switch (for all games), one press away.
    private StackPanel QuickResumeCard(GameEntry game)
    {
        var stack = new StackPanel { Spacing = 14 };
        stack.Children.Add(Body(QuickOn ? PauseExplain(H.Resume.Check(game)) : T["BsQuickOffBody"], 15));
        if (QuickOn)
        {
            var tip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
            tip.Children.Add(MiddleButtonsArt(120));
            tip.Children.Add(new TextBlock { Text = T["BsMiddleButtonsShort"], FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxWidth = 260, VerticalAlignment = VerticalAlignment.Center });
            stack.Children.Add(tip);
        }
        stack.Children.Add(Toggle(T["BsQuickSwitch"], QuickOn, () => SetQuick(!QuickOn), "quick-switch"));
        return stack;
    }

    // A switch drawn for the TV: a big track with a knob, "Ligada"/"Desligada" beside it.
    private Button Toggle(string label, bool on, Action run, string tag)
    {
        var knob = new Microsoft.UI.Xaml.Shapes.Ellipse { Width = 22, Height = 22, Fill = new SolidColorBrush(on ? Microsoft.UI.Colors.White : Windows.UI.Color.FromArgb(255, 0xCD, 0xB6, 0xC3)), HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(4) };
        var track = new Border { Width = 56, Height = 30, CornerRadius = new CornerRadius(15), Background = on ? RoseGradient() : Glass, BorderBrush = on ? null : GlassEdge, BorderThickness = new Thickness(on ? 0 : 1.5), Child = knob, VerticalAlignment = VerticalAlignment.Center };
        var row = new Grid { ColumnSpacing = 14 };
        row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(new TextBlock { Text = label, FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        var state = new TextBlock { Text = T[on ? "BsOn" : "BsOff"], FontSize = 15, Foreground = on ? RoseInk : Muted, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(state, 1); row.Children.Add(state);
        Grid.SetColumn(track, 2); row.Children.Add(track);
        var body = new Border { Padding = new Thickness(18, 12, 14, 12), CornerRadius = new CornerRadius(18), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = row };
        var b = Focusable(body, body.CornerRadius, 1.03, run, tag, () => (label, T[on ? "BsOn" : "BsOff"]));
        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(b, label);
        return b;
    }

    private bool QuickOn => H.QuickResumeOn();
    private void SetQuick(bool on)
    {
        H.SetQuickResume(on);
        Sound(Microsoft.UI.Xaml.ElementSoundKind.Invoke);
        Refresh();
    }

    // Modo PC / Modo Console for this game, read from its saved plan; choosing one is confirmed first (it changes the
    // screen rate and RivaTuner when the game starts, like in "Otimizar este jogo").
    private async Task FillModesAsync(GameEntry game, StackPanel target)
    {
        BigScreenModes? modes = null;
        try { modes = await H.Modes(game); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: play modes"); }
        if (!ReferenceEquals(shownGame, game) || page != Page.Game) return;
        target.Children.Clear();
        if (modes is null) { target.Children.Add(Body(T["BsModesUnavailable"], 15, muted: true)); return; }
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        row.Children.Add(ModeButton(game, modes, PlayModes.Pc, modes.Pc));
        row.Children.Add(ModeButton(game, modes, PlayModes.Console, modes.Console));
        target.Children.Add(row);
        target.Children.Add(Body(modes.Running ? T["BsModesRunning"] : modes.Current == PlayModes.Custom ? T["BsModeCustomNow"] : T["BsModesHint"], 14, muted: true));
    }

    private Button ModeButton(GameEntry game, BigScreenModes modes, string mode, PlayModes.Plan plan)
    {
        var on = modes.Current == mode;
        var stack = new StackPanel { Spacing = 4 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new FontIcon { Glyph = mode == PlayModes.Console ? "" : "", FontSize = 16, Foreground = on ? Dark : EyebrowInk });
        head.Children.Add(new TextBlock { Text = T["PmTitle_" + mode], FontSize = 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = on ? Dark : Ink });
        stack.Children.Add(head);
        stack.Children.Add(new TextBlock { Text = T.Format("BsModeLine", plan.Hz, plan.Cap.ToString("0.##", Culture)), FontSize = 14, Foreground = on ? Dark : Muted });
        stack.Children.Add(new TextBlock { Text = on ? T["BsModeInUse"] : T["BsModeChoose"], FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = on ? Dark : RoseInk, Margin = new Thickness(0, 4, 0, 0) });
        var body = new Border { Width = 222, Padding = new Thickness(18, 14, 18, 14), CornerRadius = new CornerRadius(18), Background = on ? Ink : Glass, BorderBrush = on ? null : GlassEdge, BorderThickness = new Thickness(on ? 0 : 1), Child = stack };
        var b = Focusable(body, body.CornerRadius, 1.04, () =>
        {
            if (on) { Sound(Microsoft.UI.Xaml.ElementSoundKind.Focus); return; }
            if (modes.Running) { ShowSheet(T["BsModesRunningTitle"], T["BsModesRunning"], null, [("A", T["BsOk"], true, () => { })]); return; }
            ShowSheet(T["PmConfirmTitle_" + mode], T["PmConfirmBody"], null,
            [
                ("A", T["PmChoose"], true, async () =>
                {
                    var ok = false;
                    try { ok = await modes.Use(mode); } catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: use play mode"); }
                    Serilog.Log.Information("Big screen: play mode {Mode} for {Game} → {Ok}", mode, game.Name, ok);
                    UiSound.Play(ok ? UiSound.Cue.Done : UiSound.Cue.Fail);
                    if (!ok) ShowSheet(T["BsModeFailedTitle"], H.Games.PresentationStatus is { Length: > 0 } s ? s : T["BsModeFailed"], null, [("A", T["BsOk"], true, () => { })]);
                    else if (page == Page.Game) { focusTag = "mode:" + mode; Refresh(keepFocus: false); }
                }),
                ("B", T["BsCancel"], false, () => { }),
            ], eyebrow: game.Name);
        }, "mode:" + mode, () => (T["PmTitle_" + mode], T.Format("BsModeLine", plan.Hz, plan.Cap.ToString("0.##", Culture))));
        AutomationProperties.SetName(b, T["PmTitle_" + mode]);
        return b;
    }

    private async Task FillPlanAsync(GameEntry game, StackPanel target)
    {
        PlayPlan? plan = null;
        try { plan = await H.Games.PlanPlayAsync(H.Games.CardFor(game)); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: play plan"); }
        if (!ReferenceEquals(shownGame, game) || page != Page.Game) return;
        target.Children.Clear();
        var pending = plan?.Steps.Where(s => !s.AlreadyApplied).ToList() ?? [];
        if (plan is null) target.Children.Add(Body(T["BsPlanUnavailable"], 15, muted: true));
        else if (pending.Count == 0) target.Children.Add(CheckLine(T["BsReady"]));
        else
        {
            foreach (var s in pending.Take(4)) target.Children.Add(CheckLine(s.Title + ": " + s.To));
            target.Children.Add(Body(T["BsWillUndo"], 14, muted: true));
        }
    }
}
