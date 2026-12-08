using System.Globalization;
using Lotus.Core;
using Lotus.Core.Games;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;
using Windows.UI;

namespace Lotus.App.Controls;

// What the big-screen mode needs from the app: the library, the quick resume engine and the actions that touch the
// game (Windows side). Everything is decided here and confirmed on screen before anything changes.
public sealed class BigScreenHost
{
    public required ITextCatalog Text { get; init; }
    public required GamesViewModel Games { get; init; }
    public required QuickResume Resume { get; init; }
    public required Func<GameEntry?> Running { get; init; }            // library game running now (latest check)
    public required Func<DateTimeOffset?> RunningSince { get; init; }  // when this session started
    public required Action Exit { get; init; }
    public required Func<GameEntry, FreezeResult> Pause { get; init; } // freezes and records the pause
    public required Func<bool> Continue { get; init; }                 // lets the paused game run again, in front
    public required Action<GameEntry> BackToGame { get; init; }
    public required Action<GameEntry> CloseGame { get; init; }
    public required Func<(double Used, double Total)?> Memory { get; init; }
    public required Func<bool> Animate { get; init; }   // the opening animation (not when opened from a game)
    public required Func<bool> Motion { get; init; }    // background motion allowed (Reduce motion off, Windows or the player allow it)
}

public sealed partial class BigScreenView : UserControl
{
    private BigScreenHost? host;
    private enum Page { Home, Library, Game }
    private Page page = Page.Home, beforeGame = Page.Home;
    private GameEntry? shownGame;
    private string libraryFilter = "";
    private Action? sheetCancel;
    private bool keepFilterFocus;
    private Button? preferredFocus; // where focus lands when a page opens (the library starts on its first game)
    private readonly Dictionary<string, string?> art = new(StringComparer.OrdinalIgnoreCase);
    private string? backdropKey;
    private bool backdropOnA;
    private int artToken;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? clockTimer;
    private static readonly SolidColorBrush Ink = new(Color.FromArgb(255, 0xF6, 0xEA, 0xF0)), Muted = new(Color.FromArgb(255, 0xCD, 0xB6, 0xC3)),
        Eyebrow = new(Color.FromArgb(255, 0xE9, 0xA9, 0xC6)), Glass = new(Color.FromArgb(0x1A, 255, 255, 255)), GlassEdge = new(Color.FromArgb(0x26, 255, 255, 255)),
        FocusEdge = new(Colors.White), Dark = new(Color.FromArgb(255, 0x2A, 0x14, 0x24));

    public BigScreenView() => InitializeComponent();
    public bool IsOpen => Visibility == Visibility.Visible;
    public bool SheetOpen => SheetLayer.Visibility == Visibility.Visible;

    public void Initialize(BigScreenHost value)
    {
        host = value;
        value.Resume.Changed += (_, _) => DispatcherQueue.TryEnqueueSafe(() => { if (IsOpen && !SheetOpen) Refresh(); });
    }
    private BigScreenHost H => host!;
    private ITextCatalog T => H.Text;

    // ---------------- Open / close ----------------
    public void Open()
    {
        if (host is null) return;
        Visibility = Visibility.Visible;
        clockTimer ??= CreateClock();
        clockTimer.Start(); UpdateClock();
        page = Page.Home; Refresh();
        active = true; UpdateCosmos();
        // Take the focus at once: the title-bar icon's focus ring must not stay drawn over the opening animation.
        IsTabStop = true; UseSystemFocusVisuals = false; Focus(FocusState.Programmatic);
        if (H.Animate()) PlayOpening(); else { Opening.Visibility = Visibility.Collapsed; Shell.Opacity = 1; ShellMove.Y = 0; FocusFirst(); }
    }

    public void Close()
    {
        clockTimer?.Stop();
        Motion.StopFrames(this);
        Cosmos.SetAnimating(false);
        CloseSheet();
        Visibility = Visibility.Collapsed;
        BackdropA.Source = null; BackdropB.Source = null; backdropKey = null; // images go back to Windows
        HomePage.Children.Clear(); LibraryPage.Children.Clear(); GamePage.Children.Clear();
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateClock()
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromSeconds(20);
        t.Tick += (_, _) => UpdateClock();
        return t;
    }
    private void UpdateClock() => Clock.Text = DateTime.Now.ToString("HH:mm", CultureInfo.CurrentCulture);
    // Lotus in front or not: the universe only moves while the player can see it.
    private bool active;
    public void SetActive(bool value) { active = value; UpdateCosmos(); }
    private void UpdateCosmos() => Cosmos.SetAnimating(IsOpen && active && host is not null && H.Motion());

    public void SetPad(bool connected) => PadStatus.Text = T[connected ? "BsPadOn" : "BsPadOff"];

    // The flower opens in the middle of the screen, a rosé glow blooms out of it and the big screen rises behind.
    private void PlayOpening()
    {
        Opening.Visibility = Visibility.Visible; Opening.Opacity = 1;
        Shell.Opacity = 0; ShellMove.Y = 46;
        const double total = 1250;
        Motion.OnFrames(this, ms =>
        {
            var p = Math.Min(1, ms / total);
            double Part(double from, double to) => Math.Clamp((p - from) / (to - from), 0, 1);
            var bloom = Motion.EaseOutCubic(Part(0, 0.45));
            OpeningFlower.Opacity = bloom; FlowerScale.ScaleX = FlowerScale.ScaleY = 0.35 + 0.75 * bloom; FlowerScale.Rotation = -18 * (1 - bloom);
            OpeningWord.Opacity = Motion.EaseOutCubic(Part(0.18, 0.5)) * (1 - Part(0.62, 0.8));
            var glow = Part(0.25, 0.85);
            Glow.Opacity = glow <= 0 ? 0 : 0.95 * (1 - glow); GlowScale.ScaleX = GlowScale.ScaleY = 0.3 + 7 * Motion.EaseOutCubic(glow);
            var reveal = Motion.EaseOutCubic(Part(0.55, 1));
            Opening.Opacity = 1 - Part(0.6, 0.9);
            Shell.Opacity = reveal; ShellMove.Y = 46 * (1 - reveal);
            if (p < 1) return true;
            Opening.Visibility = Visibility.Collapsed;
            FocusFirst();
            return false;
        });
    }

    // ---------------- Pages ----------------
    public void Refresh()
    {
        if (host is null || !IsOpen) return;
        BuildTabs();
        HomePage.Visibility = page == Page.Home ? Visibility.Visible : Visibility.Collapsed;
        LibraryPage.Visibility = page == Page.Library ? Visibility.Visible : Visibility.Collapsed;
        GamePage.Visibility = page == Page.Game ? Visibility.Visible : Visibility.Collapsed;
        switch (page)
        {
            case Page.Home: BuildHome(); break;
            case Page.Library: BuildLibrary(); break;
            case Page.Game: if (shownGame is { } g) BuildGame(g); break;
        }
    }

    private void Go(Page next, GameEntry? game = null)
    {
        if (next == Page.Game) { beforeGame = page == Page.Game ? beforeGame : page; shownGame = game; }
        if (next != page) Cosmos.Nudge(next == Page.Home ? -2.5f : 2.5f, next == Page.Game ? 1.5f : 0);
        page = next;
        Refresh();
        FocusSoon();
    }

    private void BuildTabs()
    {
        Tabs.Children.Clear();
        Tabs.Children.Add(Badge("LB", outline: true));
        foreach (var (target, key) in new[] { (Page.Home, "BsHome"), (Page.Library, "BsLibrary") })
        {
            var on = page == target || (page == Page.Game && beforeGame == target);
            var label = new TextBlock { Text = T[key], FontSize = 16, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = on ? Dark : Muted };
            var pill = new Border { Padding = new Thickness(20, 8, 20, 8), CornerRadius = new CornerRadius(999), Background = on ? Ink : null, Child = label };
            var b = Bare(pill, () => Go(target)); b.IsTabStop = false;
            Tabs.Children.Add(b);
        }
        Tabs.Children.Add(Badge("RB", outline: true));
    }

    private IReadOnlyList<GameEntry> Library() => [.. H.Games.InstalledGames().Where(g => g.CanLaunch)
        .OrderByDescending(g => H.Resume.IsPaused(g)).ThenByDescending(g => g.LastPlayed ?? DateTimeOffset.MinValue).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)];

    private void BuildHome()
    {
        HomePage.Children.Clear();
        var games = Library();
        var root = new Grid { RowSpacing = 26 };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var paused = H.Resume.Paused;
        var running = H.Running();
        GameEntry? heroGame = paused is { } p ? games.FirstOrDefault(g => Same(g.Key, p.GameKey)) : running ?? games.FirstOrDefault();
        if (paused is not null) root.Children.Add(PausedHero(paused, heroGame));
        else if (running is not null) root.Children.Add(RunningHero(running));
        else if (heroGame is not null) root.Children.Add(LastPlayedHero(heroGame));
        else root.Children.Add(EmptyHero());

        if (games.Count > 0)
        {
            var shelf = new StackPanel { Spacing = 12 };
            shelf.Children.Add(Label(T["BsYourGames"]));
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Padding = new Thickness(6) };
            foreach (var g in games.Take(10)) row.Children.Add(Tile(g, 238, 134, wide: true));
            shelf.Children.Add(new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, Margin = new Thickness(-6) });
            Grid.SetRow(shelf, 1);
            root.Children.Add(shelf);
        }
        HomePage.Children.Add(root);
        if (heroGame is not null) ShowBackdrop(heroGame);
        SetHints(paused is not null ? [("A", "BsContinue"), ("Y", "BsCloseGame"), ("B", "BsHintExit")] : [("A", "BsHintSelect"), ("LB", "BsHintTabs"), ("B", "BsHintExit")]);
    }

    private FrameworkElement PausedHero(PausedGame paused, GameEntry? game)
    {
        var chips = new List<(string Text, bool Rose)> { (T.Format("BsPausedFor", Ago(paused.Since)), true) };
        if (paused.MemoryBytes is { } bytes) chips.Add((T.Format("BsMemoryUsed", QuickResume.Gigabytes(bytes, Culture)), false));
        var actions = new List<UIElement>
        {
            Cta("A", T["BsContinue"], primary: true, run: ContinuePaused),
            Cta("Y", T["BsCloseGame"], primary: false, run: () => ConfirmClose(paused.Name, () => H.Resume.Close())),
        };
        return Hero(game, T["BsContinueEyebrow"], paused.Name, chips, T["BsPausedBody"], actions);
    }

    private FrameworkElement RunningHero(GameEntry game)
    {
        var chips = new List<(string, bool)> { (T["BsPlaying"], true) };
        if (H.RunningSince() is { } since) chips.Add((T.Format("BsSession", Duration(DateTimeOffset.Now - since)), false));
        var actions = new List<UIElement> { Cta("A", T["BsBackToGame"], primary: true, run: () => H.BackToGame(game)) };
        var check = H.Resume.Check(game);
        actions.Add(Cta("X", T["BsPauseHere"], primary: false, run: () => PauseFlow(game)));
        actions.Add(Cta("Y", T["BsCloseGame"], primary: false, run: () => ConfirmClose(game.Name, () => H.CloseGame(game))));
        return Hero(game, T["BsPlaying"], game.Name, chips, check.CanPause ? T["BsRunningBody"] : T["BsRunningNoPause"], actions);
    }

    private FrameworkElement LastPlayedHero(GameEntry game)
    {
        var chips = new List<(string, bool)> { (game.Store, false) };
        if (game.LastPlayed is { } last) chips.Add((T.Format("BsLastPlayed", When(last)), false));
        var actions = new List<UIElement>
        {
            Cta("A", T[H.Games.CanPrepare ? "BsPrepare" : "BsPlay"], primary: true, run: () => StartGame(game)),
            Cta("Y", T["BsDetails"], primary: false, run: () => Go(Page.Game, game)),
        };
        return Hero(game, T["BsLastEyebrow"], game.Name, chips, T["BsComboHint"], actions);
    }

    private FrameworkElement EmptyHero() => Hero(null, T["BsHome"], T["BsEmptyTitle"], [], T["BsEmpty"], []);

    private Border Hero(GameEntry? game, string eyebrow, string title, IReadOnlyList<(string Text, bool Rose)> chips, string body, IReadOnlyList<UIElement> actions, double? height = null)
    {
        // The art never sizes the card (a tall cover would push everything off screen): fixed height or the row's star.
        var card = new Border { CornerRadius = new CornerRadius(26), BorderBrush = GlassEdge, BorderThickness = new Thickness(1), MinHeight = 330 };
        if (height is { } h) card.Height = h;
        var grid = new Grid();
        // The art fades out to the left into the universe (no solid panel): the text sits on the night sky.
        if (game is not null) { var art = ArtImage(game, wide: true); art.Opacity = 0.9; grid.Children.Add(art); }
        grid.Children.Add(new Border { Background = Fade(0xC8, 0x70, 0x00) });
        var text = new StackPanel { Spacing = 14, Padding = new Thickness(46, 40, 46, 40), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(Label(eyebrow));
        text.Children.Add(new TextBlock { Text = title, FontSize = 48, FontWeight = FontWeights.Bold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis });
        if (chips.Count > 0)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            foreach (var (t, rose) in chips) row.Children.Add(Chip(t, rose));
            text.Children.Add(row);
        }
        text.Children.Add(new TextBlock { Text = body, FontSize = 16, Foreground = Muted, TextWrapping = TextWrapping.Wrap, LineHeight = 24, Margin = new Thickness(0, 0, 0, 8) });
        if (actions.Count > 0)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
            foreach (var a in actions) row.Children.Add(a);
            text.Children.Add(row);
        }
        grid.Children.Add(text);
        card.Child = grid;
        return card;
    }

    private void BuildLibrary()
    {
        LibraryPage.Children.Clear();
        preferredFocus = null;
        var all = Library();
        var root = new Grid { RowSpacing = 22 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var options = new List<(string Id, string Label)> { ("", T.Format("BsAll", all.Count)) };
        foreach (var s in all.Select(g => g.Store).Distinct().OrderBy(s => Array.IndexOf(GameStores.All, s))) options.Add((s, s));
        if (H.Resume.Paused is not null) options.Add(("paused", T["BsPausedFilter"]));
        if (!options.Any(o => o.Id == libraryFilter)) libraryFilter = "";
        foreach (var (id, label) in options)
        {
            var on = id == libraryFilter;
            var chip = new Border { Padding = new Thickness(18, 9, 18, 9), CornerRadius = new CornerRadius(999), Background = on ? Ink : Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = label, FontSize = 15, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal, Foreground = on ? Dark : Ink } };
            var target = id;
            var b = Bare(chip, () => { libraryFilter = target; keepFilterFocus = true; Refresh(); FocusFirst(); });
            b.Tag = "filter:" + target;
            Focusable(b, chip, 1.04);
            filters.Children.Add(b);
        }
        root.Children.Add(filters);
        IReadOnlyList<GameEntry> shown = libraryFilter switch { "" => all, "paused" => [.. all.Where(H.Resume.IsPaused)], var s => [.. all.Where(g => g.Store == s)] };
        var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 196, ItemHeight = 272 };
        foreach (var g in shown) wrap.Children.Add(Tile(g, 176, 252, wide: false));
        preferredFocus = wrap.Children.OfType<Button>().FirstOrDefault();
        var scroll = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new Thickness(6), Margin = new Thickness(-6) };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        LibraryPage.Children.Add(root);
        SetHints([("A", "BsHintSelect"), ("LB", "BsHintTabs"), ("B", "BsHintExit")]);
    }

    private void BuildGame(GameEntry game)
    {
        GamePage.Children.Clear();
        var paused = H.Resume.IsPaused(game);
        var running = H.Running() is { } r && Same(r.Key, game.Key);
        var chips = new List<(string, bool)> { (game.Store, false) };
        if (paused) chips.Add((T["BsPausedChip"], true));
        else if (running) chips.Add((T["BsPlaying"], true));
        if (game.LastPlayed is { } last) chips.Add((T.Format("BsLastPlayed", When(last)), false));
        if (H.Resume.Verdict(game) is { } v) chips.Add((T[v ? "BsResumeWorks" : "BsResumeBad"], false));
        var actions = new List<UIElement>();
        if (paused) actions.Add(Cta("A", T["BsContinue"], true, ContinuePaused));
        else if (running) actions.Add(Cta("A", T["BsBackToGame"], true, () => H.BackToGame(game)));
        else
        {
            actions.Add(Cta("A", T[H.Games.CanPrepare ? "BsPrepare" : "BsPlay"], true, () => StartGame(game)));
            if (H.Games.CanPrepare) actions.Add(Cta("X", T["BsOpenOnly"], false, () => StartGame(game, prepare: false)));
        }
        var hero = Hero(game, game.Store, game.Name, chips, "", actions, height: 540);
        var grid = new Grid { RowSpacing = 22 };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(hero);
        var info = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        var plan = new StackPanel { Spacing = 8 };
        var planCard = GlassCard(plan, 520);
        if (H.Games.CanPrepare && !paused && !running)
        {
            plan.Children.Add(Label(T["BsWillDo"]));
            plan.Children.Add(new TextBlock { Text = T["BsChecking"], Foreground = Muted, FontSize = 15 });
            info.Children.Add(planCard);
            _ = FillPlanAsync(game, plan);
        }
        var pause = new StackPanel { Spacing = 8 };
        pause.Children.Add(Label(T["BsQuickResume"]));
        var check = H.Resume.Check(game);
        pause.Children.Add(new TextBlock { Text = PauseExplain(check), Foreground = Ink, FontSize = 15, TextWrapping = TextWrapping.Wrap, LineHeight = 22 });
        info.Children.Add(GlassCard(pause, 520));
        Grid.SetRow(info, 1);
        grid.Children.Add(info);
        GamePage.Children.Add(grid);
        ShowBackdrop(game);
        SetHints([("A", "BsHintSelect"), ("B", "BsHintBack")]);
    }

    private string PauseExplain(PauseCheck check) => check.Block switch
    {
        PauseBlock.AntiCheat => T.Format("BsPauseNoAntiCheat", check.AntiCheat ?? ""),
        PauseBlock.OnlineOnly => T["BsPauseNoOnline"],
        _ => check.CameBackBadly ? T["BsPauseWarnBad"] : T["BsPauseYes"],
    };

    private async Task FillPlanAsync(GameEntry game, StackPanel target)
    {
        PlayPlan? plan = null;
        try { plan = await H.Games.PlanPlayAsync(H.Games.CardFor(game)); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: play plan"); }
        if (!ReferenceEquals(shownGame, game) || page != Page.Game) return;
        while (target.Children.Count > 1) target.Children.RemoveAt(1);
        var pending = plan?.Steps.Where(s => !s.AlreadyApplied).ToList() ?? [];
        if (plan is null) target.Children.Add(new TextBlock { Text = T["BsPlanUnavailable"], Foreground = Muted, FontSize = 15, TextWrapping = TextWrapping.Wrap });
        else if (pending.Count == 0) target.Children.Add(new TextBlock { Text = T["BsReady"], Foreground = Ink, FontSize = 15, TextWrapping = TextWrapping.Wrap });
        else
        {
            foreach (var s in pending.Take(5)) target.Children.Add(new TextBlock { Text = "✓  " + s.Title + ": " + s.To, Foreground = Ink, FontSize = 15, TextWrapping = TextWrapping.Wrap });
            target.Children.Add(new TextBlock { Text = T["BsWillUndo"], Foreground = Muted, FontSize = 14, TextWrapping = TextWrapping.Wrap });
        }
    }

    // ---------------- Actions ----------------
    private void StartGame(GameEntry game, bool prepare = true)
    {
        if (H.Resume.Paused is { } paused && !Same(paused.GameKey, game.Key))
        {
            var memory = paused.MemoryBytes is { } b ? QuickResume.Gigabytes(b, Culture) : "?";
            ShowSheet(T.Format("BsAnotherPausedTitle", paused.Name), T.Format("BsAnotherPausedBody", paused.Name, memory, game.Name), null,
            [
                ("A", T["BsClosePausedAndPlay"], true, () => { H.Resume.Close(); Launch(game, prepare); }),
                ("X", T["BsPlayAnyway"], false, () => Launch(game, prepare)),
                ("B", T["BsCancel"], false, () => { }),
            ]);
            return;
        }
        Launch(game, prepare);
    }

    private async void Launch(GameEntry game, bool prepare)
    {
        var vm = H.Games;
        try
        {
            if (!prepare || !vm.CanPrepare) { vm.Play(game); return; }
            if (await vm.PlanPlayAsync(vm.CardFor(game)) is not { } plan) { vm.Play(game); return; }
            // The game page listed the changes and the button said "Preparar e jogar": that is the confirmation.
            await vm.PlayAsync(plan, applyProfile: true, precompile: false);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: launch"); }
    }

    private void ContinuePaused()
    {
        if (H.Continue()) return;
        ShowSheet(T["BsGoneTitle"], T["BsGone"], null, [("A", T["BsOk"], true, () => { })]);
    }

    private void ConfirmClose(string name, Action close) =>
        ShowSheet(T.Format("BsCloseTitle", name), T["BsCloseBody"], null,
        [
            ("A", T["BsCloseGame"], true, () => { close(); Refresh(); FocusFirst(); }),
            ("B", T["BsCancel"], false, () => { }),
        ]);

    // From the home hero or the in-game menu: freeze the game where it is.
    private void PauseFlow(GameEntry game)
    {
        var check = H.Resume.Check(game);
        if (!check.CanPause) { ShowBlocked(game, check); return; }
        var result = H.Pause(game);
        if (result == FreezeResult.Ok) { CloseSheet(); page = Page.Home; Refresh(); FocusFirst(); return; }
        ShowSheet(T["BsPauseFailedTitle"], T[result == FreezeResult.AccessDenied ? "BsPauseAdmin" : "BsPauseFailed"], null, [("A", T["BsOk"], true, () => { })]);
    }

    private void ShowBlocked(GameEntry game, PauseCheck check)
    {
        var body = check.Block switch
        {
            PauseBlock.AntiCheat => T.Format("BsBlockedAntiCheat", check.AntiCheat ?? ""),
            PauseBlock.OnlineOnly => T["BsBlockedOnline"],
            PauseBlock.AnotherPaused => T.Format("BsBlockedAnother", H.Resume.Paused?.Name ?? ""),
            _ => T["BsPauseFailed"],
        };
        ShowSheet(T["BsBlockedTitle"], body, null,
        [
            ("A", T["BsBackToGame"], true, () => H.BackToGame(game)),
            ("Y", T["BsCloseGame"], false, () => ConfirmClose(game.Name, () => H.CloseGame(game))),
            ("B", T["BsCancel"], false, () => { }),
        ], eyebrow: game.Name);
    }

    // Opened by View + Menu during a game (or the Lotus menu while a game runs).
    public void ShowInGameMenu(GameEntry game, GameEntry? askVerdictFor = null)
    {
        if (host is null) return;
        if (askVerdictFor is { } asked && H.Resume.Verdict(asked) is null)
        {
            ShowSheet(T.Format("BsVerdictTitle", asked.Name), T["BsVerdictBody"], null,
            [
                ("A", T["BsVerdictGood"], true, () => { H.Resume.SetVerdict(asked, true); ShowInGameMenu(game); }),
                ("X", T["BsVerdictBad"], false, () => { H.Resume.SetVerdict(asked, false); ShowInGameMenu(game); }),
                ("B", T["BsLater"], false, () => ShowInGameMenu(game)),
            ], eyebrow: T["BsQuickResume"]);
            return;
        }
        var check = H.Resume.Check(game);
        if (!check.CanPause && check.Block != PauseBlock.AnotherPaused) { ShowBlocked(game, check); return; }
        var extra = new StackPanel { Spacing = 10 };
        if (H.Memory() is { } m)
        {
            extra.Children.Add(Label(T["BsPcMemory"]));
            var line = new Grid();
            line.Children.Add(new TextBlock { Text = T.Format("BsMemoryOf", m.Used.ToString("0.0", Culture), m.Total.ToString("0", Culture)), Foreground = Ink, FontSize = 15 });
            line.Children.Add(new TextBlock { Text = T.Format("BsMemoryFree", Math.Max(0, m.Total - m.Used).ToString("0.0", Culture)), Foreground = Muted, FontSize = 15, HorizontalAlignment = HorizontalAlignment.Right });
            extra.Children.Add(line);
            var bar = new Grid { Height = 8, CornerRadius = new CornerRadius(4), Background = Glass };
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Clamp(m.Used / m.Total, 0.02, 1), GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Clamp(1 - m.Used / m.Total, 0, 1), GridUnitType.Star) });
            bar.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = RoseGradient() });
            extra.Children.Add(bar);
        }
        extra.Children.Add(Warning(T["BsBeforePause"], check.CameBackBadly ? T["BsBeforePauseBad"] : T["BsBeforePauseBody"]));
        var actions = new List<(string, string, bool, Action)>();
        if (check.Block == PauseBlock.AnotherPaused) extra.Children.Insert(0, Warning(T["BsBlockedTitle"], T.Format("BsBlockedAnother", H.Resume.Paused?.Name ?? "")));
        else actions.Add(("A", T["BsPauseAndBack"], true, () => PauseFlow(game)));
        actions.Add(("X", T["BsBackToGame"], check.Block == PauseBlock.AnotherPaused, () => H.BackToGame(game)));
        actions.Add(("Y", T["BsCloseGame"], false, () => ConfirmClose(game.Name, () => H.CloseGame(game))));
        actions.Add(("B", T["BsSeeLotus"], false, () => { }));
        var since = H.RunningSince() is { } s ? T.Format("BsSession", Duration(DateTimeOffset.Now - s)) : null;
        ShowSheet(game.Name, since ?? "", extra, actions, eyebrow: T["BsPlaying"]);
    }

    // ---------------- Sheet ----------------
    private void ShowSheet(string title, string body, UIElement? extra, IReadOnlyList<(string Badge, string Label, bool Primary, Action Run)> actions, string? eyebrow = null)
    {
        SheetContent.Children.Clear();
        if (eyebrow is { Length: > 0 }) SheetContent.Children.Add(Label(eyebrow));
        SheetContent.Children.Add(new TextBlock { Text = title, FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
        if (body.Length > 0) SheetContent.Children.Add(new TextBlock { Text = body, FontSize = 16, Foreground = Muted, TextWrapping = TextWrapping.Wrap, LineHeight = 25 });
        if (extra is not null) SheetContent.Children.Add(extra);
        var list = new StackPanel { Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        sheetCancel = null;
        foreach (var (badge, label, primary, run) in actions)
        {
            var act = run;
            if (badge == "B") { sheetCancel = () => { CloseSheet(); act(); }; continue; } // B is "back": shown in the hints, not as a big button
            list.Children.Add(Cta(badge, label, primary, () => { CloseSheet(); act(); }, stretch: true));
        }
        SheetContent.Children.Add(list);
        sheetCancel ??= CloseSheet;
        SheetLayer.Visibility = Visibility.Visible;
        SheetLayer.Opacity = 0; SheetMove.Y = 30;
        Motion.OnFrames(SheetLayer, ms =>
        {
            var p = Math.Min(1, ms / 260);
            var e = Motion.EaseOutCubic(p);
            SheetLayer.Opacity = e; SheetMove.Y = 30 * (1 - e);
            return p < 1;
        });
        SetHints([("A", "BsHintSelect"), ("B", "BsHintBack")]);
        FocusFirst();
    }

    private void CloseSheet()
    {
        if (SheetLayer.Visibility != Visibility.Visible) return;
        Motion.StopFrames(SheetLayer);
        SheetLayer.Visibility = Visibility.Collapsed;
        sheetCancel = null;
        SheetContent.Children.Clear();
        if (IsOpen) { Refresh(); FocusFirst(); }
    }

    // ---------------- Input ----------------
    public void HandlePad(PadCommand command)
    {
        if (!IsOpen || Opening.Visibility == Visibility.Visible) return;
        switch (command)
        {
            case PadCommand.Up: Move(FocusNavigationDirection.Up); break;
            case PadCommand.Down: Move(FocusNavigationDirection.Down); break;
            case PadCommand.Left: Move(FocusNavigationDirection.Left); break;
            case PadCommand.Right: Move(FocusNavigationDirection.Right); break;
            case PadCommand.Accept: InvokeFocused(); break;
            case PadCommand.Back: Back(); break;
            case PadCommand.Option: InvokeBadge("Y"); break;
            case PadCommand.Secondary: InvokeBadge("X"); break;
            case PadCommand.TabLeft: if (!SheetOpen) Go(Page.Home); break;
            case PadCommand.TabRight: if (!SheetOpen) Go(Page.Library); break;
            case PadCommand.Menu: break;
        }
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        PadCommand? c = e.Key switch
        {
            VirtualKey.Up => PadCommand.Up, VirtualKey.Down => PadCommand.Down, VirtualKey.Left => PadCommand.Left, VirtualKey.Right => PadCommand.Right,
            VirtualKey.Escape or VirtualKey.Back => PadCommand.Back, VirtualKey.PageUp => PadCommand.TabLeft, VirtualKey.PageDown => PadCommand.TabRight,
            // Gamepad keys arrive here too when Windows forwards them (XInput is the main path).
            VirtualKey.GamepadDPadUp or VirtualKey.GamepadLeftThumbstickUp => PadCommand.Up, VirtualKey.GamepadDPadDown or VirtualKey.GamepadLeftThumbstickDown => PadCommand.Down,
            VirtualKey.GamepadDPadLeft or VirtualKey.GamepadLeftThumbstickLeft => PadCommand.Left, VirtualKey.GamepadDPadRight or VirtualKey.GamepadLeftThumbstickRight => PadCommand.Right,
            _ => null,
        };
        if (c is null) return;
        e.Handled = true;
        HandlePad(c.Value);
    }

    private void Back()
    {
        if (SheetOpen) { sheetCancel?.Invoke(); return; }
        if (page == Page.Game) { Go(beforeGame); return; }
        host?.Exit();
    }

    private DependencyObject SearchRoot => SheetOpen ? SheetContent : Pages;
    // Console-like moves: Left/Right stay in the same row (the hero's buttons, a shelf of games) and Up/Down stay in the
    // same column band when they can; otherwise the nearest target in that direction wins.
    private void Move(FocusNavigationDirection direction)
    {
        if (FocusManager.GetFocusedElement(XamlRoot) is not Button current || !IsInside(current, SearchRoot)) { FocusFirst(); return; }
        try
        {
            var from = Bounds(current);
            var horizontal = direction is FocusNavigationDirection.Left or FocusNavigationDirection.Right;
            Button? best = null; var bestScore = double.MaxValue;
            foreach (var b in Descendants(SearchRoot).OfType<Button>())
            {
                if (ReferenceEquals(b, current) || !b.IsTabStop || !b.IsEnabled || b.ActualWidth <= 0) continue;
                var to = Bounds(b);
                double along, across; bool overlap;
                switch (direction)
                {
                    case FocusNavigationDirection.Right:
                        if (to.Left < from.Left + from.Width / 2) continue;
                        along = to.Left - from.Right; across = Center(to).Y - Center(from).Y; overlap = to.Top < from.Bottom && to.Bottom > from.Top; break;
                    case FocusNavigationDirection.Left:
                        if (to.Right > from.Right - from.Width / 2) continue;
                        along = from.Left - to.Right; across = Center(to).Y - Center(from).Y; overlap = to.Top < from.Bottom && to.Bottom > from.Top; break;
                    case FocusNavigationDirection.Down:
                        if (to.Top < from.Top + from.Height / 2) continue;
                        along = to.Top - from.Bottom; across = Center(to).X - Center(from).X; overlap = to.Left < from.Right && to.Right > from.Left; break;
                    default:
                        if (to.Bottom > from.Bottom - from.Height / 2) continue;
                        along = from.Top - to.Bottom; across = Center(to).X - Center(from).X; overlap = to.Left < from.Right && to.Right > from.Left; break;
                }
                var score = (overlap ? 0 : 100000) + Math.Max(0, along) + Math.Abs(across) * (horizontal ? 2 : 0.5);
                if (score < bestScore) { bestScore = score; best = b; }
            }
            if (best is null) return;
            best.Focus(FocusState.Keyboard);
            var d = direction switch { FocusNavigationDirection.Left => (-1f, 0f), FocusNavigationDirection.Right => (1f, 0f), FocusNavigationDirection.Up => (0f, -1f), _ => (0f, 1f) };
            Cosmos.Nudge(d.Item1, d.Item2);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen focus move"); }
    }
    private Windows.Foundation.Rect Bounds(FrameworkElement e) => e.TransformToVisual(Root).TransformBounds(new Windows.Foundation.Rect(0, 0, e.ActualWidth, e.ActualHeight));
    private static Windows.Foundation.Point Center(Windows.Foundation.Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private void InvokeFocused()
    {
        if (FocusManager.GetFocusedElement(XamlRoot) is Button b && IsInside(b, SearchRoot)) new ButtonAutomationPeer(b).Invoke();
        else FocusFirst();
    }

    // X / Y run the visible action showing that badge (the hero's or the sheet's), like the hints say.
    private void InvokeBadge(string badge)
    {
        var target = Descendants(SearchRoot).OfType<Button>().FirstOrDefault(b => Equals(b.Tag, "badge:" + badge) && b.Visibility == Visibility.Visible);
        if (target is not null) new ButtonAutomationPeer(target).Invoke();
    }

    // New page elements join the visual tree on the next layout pass: focus after it.
    private void FocusSoon() => DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FocusFirst);

    public void FocusFirst()
    {
        if (!IsOpen) return;
        if (!SheetOpen && page == Page.Library)
        {
            // After a filter change the chip keeps the focus; otherwise the first game.
            var chip = Descendants(Pages).OfType<Button>().FirstOrDefault(b => Equals(b.Tag, "filter:" + libraryFilter));
            var target = keepFilterFocus ? chip : preferredFocus ?? chip;
            keepFilterFocus = false;
            if (target is not null) { target.Focus(FocusState.Keyboard); return; }
        }
        var first = Descendants(SearchRoot).OfType<Button>().FirstOrDefault(b => b.IsTabStop && b.Visibility == Visibility.Visible && b.IsEnabled);
        first?.Focus(FocusState.Keyboard);
    }

    private static bool IsInside(DependencyObject element, DependencyObject root)
    {
        for (var e = element; e is not null; e = VisualTreeHelper.GetParent(e)) if (ReferenceEquals(e, root)) return true;
        return false;
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var queue = new Queue<DependencyObject>(); queue.Enqueue(root);
        while (queue.Count > 0)
        {
            var e = queue.Dequeue(); yield return e;
            if (e is UIElement { Visibility: Visibility.Collapsed } && !ReferenceEquals(e, root)) continue;
            var n = VisualTreeHelper.GetChildrenCount(e);
            for (var i = 0; i < n; i++) queue.Enqueue(VisualTreeHelper.GetChild(e, i));
        }
    }

    // ---------------- Building blocks ----------------
    private static CultureInfo Culture => CultureInfo.CurrentCulture;
    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private Button Tile(GameEntry game, double width, double height, bool wide)
    {
        var frame = new Border { Width = width, Height = height, CornerRadius = new CornerRadius(16), BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Background = new SolidColorBrush(Color.FromArgb(255, 0x2A, 0x18, 0x2A)) };
        var grid = new Grid();
        grid.Children.Add(new TextBlock { Text = GamesViewModel.Initials(game.Name), FontFamily = new FontFamily("Georgia"), FontSize = 40, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        grid.Children.Add(ArtImage(game, wide));
        grid.Children.Add(new Border { Background = Fade(0x00, 0x66, 0xF5, vertical: true) }); // the name stays readable over logos in the art
        grid.Children.Add(new TextBlock { Text = game.Name, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(14, 0, 14, 12), VerticalAlignment = VerticalAlignment.Bottom });
        if (H.Resume.IsPaused(game)) grid.Children.Add(new Border { Margin = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Child = Chip("⏸ " + T["BsPausedChip"], true, small: true) });
        frame.Child = grid;
        var b = Bare(frame, () => Go(Page.Game, game));
        AutomationProperties.SetName(b, game.Name);
        Focusable(b, frame, 1.06, () => ShowBackdrop(game));
        return b;
    }

    private Image ArtImage(GameEntry game, bool wide)
    {
        var image = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (!wide) { image.Source = Source(game.CoverPath, 360); return image; }
        var token = game.Key;
        _ = SetWideAsync(image, game, token);
        return image;
    }

    private async Task SetWideAsync(Image image, GameEntry game, string token)
    {
        var path = await WideArtAsync(game);
        image.Source = Source(path ?? game.CoverPath, 1280);
    }

    private async Task<string?> WideArtAsync(GameEntry game)
    {
        if (art.TryGetValue(game.Key, out var known)) return known;
        string? found = null;
        try
        {
            var steamId = game.Store == GameStores.Steam ? game.Id : null;
            var list = await Lotus.Infrastructure.Games.StoreArt.BannerAsync(game.Key, steamId);
            found = list.FirstOrDefault();
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen art"); }
        art[game.Key] = found;
        return found;
    }

    private static ImageSource? Source(string? path, int width)
    {
        if (path is not { Length: > 0 }) return null;
        try
        {
            if (path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return new BitmapImage(new Uri(path)) { DecodePixelWidth = width };
            return File.Exists(path) ? new BitmapImage(new Uri(path)) { DecodePixelWidth = width } : null;
        }
        catch (Exception ex) when (ex is UriFormatException or ArgumentException) { return null; }
    }

    // Cross-fades the backdrop to the focused game's wide art (only when it changes).
    private async void ShowBackdrop(GameEntry game)
    {
        if (Same(backdropKey ?? "", game.Key)) return;
        backdropKey = game.Key;
        var token = ++artToken;
        var path = await WideArtAsync(game);
        if (token != artToken || !IsOpen) return;
        var next = backdropOnA ? BackdropB : BackdropA; var old = backdropOnA ? BackdropA : BackdropB;
        backdropOnA = !backdropOnA;
        next.Source = Source(path ?? game.CoverPath, 1920);
        Motion.OnFrames(Backdrop_Key, ms =>
        {
            var p = Math.Min(1, ms / 420);
            next.Opacity = 0.14 * p; old.Opacity = 0.14 * (1 - p); // the universe is the main layer; the art only tints it
            if (p >= 1) old.Source = null;
            return p < 1;
        });
    }
    private static readonly object Backdrop_Key = new();

    private Button Cta(string badge, string label, bool primary, Action run, bool stretch = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(Badge(badge));
        row.Children.Add(new TextBlock { Text = label, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
        var box = new Border { Padding = new Thickness(22, 14, 28, 14), CornerRadius = new CornerRadius(16), Child = row, BorderThickness = new Thickness(1),
            Background = primary ? RoseGradient() : Glass, BorderBrush = primary ? new SolidColorBrush(Color.FromArgb(0x55, 255, 255, 255)) : GlassEdge,
            HorizontalAlignment = stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Left };
        var b = Bare(box, run);
        b.Tag = "badge:" + badge;
        if (stretch) b.HorizontalAlignment = HorizontalAlignment.Stretch;
        AutomationProperties.SetName(b, label);
        Focusable(b, box, 1.04);
        return b;
    }

    private Button Bare(UIElement content, Action run)
    {
        var b = new Button { Content = content, Style = (Style)Resources["BsBare"] };
        b.Click += (_, _) => run();
        return b;
    }

    // Focus look: white edge, rosé halo and a small lift, animated; the mouse focuses what it hovers.
    private static void Focusable(Button button, Border frame, double scale, Action? onFocus = null)
    {
        var restingEdge = frame.BorderBrush; var restingThickness = frame.BorderThickness;
        var transform = new ScaleTransform { ScaleX = 1, ScaleY = 1 };
        frame.RenderTransform = transform; frame.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
        void Animate(double to)
        {
            var from = transform.ScaleX;
            Motion.OnFrames(transform, ms =>
            {
                var p = Math.Min(1, ms / 180);
                transform.ScaleX = transform.ScaleY = from + (to - from) * Motion.EaseOutCubic(p);
                return p < 1;
            });
        }
        button.GotFocus += (_, _) =>
        {
            frame.BorderBrush = FocusEdge; frame.BorderThickness = new Thickness(3);
            Animate(scale);
            button.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = true, VerticalAlignmentRatio = 0.5, HorizontalAlignmentRatio = 0.5 });
            onFocus?.Invoke();
        };
        button.LostFocus += (_, _) => { frame.BorderBrush = restingEdge; frame.BorderThickness = restingThickness; Animate(1); };
        button.PointerEntered += (_, _) => button.Focus(FocusState.Pointer);
    }

    private Border Badge(string text, bool outline = false)
    {
        var color = text switch { "A" => Color.FromArgb(255, 0x3F, 0xA3, 0x5B), "B" => Color.FromArgb(255, 0xC9, 0x45, 0x45), "X" => Color.FromArgb(255, 0x3F, 0x79, 0xC9), "Y" => Color.FromArgb(255, 0xD9, 0xA5, 0x20), _ => Color.FromArgb(255, 0x5B, 0x4A, 0x57) };
        var wide = text.Length > 1;
        return new Border
        {
            Width = wide ? double.NaN : 28, Height = 28, Padding = wide ? new Thickness(8, 0, 8, 0) : new Thickness(0), CornerRadius = new CornerRadius(wide ? 7 : 14), VerticalAlignment = VerticalAlignment.Center,
            Background = outline ? null : new SolidColorBrush(color), BorderBrush = outline ? new SolidColorBrush(Color.FromArgb(0x66, 255, 255, 255)) : null, BorderThickness = new Thickness(outline ? 1 : 0),
            Child = new TextBlock { Text = text, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Colors.White), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
    }

    private void SetHints(IReadOnlyList<(string Badge, string Key)> hints)
    {
        Hints.Children.Clear();
        foreach (var (badge, key) in hints)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9 };
            row.Children.Add(Badge(badge));
            row.Children.Add(new TextBlock { Text = T[key], FontSize = 15, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
            Hints.Children.Add(row);
        }
    }

    private static TextBlock Label(string text) => new() { Text = text.ToUpper(CultureInfo.CurrentCulture), FontSize = 13, FontWeight = FontWeights.SemiBold, CharacterSpacing = 160, Foreground = Eyebrow };

    private static Border Chip(string text, bool rose, bool small = false) => new()
    {
        Padding = small ? new Thickness(10, 4, 10, 4) : new Thickness(14, 7, 14, 7), CornerRadius = new CornerRadius(999), BorderThickness = new Thickness(1),
        Background = rose ? new SolidColorBrush(Color.FromArgb(0x38, 0xD6, 0x30, 0x6F)) : Glass,
        BorderBrush = rose ? new SolidColorBrush(Color.FromArgb(0x80, 0xF5, 0x8B, 0xB7)) : GlassEdge,
        Child = new TextBlock { Text = text, FontSize = small ? 12 : 14, Foreground = rose ? new SolidColorBrush(Color.FromArgb(255, 0xFF, 0xD9, 0xE8)) : Ink },
    };

    private static Border GlassCard(UIElement child, double width) => new()
    {
        Width = width, Padding = new Thickness(24, 20, 24, 20), CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.FromArgb(0x9E, 0x22, 0x14, 0x22)),
        BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = child, VerticalAlignment = VerticalAlignment.Top,
    };

    private static Border Warning(string title, string body)
    {
        var text = new StackPanel { Spacing = 4 };
        text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 15, Foreground = new SolidColorBrush(Color.FromArgb(255, 0xF3, 0xC8, 0x60)) });
        text.Children.Add(new TextBlock { Text = body, FontSize = 14.5, Foreground = Ink, TextWrapping = TextWrapping.Wrap, LineHeight = 22 });
        return new Border { Padding = new Thickness(16, 14, 16, 14), CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(Color.FromArgb(0x1F, 0xD9, 0xA5, 0x20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x5A, 0xD9, 0xA5, 0x20)), BorderThickness = new Thickness(1), Child = text };
    }

    private static LinearGradientBrush RoseGradient()
    {
        var g = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = new Windows.Foundation.Point(1, 1) };
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0xF2, 0x7B, 0xA8), Offset = 0 });
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 0xD6, 0x30, 0x6F), Offset = 1 });
        return g;
    }

    // Plum fade over art: left→right for heroes, top→bottom for tiles. Alphas at start, middle, end.
    private static LinearGradientBrush Fade(byte a0, byte a1, byte a2, bool vertical = false)
    {
        var g = new LinearGradientBrush { StartPoint = new Windows.Foundation.Point(0, 0), EndPoint = vertical ? new Windows.Foundation.Point(0, 1) : new Windows.Foundation.Point(1, 0) };
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(a0, 0x12, 0x0C, 0x17), Offset = 0 });
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(a1, 0x12, 0x0C, 0x17), Offset = vertical ? 0.55 : 0.5 });
        g.GradientStops.Add(new GradientStop { Color = Color.FromArgb(a2, 0x12, 0x0C, 0x17), Offset = 1 });
        return g;
    }

    private string Ago(DateTimeOffset since) => Duration(DateTimeOffset.Now - since);
    private string Duration(TimeSpan t) => t.TotalMinutes < 1 ? T["BsMomentAgo"] : t.TotalHours < 1 ? T.Format("BsMinutes", (int)t.TotalMinutes) : T.Format("BsHours", (int)t.TotalHours, t.Minutes);
    private string When(DateTimeOffset at)
    {
        var days = (DateTime.Today - at.LocalDateTime.Date).Days;
        return days <= 0 ? T["BsToday"] : days == 1 ? T["BsYesterday"] : T.Format("BsDaysAgo", days);
    }
}
