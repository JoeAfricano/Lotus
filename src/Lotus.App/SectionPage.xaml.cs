using Lotus.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using System.ComponentModel;
using Windows.UI.ViewManagement;

namespace Lotus.App;

public sealed partial class SectionPage : Page
{
    private bool synchronizing;
    private ShellViewModel? shell;
    public bool ShowHome { get; private set; }
    public bool ShowOptimize { get; private set; }
    public bool ShowPerformance { get; private set; }
    public bool ShowGames { get; private set; }
    public bool ShowGameList { get; private set; }
    public bool ShowSaves { get; private set; }
    public bool ShowDiary { get; private set; }
    public bool ShowScore { get; private set; }
    public bool ShowTools { get; private set; }
    public bool ShowSettings { get; private set; }
    public bool ShowDiagnosis { get; private set; }
    public bool ShowRestore { get; private set; }
    public bool ShowGpuTune { get; private set; }
    public bool ShowLive { get; private set; }
    public bool ShowCompare { get; private set; }
    public bool ShowHistory { get; private set; }
    public bool ShowAppearance { get; private set; }
    public bool ShowMonitoringSettings { get; private set; }
    public bool ShowIntegrations { get; private set; }
    public bool ShowSafety { get; private set; }
    public bool ShowAdvanced { get; private set; }
    public bool ShowFaq { get; private set; }
    public bool ShowBackup { get; private set; }
    public bool ShowUpdates { get; private set; }
    public SectionPage()
    {
        InitializeComponent();
        // Light mode drops the frame's content without a navigation, so OnNavigatedFrom never runs for that page:
        // stop listening to the shell when the page leaves the screen too, or the shell keeps the old page alive.
        // A tab chosen while the page was off screen (route set before it shows) kept the old one lit: light it again here.
        Loaded += (_, _) =>
        {
            synchronizing = true;
            try { foreach (var bar in new SelectorBar?[] { OptimizeTabs, PerformanceTabs }) if (bar?.SelectedItem is { } on) { bar.SelectedItem = null; bar.SelectedItem = on; } }
            finally { synchronizing = false; }
        };
        Unloaded += (_, _) => { if (!IsLoaded) { StopRouteWatch(); if (!kept) UnhookLists(this); } };
#if DEBUG
        lock (Live) { Live.RemoveAll(w => !w.TryGetTarget(out _)); Live.Add(new(this)); }
#endif
    }
#if DEBUG
    // Debug-only leak check (tools\Test-LotusLeak.ps1): how many pages are still alive after a full GC.
    private static readonly List<WeakReference<SectionPage>> Live = [];
    public static int LivePages() { lock (Live) { Live.RemoveAll(w => !w.TryGetTarget(out _)); return Live.Count; } }
#endif

    // The window keeps one page per section (MainWindow.ShowRoute) and shows it again on each visit: a new page per
    // visit kept growing native memory even with every managed leak fixed. A kept page unbinds nothing when it leaves.
    private bool kept;
    public void Show(SectionViewModel vm)
    {
        kept = true;
        if (!ReferenceEquals(DataContext, vm)) { DataContext = vm; Language = vm.Text.Language; }
        StopRouteWatch(); shell = vm.Shell;
        if (shell is not null) shell.PropertyChanged += OnRouteChanged;
        BackToList(); PageScroll.ChangeView(null, 0, null, true); // each visit starts at the top, as before
        SyncRoute();
    }
    // Dropped by the window (language, theme or light mode): free its lists like any page that leaves.
    public void Release() { kept = false; if (!IsLoaded) UnhookLists(this); }
    private void OnEditProfile(object sender, RoutedEventArgs e) => MainWindow.Shell?.OpenOnboarding(edit: true);
    // Home game shortcuts: the cover opens My Games (Play on the cover starts the game itself).
    private void OnOpenGames(object sender, RoutedEventArgs e) => shell?.NavigateCommand.Execute("games");
    private void OnHomeGameList(object sender, RoutedEventArgs e) { if (HomeGameListIcon is not null) Motion.Pop(HomeGameListIcon); shell?.NavigateCommand.Execute("gamelist"); }

    // ---- Home: "Continue playing" + live readiness (no repeats of the menu) ----
    private async void OnContinueLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel vm || ContinueCard is null) return;
        ContinueCard.Greeting = vm.Title; // Home has no page header: the greeting sits on the art
        if (vm.Games is { } games)
        {
            // The library may still be scanning (startup): redraw when it fills in.
            var redraw = DispatcherQueue.CreateTimer(); redraw.Interval = TimeSpan.FromMilliseconds(400); redraw.IsRepeating = false;
            Windows.Foundation.TypedEventHandler<Microsoft.UI.Dispatching.DispatcherQueueTimer, object> tick = (_, _) => ContinueCard?.Show(vm);
            redraw.Tick += tick;
            void OnLibrary(object? s, System.Collections.Specialized.NotifyCollectionChangedEventArgs a) => DispatcherQueue.TryEnqueueSafe(() => { redraw.Stop(); redraw.Start(); });
            games.Games.CollectionChanged += OnLibrary;
            // The library outlives this page. The timer's handler shares a closure with the timer itself: a native<->managed
            // cycle the GC cannot see, which kept every old Home page alive. Detaching the handler breaks it.
            // One-shot: the window keeps this page and shows it again, so each visit adds and removes its own handler.
            RoutedEventHandler? off = null;
            off = (_, _) => { games.Games.CollectionChanged -= OnLibrary; redraw.Stop(); redraw.Tick -= tick; ContinueCard.Unloaded -= off; };
            ContinueCard.Unloaded += off;
            await games.EnsureLoadedAsync();
        }
        ContinueCard?.Show(vm); HomeStatusCards?.Show(vm);
    }
    // Meus Jogos: the "Último jogado" band (hidden until a game has been played through Lotus).
    private async void OnSpotlightLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel { Games: { } games } vm || GamesSpotlight is null) return;
        await games.EnsureLoadedAsync();
        if (GamesSpotlight is null) return;
        var has = games.LastPlayed() is { LastPlayed: not null };
        GamesSpotlight.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
        if (has) GamesSpotlight.Show(vm);
    }
    private void OnSpotlightDetails(object? sender, Lotus.Core.Games.GameEntry game)
    {
        if (DataContext is not SectionViewModel { Games: { } games }) return;
        var card = games.Games.FirstOrDefault(c => c.Game.Key == game.Key);
        if (card is not null) OnGameDetails(this, card);
    }
    private void OnContinueDetails(object? sender, Lotus.Core.Games.GameEntry game)
    {
        if (DataContext is SectionViewModel { GameDetails: { } details }) details.Pending = game;
        shell?.NavigateCommand.Execute("games");
    }
    // Home wears the color of the game's art (the hero already fades into it).
    private Windows.UI.Color? homeColor;
    private void OnHomeColor(object? sender, Windows.UI.Color color)
    {
        homeColor = color;
        if (ShowHome) Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(color);
    }
    private void OnHomeStatusLoaded(object sender, RoutedEventArgs e) { if (DataContext is SectionViewModel vm) HomeStatusCards?.Show(vm); }
    private void OnReadinessLoaded(object sender, RoutedEventArgs e) { if (DataContext is SectionViewModel vm) ReadinessCard?.Attach(vm); }

    private static (List<Controls.HomeBanner.Slide> Slides, DateTime At)? bannerCache;
    // ---- Meus Jogos banner: big Steam games of the moment, mixed with the player's own games ----
    private async void OnGamesBannerLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel vm || GamesBanner is null) return;
        // Built once per half hour: coming back to Meus Jogos shows the same slides instantly.
        if (bannerCache is { } cached && DateTime.UtcNow - bannerCache.Value.At < TimeSpan.FromMinutes(30)) { GamesBanner.SetSlides(cached.Slides); return; }
        var t = vm.Text;
        var navigation = shell; // cached actions must not capture this page and its images
        GamesBanner.SetSlides([new(t["HbListEyebrow"], t["HbListTitle"], t["HbListBody"], null, 2, t["HbListAction"], () => navigation?.NavigateCommand.Execute("gamelist"), "")]);
        var mine = new List<Controls.HomeBanner.Slide>();
        if (vm.Games is { } games)
        {
            await games.EnsureLoadedAsync();
            foreach (var g in games.InstalledGames().Where(g => g.Store == Lotus.Core.Games.GameStores.Steam).OrderByDescending(g => g.LastPlayed).Take(3))
                mine.Add(new(t["HbMineEyebrow"], g.Name, t["HbMineBody"], Lotus.Core.Catalog.CatalogText.Hero(g.Id), 0, t["GiPlay"], () => games.Play(g), ""));
        }
        var hot = new List<Controls.HomeBanner.Slide>();
        if (vm.GameList is { } list)
            foreach (var (chart, eyebrow, take) in new[] { ("topsellers", "HbHotEyebrow", 4), ("trending", "HbTrendEyebrow", 2) })
            {
                var c = await Task.Run(() => list.ChartForBannerAsync(chart));
                foreach (var item in (c?.Items ?? []).Where(i => !hot.Any(h => h.Title == i.Name)).Take(take))
                    hot.Add(new(t[eyebrow], item.Name, t["HbHotBody"], Lotus.Core.Catalog.CatalogText.Hero(item.AppId), hot.Count, t["GiDetails"],
                        () => { list.PendingOpen = item; navigation?.NavigateCommand.Execute("gamelist"); }, ""));
            }
        if (GamesBanner is null || hot.Count + mine.Count == 0) return;
        // Steam highlights lead, the player's games in between.
        var all = new List<Controls.HomeBanner.Slide>(); var extra = new Queue<Controls.HomeBanner.Slide>(mine);
        foreach (var h in hot) { all.Add(h); if (all.Count % 2 == 0 && extra.Count > 0) all.Add(extra.Dequeue()); }
        all.AddRange(extra);
        // Each game slide also gets a store screenshot, used when its key art does not exist (newer games).
        if (vm.GameList is { } gl)
        {
            var withFallback = await Task.WhenAll(all.Select(async s =>
            {
                var id = s.Image is { } url ? System.Text.RegularExpressions.Regex.Match(url, @"/apps/(\d+)/").Groups[1].Value : "";
                return id.Length > 0 ? s with { Fallback = await gl.ScreenshotAsync(id) } : s;
            }));
            all = [.. withFallback];
        }
        if (GamesBanner is null) return;
        GamesBanner.SetSlides(all);
        bannerCache = (all, DateTime.UtcNow);
    }
    // Meus Jogos opened from Home's "Details": go straight to that game's page.
    private void OnGamesListLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is SectionViewModel { GameDetails: { Pending: { } game } details, Games: { } games })
        {
            details.Pending = null;
            var card = games.Games.FirstOrDefault(c => c.Game.Key == game.Key);
            if (card is not null) OnGameDetails(this, card);
        }
    }

    // Home's quick rescan (Meus Jogos keeps the full library tools).
    private async void OnHomeRescan(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel { Games: { } games } vm || HomeRescan is null) return;
        HomeRescan.IsEnabled = false; HomeRescanText.Text = vm.Text["HomeRescanning"];
        var spin = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(HomeRescanIcon);
        spin.CenterPoint = new System.Numerics.Vector3(6, 6, 0);
        var a = spin.Compositor.CreateScalarKeyFrameAnimation(); a.InsertKeyFrame(1, 360, spin.Compositor.CreateLinearEasingFunction()); a.Duration = TimeSpan.FromMilliseconds(900); a.IterationBehavior = Microsoft.UI.Composition.AnimationIterationBehavior.Forever;
        if (Motion.Active) spin.StartAnimation("RotationAngleInDegrees", a);
        try { await games.RefreshAsync(); }
        finally
        {
            spin.StopAnimation("RotationAngleInDegrees"); spin.RotationAngleInDegrees = 0;
            HomeRescanText.Text = "✓ " + vm.Text.Format("HomeRescanDone", games.InstalledGames().Count);
            UiSound.Play(UiSound.Cue.Done);
            var back = DispatcherQueue.CreateTimer(); back.Interval = TimeSpan.FromSeconds(3); back.IsRepeating = false;
            back.Tick += (_, _) => { if (HomeRescan is null) return; HomeRescanText.Text = vm.Text["HomeRescan"]; HomeRescan.IsEnabled = true; }; back.Start();
        }
    }
    // "tools:<card>" opens Ferramentas straight on that tool; "tools:checkup" also starts the Check-up there.
    private void OnGuidedNavigate(object? sender, string id)
    {
        if (id.StartsWith("tools:", StringComparison.Ordinal)) { Controls.ToolsPanel.PendingOpen = id[6..]; id = "tools"; }
        shell?.NavigateCommand.Execute(id);
    }
    private void OnAdjustBoost(object? sender, EventArgs e) => BoostSettings?.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = true, VerticalAlignmentRatio = 0.1 });
    private void OnPcScanLoaded(object sender, RoutedEventArgs e) { if (DataContext is SectionViewModel vm) PcScan?.Attach(vm); }
    private void OnPcScanNavigate(object? sender, string tool) => OnGuidedNavigate(sender, "tools:" + tool);
    private void OnDiaryGameList(object? sender, EventArgs e) => shell?.NavigateCommand.Execute("gamelist");

    // ---- Home: diary shelf (repainted whenever the diary changes while Home is open) ----
    private void WatchDiary(FrameworkElement owner, Action paint)
    {
        if (MainWindow.Shell is not { } s) return;
        paint();
        EventHandler h = (_, _) => DispatcherQueue.TryEnqueueSafe(() => paint());
        s.Diary.Changed += h;
        RoutedEventHandler? off = null;
        off = (_, _) => { s.Diary.Changed -= h; owner.Unloaded -= off; };
        owner.Unloaded += off;
    }
    private void OnHomeShelfLoaded(object sender, RoutedEventArgs e) => WatchDiary((FrameworkElement)sender, PaintHomeShelf);
    // Same covers as last time: only the entries behind them are renewed (nothing is decoded again).
    private string? shownShelf;
    private IReadOnlyList<Lotus.Core.Diary.DiaryEntry> shelfEntries = [];
    private void RefreshShelf(IReadOnlyList<Lotus.Core.Diary.DiaryCard> cards) => shelfEntries = [.. cards.Select(c => c.Entry)];
    private void PaintHomeShelf()
    {
        if (MainWindow.Shell?.DiaryPage is not { } d || HomeShelfRow is null || HomeShelf is null) return;
        var cards = d.Shelf(10);
        HomeShelf.Visibility = cards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var drawing = d.Text.Language + string.Join("|", cards.Select(c => $"{c.Entry.Key};{c.Name};{c.Cover};{c.StatusKey}"));
        if (drawing == shownShelf && HomeShelfRow.Children.Count == cards.Count) { RefreshShelf(cards); return; }
        shownShelf = drawing; shelfEntries = [.. cards.Select(c => c.Entry)];
        HomeShelfRow.Children.Clear();
        var converter = new DiaryBrushConverter();
        foreach (var card in cards)
        {
            var grid = new Grid { Width = 124, Height = 166, CornerRadius = new CornerRadius(14), Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["HeroBrush"] };
            grid.Children.Add(new TextBlock { Text = card.Name, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(10), VerticalAlignment = VerticalAlignment.Center, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["GoldBrush"] });
            if (new CoverImageConverter().Convert(card.Cover!, typeof(object), null!, "") is Microsoft.UI.Xaml.Media.ImageSource img)
            {
                var picture = new Image { Source = img, Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill };
                // A cover that fails (art moved on the store, file gone): the name stays visible and Lotus looks for the
                // right art once; when found, the diary changes and the shelf repaints with it.
                if (img is Microsoft.UI.Xaml.Media.Imaging.BitmapImage bitmap)
                {
                    var key = card.Entry.Key; var broken = card.Cover;
                    bitmap.ImageFailed += (_, _) => { picture.Visibility = Visibility.Collapsed; if (MainWindow.Shell?.DiaryArt is { } art) _ = art.RepairAsync(key, broken); };
                }
                grid.Children.Add(picture);
            }
            grid.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                Background = (Microsoft.UI.Xaml.Media.Brush)converter.Convert(card.StatusKey, typeof(object), null!, ""),
                Child = new TextBlock { Text = card.Status, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 18, 9, 15)) },
            });
            Motion.SetHover(grid, 1.05);
            var button = new Button { Content = grid, Style = (Style)Application.Current.Resources["CardButtonStyle"] };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, card.Name);
            ToolTipService.SetToolTip(button, card.Name);
            var place = HomeShelfRow.Children.Count; button.Click += (_, _) => { if (place < shelfEntries.Count) MainWindow.Shell?.OpenDiaryEditor(shelfEntries[place]); };
            HomeShelfRow.Children.Add(button);
        }
    }
    // Meus Jogos: a click on a game opens its page in place (data from the stores); Back returns to the library.
    private async void OnGameDetails(object? sender, Lotus.Core.Games.GameCard card)
    {
        if (DataContext is not SectionViewModel { GameDetails: { } details } || GamesList is null || GameDetail is null) return;
        GamesList.Visibility = Visibility.Collapsed; GameDetail.Visibility = Visibility.Visible;
        // The cover flies into the page's hero when it was prepared (a click on a library cover); otherwise the page rises.
        var flight = Microsoft.UI.Xaml.Media.Animation.ConnectedAnimationService.GetForCurrentView().GetAnimation(Controls.GamesPanel.ConnectedCoverKey);
        var flying = false;
        if (flight is not null) try { flight.Configuration = new Microsoft.UI.Xaml.Media.Animation.GravityConnectedAnimationConfiguration(); flying = flight.TryStart(GameDetail.HeroElement); } catch (Exception ex) { Serilog.Log.Debug(ex, "Cover animation"); }
        if (!flying) Motion.EnterPage(GameDetail);
        PageScroll.ChangeView(null, 0, null, true);
        await details.LoadInstalledAsync(card.Game);
    }
    // Clicking the section in the menu while a game page is open goes back to the list.
    public void BackToList() => OnGameDetailBack(this, EventArgs.Empty);
    private void OnGameDetailBack(object? sender, EventArgs e)
    {
        if (GamesList is null || GameDetail is null || GameDetail.Visibility != Visibility.Visible) return;
        GameDetail.Visibility = Visibility.Collapsed; GamesList.Visibility = Visibility.Visible; Motion.EnterPage(GamesList);
    }
    // Play on a Home cover: launches directly.
    private void OnCoverPlay(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel { Games: { } games } || sender is not FrameworkElement { DataContext: Lotus.Core.Games.GameCard card }) return;
        UiSound.Play(UiSound.Cue.Open); games.Play(card.Game);
    }
    // My Games: Library / Overlay tabs (design 04-05).
    private void OnGamesTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (OverlaySummary is null || OverlayArea is null) return;
        var overlay = sender.Items.IndexOf(sender.SelectedItem) == 1;
        OverlaySummary.Visibility = Visibility.Collapsed; // visual 2.0: no overlay card inside the library
        OverlayArea.Visibility = overlay ? Visibility.Visible : Visibility.Collapsed;
        // Each tab shows only its own content: the library (and the Steam highlight) or the overlay.
        if (GamesContent is not null) GamesContent.Visibility = overlay ? Visibility.Collapsed : Visibility.Visible;
        if (GamesSpotlight is not null && DataContext is SectionViewModel { Games: { } lib }) GamesSpotlight.Visibility = !overlay && lib.LastPlayed() is { LastPlayed: not null } ? Visibility.Visible : Visibility.Collapsed;
        if (GamesBanner is not null) GamesBanner.Visibility = overlay ? Visibility.Collapsed : Visibility.Visible;
        if (overlay) Motion.EnterPage(OverlayArea);
    }
    private void OnOverlayConfigure(object sender, RoutedEventArgs e) { if (GamesTabs is { } tabs) tabs.SelectedItem = tabs.Items[1]; }
    private void OnPlayGame(object? sender, Lotus.Core.Games.GameEntry game) { if (DataContext is SectionViewModel { Games: { } games }) games.Play(game); }
    private void OnHomeGameTapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: not null } source && FindButton(source)) return; // the Play button handles its own tap
        shell?.NavigateCommand.Execute("games");
    }
    private static bool FindButton(DependencyObject d)
    {
        for (var x = d; x is not null; x = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(x)) if (x is Button) return true;
        return false;
    }

    // ---- Install Lotus on this PC (per user, no administrator) ----
    private readonly Lotus.Infrastructure.Setup.LotusSetup setup = new();
    private void OnSetupLoaded(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel vm) return;
        SetupStatus.Text = setup.IsInstalledCopy ? vm.Text.Format("SetupInstalledHere", setup.InstallDir)
            : setup.IsInstalled ? vm.Text.Format("SetupInstalledElsewhere", setup.InstallDir) : vm.Text["SetupNotInstalled"];
        SetupButton.Visibility = setup.IsInstalledCopy ? Visibility.Collapsed : Visibility.Visible;
        SetupButton.Content = vm.Text[setup.IsInstalled ? "SetupUpdate" : "SetupInstall"];
    }
    // Restore Lotus: explained in a dialog (default button = Cancel), then staged and applied by a restart.
    private async void OnResetLotus(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel vm) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, RequestedTheme = ThemePalette.Element, Title = vm.Text["ResetConfirmTitle"], DefaultButton = ContentDialogButton.Close,
            Content = RichText.Block(vm.Text["ResetConfirmBody"]), PrimaryButtonText = vm.Text["ResetConfirm"], CloseButtonText = vm.Text["DlgCancel"]
        };
        if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary) return;
        try { new Lotus.Infrastructure.Backup.LotusBackupArchive().StageReset(); MainWindow.Shell?.Restart(); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Reset could not be staged"); }
    }

    private async void OnInstallLotus(object sender, RoutedEventArgs e)
    {
        if (DataContext is not SectionViewModel vm) return;
        SetupButton.IsEnabled = false; SetupStatus.Text = vm.Text["SetupInstalling"];
        try
        {
            await Task.Run(() => setup.Install());
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot, RequestedTheme = ThemePalette.Element, Title = vm.Text["SetupDoneTitle"], DefaultButton = ContentDialogButton.Primary,
                Content = RichText.Block(vm.Text.Format("SetupDoneBody", setup.InstallDir)), PrimaryButtonText = vm.Text["SetupOpenInstalled"], CloseButtonText = vm.Text["GsClose"]
            };
            if (await dialog.ShowQueuedAsync() == ContentDialogResult.Primary)
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(setup.InstalledExe) { UseShellExecute = true })?.Dispose();
                Application.Current.Exit();
            }
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Install failed"); SetupStatus.Text = vm.Text["SetupFailed"]; }
        finally { SetupButton.IsEnabled = true; OnSetupLoaded(sender, e); }
    }
    // A sample plays at the new level once the slider stops moving.
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? volumeSample;
    private void OnVolumeChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (e.OldValue == 0 && e.NewValue == 0 || !IsLoaded) return;
        UiSound.Volume = e.NewValue / 100.0;
        if (volumeSample is null) { volumeSample = DispatcherQueue.CreateTimer(); volumeSample.Interval = TimeSpan.FromMilliseconds(350); volumeSample.IsRepeating = false; volumeSample.Tick += (_, _) => UiSound.Play(UiSound.Cue.Done); }
        volumeSample.Stop(); volumeSample.Start();
    }
    private void OnReplayWelcome(object sender, RoutedEventArgs e) => MainWindow.Shell?.OpenTour(Lotus.Core.Welcome.WelcomeOpening.Tour, firstRun: true);
    private void OnOpenTour(object sender, RoutedEventArgs e) => MainWindow.Shell?.OpenTour(Lotus.Core.Welcome.WelcomeOpening.Tour);
    private void OnOpenWhatsNew(object sender, RoutedEventArgs e) => MainWindow.Shell?.OpenTour(Lotus.Core.Welcome.WelcomeOpening.WhatsNew);
    private void OnRedoGuided(object sender, RoutedEventArgs e) { if (DataContext is SectionViewModel { Guided: { } g }) { g.Restart(); shell?.NavigateCommand.Execute("home"); } }
    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not SectionViewModel vm) throw new ArgumentException("A section view model is required.");
        DataContext = vm; Language = vm.Text.Language; shell = vm.Shell;
        if (shell is not null) shell.PropertyChanged += OnRouteChanged;
        SyncRoute();
    }
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        StopRouteWatch(); base.OnNavigatedFrom(e);
    }
    // Lists bound to collections owned by long-lived view models (Guided.Questions, Games.Featured, GameList.Items...):
    // WinUI registers a native handler on the managed collection, and that handler keeps the old page's native tree
    // alive (seen in a dump: ObservableCollection -> NotifyCollectionChangedEventHandler+NativeDelegateWrapper, 61 of
    // them after ten menu loops; 4 with this). Unbinding the lists of a page that left drops those handlers.
    private static void UnhookLists(DependencyObject o)
    {
        if (o is ItemsControl list) list.ItemsSource = null;
        else if (o is ItemsRepeater repeater) repeater.ItemsSource = null;
        for (int i = 0, n = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(o); i < n; i++) UnhookLists(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(o, i));
    }
    private void StopRouteWatch()
    {
        if (shell is not null) shell.PropertyChanged -= OnRouteChanged;
        shell = null;
    }
    private void OnRouteChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ShellViewModel.CurrentRoute)) SyncRoute();
    }
    private void SyncRoute()
    {
        if (DataContext is not SectionViewModel vm || shell is null || vm.Section.Id != shell.SelectedSection.Id) return;
        synchronizing = true;
        try
        {
            ShowHome = vm.Section.Id == "home"; ShowOptimize = vm.Section.Id == "optimize";
            ShowGames = vm.Section.Id == "games"; ShowGameList = vm.Section.Id == "gamelist"; ShowSaves = vm.Section.Id == "saves"; ShowDiary = vm.Section.Id == "diary"; ShowScore = vm.Section.Id == "lotusscore"; ShowTools = vm.Section.Id == "tools"; ShowSettings = vm.Section.Id == "settings";
            ShowDiagnosis = ShowOptimize && shell.OptimizeTabIndex == 0;
            ShowPerformance = ShowOptimize && shell.OptimizeTabIndex == 1;
            ShowGpuTune = ShowOptimize && shell.OptimizeTabIndex == 2;
            ShowRestore = ShowOptimize && shell.OptimizeTabIndex == 3;
            ShowLive = ShowPerformance && shell.PerformanceTabIndex == 0;
            ShowCompare = ShowPerformance && shell.PerformanceTabIndex == 1; ShowHistory = ShowPerformance && shell.PerformanceTabIndex == 2;
            ShowAppearance = ShowSettings && shell.SettingsCategoryIndex == 0;
            ShowMonitoringSettings = false;
            ShowIntegrations = ShowSettings && shell.SettingsCategoryIndex == 1;
            ShowSafety = ShowSettings && shell.SettingsCategoryIndex == 2; ShowAdvanced = ShowSettings && shell.SettingsCategoryIndex == 3;
            ShowFaq = ShowSettings && shell.SettingsCategoryIndex == 4; ShowBackup = ShowSettings && shell.SettingsCategoryIndex == 5; ShowUpdates = ShowSettings && shell.SettingsCategoryIndex == 6;
            Bindings.Update();
            PageHeader.Visibility = ShowHome ? Visibility.Collapsed : Visibility.Visible;
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(ShowHome ? homeColor ?? Controls.ContinueCard.PageColor() : Microsoft.UI.Colors.Transparent); // Home: one solid color so the hero fades into it
            if (ShowOptimize) OptimizeTabs.SelectedItem = OptimizeTabs.Items[shell.OptimizeTabIndex];
            if (ShowPerformance) PerformanceTabs.SelectedItem = PerformanceTabs.Items[shell.PerformanceTabIndex];
            if (ShowSettings) SyncSettingsTabs(shell);
            ApplyMotion(vm);
        }
        finally { synchronizing = false; }
    }
    // Settings categories as pills (same look as the Tools filters); the shell index stays the single source.
    private void SyncSettingsTabs(ShellViewModel current)
    {
        var categories = current.SettingsCategories;
        if (SettingsPills.Children.Count != categories.Count || SettingsPills.Children.OfType<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton>().Select(b => b.Content as string).Where((t, i) => t != categories[i]).Any())
        {
            SettingsPills.Children.Clear();
            for (var i = 0; i < categories.Count; i++)
            {
                var index = i;
                var pill = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton { Content = categories[i], FontSize = 12, Padding = new Thickness(14, 6, 14, 6), CornerRadius = new CornerRadius(14), MinWidth = 0 };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(pill, "settings-category-" + i);
                pill.Click += (_, _) =>
                {
                    if (shell is null) return;
                    shell.SettingsCategoryIndex = index;
                    foreach (var (b, n) in SettingsPills.Children.OfType<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton>().Select((b, n) => (b, n))) b.IsChecked = n == shell.SettingsCategoryIndex;
                };
                SettingsPills.Children.Add(pill);
            }
        }
        var selected = Math.Clamp(current.SettingsCategoryIndex, 0, SettingsPills.Children.Count - 1);
        foreach (var (b, n) in SettingsPills.Children.OfType<Microsoft.UI.Xaml.Controls.Primitives.ToggleButton>().Select((b, n) => (b, n))) b.IsChecked = n == selected;
    }
    // Banner: identity beside six action tiles (one row) when wide; identity above, tiles in rows of three when narrow.
    // Panels 50/50 on wide windows; one column when narrow.
    private void OnSettingsSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (SettingsBanner is null || SettingsActions is null || SettingsPanels is null) return;
        var wide = e.NewSize.Width >= 1000;
        SettingsBanner.ColumnDefinitions[1].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        SettingsBanner.ColumnSpacing = wide ? 24 : 0;
        Grid.SetColumn(SettingsActions, wide ? 1 : 0); Grid.SetRow(SettingsActions, wide ? 0 : 1);
        var columns = wide || e.NewSize.Width >= 640 ? 6 : 3;
        if (SettingsActions.ColumnDefinitions.Count != columns)
        {
            SettingsActions.ColumnDefinitions.Clear(); SettingsActions.RowDefinitions.Clear();
            for (var c = 0; c < columns; c++) SettingsActions.ColumnDefinitions.Add(new ColumnDefinition());
            for (var r = 0; r < 6 / columns; r++) SettingsActions.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var i = 0; i < SettingsActions.Children.Count; i++)
            { var tile = (FrameworkElement)SettingsActions.Children[i]; Grid.SetColumn(tile, i % columns); Grid.SetRow(tile, i / columns); }
        }
        wide = e.NewSize.Width >= 900;
        SettingsPanels.ColumnDefinitions[1].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        SettingsPanels.ColumnSpacing = wide ? 16 : 0;
        Grid.SetColumn(SettingsPanelGames, wide ? 1 : 0); Grid.SetRow(SettingsPanelGames, wide ? 0 : 1);
    }
    private void OnOpenUpdatesTab(object sender, RoutedEventArgs e)
    {
        if (shell is null) return;
        shell.SettingsCategoryIndex = shell.SettingsCategories.Count - 1; // "Atualizações" is the last category
    }
    // Staggered entrance and smooth reflow; disabled when the user or Windows asks for reduced motion.
    private void ApplyMotion(SectionViewModel vm)
    {
        var enabled = vm.MotionEnabled && new UISettings().AnimationsEnabled;
        foreach (var panel in new Panel?[] { PageContent, HomeContent, OptimizeContent, PerformanceContent, SettingsContent })
        {
            if (panel is null) continue;
            if (!enabled) { panel.ChildrenTransitions = null; continue; }
            if (panel.ChildrenTransitions is { Count: > 0 }) continue;
            panel.ChildrenTransitions = [new EntranceThemeTransition { IsStaggeringEnabled = true, FromVerticalOffset = 28 }, new RepositionThemeTransition()];
        }
    }
    private void OnOptimizeTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (synchronizing || shell is null || sender.SelectedItem is null) return;
        var index = sender.Items.IndexOf(sender.SelectedItem);
        if (index is >= 0 and <= 3) shell.NavigateCommand.Execute(new[] { "analysis", "monitoring", "gputune", "restore" }[index]);
    }
    private void OnPerformanceTabChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (synchronizing || shell is null || sender.SelectedItem is null) return;
        var index = sender.Items.IndexOf(sender.SelectedItem);
        if (index is >= 0 and <= 2) shell.NavigateCommand.Execute(new[] { "monitoring", "benchmark", "history" }[index]);
    }
    // Runs the read-only hardware check once, the first time Home is shown.
    private async void OnHardwareCardLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: Lotus.Core.Diagnostics.HardwareDiagnosticsViewModel { HasFindings: false, IsBusy: false } hw }) await hw.CheckAsync();
    }
    // Opens only Windows Settings pages (ms-settings:); nothing is changed by Lotus.
    private async void OnOpenSettings(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string uri } && uri.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase))
            await Windows.System.Launcher.LaunchUriAsync(new Uri(uri));
    }
    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var inset = Math.Max(0, (e.NewSize.Width - 1180) / 2); PageContent.Margin = new Thickness(inset, 0, inset, 0);
        LayoutHome(e.NewSize.Width - inset * 2); // on a wide window the content keeps its width, so its own size event does not come
    }
    private void OnContentSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var pad = e.NewSize.Width < 700 ? new Thickness(16, 20, 16, 32) : new Thickness(32, 24, 32, 32);
        PageContent.Padding = pad;
        LayoutHome(e.NewSize.Width);
    }
    private void LayoutHome(double width)
    {
        if (width <= 0) return;
        var pad = PageContent.Padding; var inset = PageContent.Margin.Left;
        // Home: the hero bleeds to the page edges; the readiness card floats on the art, or goes under it when narrow (~1000 px).
        if (HomeTop is not null && HomeSide is not null && HomeTiles is not null)
        {
            // The hero reaches the window's edges on wide screens too: the page's side margins are given back to it.
            HomeTop.Margin = new Thickness(-pad.Left - inset, -pad.Top, -pad.Right - inset, 0);
            var narrow = width < 1000;
            HomeSide.Margin = new Thickness(pad.Left + inset, narrow ? 0 : -92, pad.Right + inset, 0);
            if (ContinueCard is not null) ContinueCard.Edge = pad.Left + inset;
            // Narrow: readiness on its own line, the three short answers under it (one per line on a very small window).
            HomeStatusColumn.Width = narrow ? new GridLength(0) : new GridLength(7, GridUnitType.Star); HomeStatusRow.ColumnSpacing = narrow ? 0 : 16;
            Grid.SetRow(HomeStatusCards, narrow ? 1 : 0); Grid.SetColumn(HomeStatusCards, narrow ? 0 : 1); HomeStatusCards.SetStacked(width < 700);
            ReadinessCard?.SetCompact(width < 700);
            if (ContinueCard is not null) { ContinueCard.Height = narrow ? 430 : Math.Clamp((width + inset * 2) * 0.34, 560, 700); /* a very wide window: taller, so the picture is not cut to a strip */ ContinueCard.Tight = narrow; } // narrow: the cards go under the art, so no tall empty band
            // The companion invitation is paused for 1.8; the remaining shortcut fills the row.
            Grid.SetColumnSpan(HomeGameList, 2);
        }
    }
}
