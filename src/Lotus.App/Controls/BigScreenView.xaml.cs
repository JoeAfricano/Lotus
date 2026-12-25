using System.Globalization;
using Lotus.Core;
using Lotus.Core.Catalog;
using Lotus.Core.Games;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace Lotus.App.Controls;

// What the big-screen mode needs from the app: the library, the quick resume engine, the Game list and the actions that
// touch the game (Windows side). Everything is decided here and confirmed on screen before anything changes.
public sealed class BigScreenHost
{
    public required ITextCatalog Text { get; init; }
    public required GamesViewModel Games { get; init; }
    public required QuickResume Resume { get; init; }
    public required Func<GameEntry?> Running { get; init; }            // library game running now (latest check)
    public required Func<DateTimeOffset?> RunningSince { get; init; }  // when this session started
    public required Action Exit { get; init; }
    public required Func<bool> Seen { get; init; }                    // false while a window is drawn over Lotus, which still has the focus
    public required Func<GameEntry, Task<FreezeResult>> Pause { get; init; } // freezes and records the pause
    public required Func<Task<bool>> Continue { get; init; }                 // lets the paused game run again, in front
    public required Action<GameEntry> BackToGame { get; init; }
    public required Action<GameEntry> CloseGame { get; init; }
    public required Func<(double Used, double Total)?> Memory { get; init; }
    public required Func<bool> Animate { get; init; }   // the opening animation (not when opened from a game)
    public required Func<bool> Motion { get; init; }    // motion allowed (Reduce motion off, Windows or the player allow it)
    public required Func<(string Name, string? Picture)> Profile { get; init; }
    public GameListViewModel? Catalog { get; init; }                   // the Game list ("Descobrir"); null hides the tab
    public required Func<Lotus.Core.Diary.DiaryEntry, bool> Want { get; init; }          // "Quero jogar": false when already listed
    public required Func<string, Lotus.Core.Diary.DiaryEntry?> DiaryEntry { get; init; }  // by diary key
    public required Func<IReadOnlyList<Lotus.Core.Diary.DiaryEntry>> WantList { get; init; }
    public Func<string>? Achievements { get; init; }                   // "23 de 54 conquistas", the same total as the regular diary
    public required Action<Uri> OpenUri { get; init; }
    public required Func<bool> QuickResumeOn { get; init; }            // "Pausa rápida" on (preference)
    public required Action<bool> SetQuickResume { get; init; }
    public required Func<GameEntry, Task<BigScreenModes?>> Modes { get; init; } // Modo PC / Modo Console of a game
    public Func<bool> CanHibernate { get; init; } = () => false;       // "Desligar guardando" offered on this PC
    public Func<bool> Hibernate { get; init; } = () => false;          // the PC hibernates with the kept game
    public Func<string, Task<SteamAssets?>> Assets { get; init; } = _ => Task.FromResult<SteamAssets?>(null);   // exact Steam art (hashed paths)
    public Func<string, Task<GameInfo?>> Details { get; init; } = _ => Task.FromResult<GameInfo?>(null);       // Steam store facts (screenshots), cached
    public Lotus.Infrastructure.TvStream.SunshineHost? Tv { get; init; }
    public Func<bool> TvStreaming { get; init; } = () => false;         // the TV is playing now (opened by Sunshine)   // "Na TV" tab (Sunshine + Moonlight); null hides it
}

public sealed partial class BigScreenView : UserControl
{
    private BigScreenHost? host;
    private enum Page { Home, Library, Discover, Diary, Tv, Game, Store, Entry }
    private Page page = Page.Home, beforeDetail = Page.Home;
    private GameEntry? shownGame;
    private CatalogItem? shownItem;
    private Action? sheetCancel;
    private SheetKind sheetKind;
    private string? focusTag;          // where focus goes back to after a rebuild (same tag)
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? clockTimer;

    public BigScreenView()
    {
        InitializeComponent();
        LotusMark.Fill(LogoSlot); // the same mark as the sidebar, the icon and the opening
        foreach (var (petal, (data, fill, vertical)) in new[] { PetalOuterLeft, PetalOuterRight, PetalInnerLeft, PetalInnerRight, PetalCenter }.Zip(LotusMark.Petals)) LotusMark.AddPetal(petal, data, fill, vertical, 0.7);
        // The small inner pair crosses in front of the front petal, so it opens with it.
        foreach (var (data, fill, vertical) in LotusMark.Petals.Skip(5)) LotusMark.AddPetal(PetalCenter, data, fill, vertical, 0.7);
        PetalCore.Children.Add(LotusMark.RingLayer(0.4));
        PetalCore.Children.Add(LotusMark.Layer(LotusMark.FlameGlow, "LotusMarkFlameGlow"));
        PetalCore.Children.Add(LotusMark.Layer(LotusMark.Core, "LotusMarkCore")); PetalCore.Children.Add(LotusMark.CoreGlint());
        // The opening flower is drawn in 64 units and blown up by its Viewbox: while a petal animates, WinUI rasterizes it
        // at those 64 units and stretches the bitmap, which left jagged, soft petals on a TV. Rasterize it at full size.
        foreach (var layer in new UIElement[] { PetalOuterLeft, PetalOuterRight, PetalInnerLeft, PetalInnerRight, PetalCenter, PetalCore, PetalLight, Sparks, Sheen })
            layer.RasterizationScale = 8;
        Ring.RasterizationScale = 3; // the ring grows to 2.6x: drawn sharp at its final size
        TabPill.Translation = new System.Numerics.Vector3(0, 0, 18);
    }
    public bool IsOpen => Visibility == Visibility.Visible;
    public bool SheetOpen => SheetLayer.Visibility == Visibility.Visible;

    public void Initialize(BigScreenHost value)
    {
        host = value;
        value.Resume.Changed += (_, _) => DispatcherQueue.TryEnqueueSafe(() => { if (IsOpen && !SheetOpen) Refresh(); });
        if (value.Catalog is { } catalog)
        {
            catalog.Items.CollectionChanged += (_, _) => CatalogChanged();
            catalog.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(GameListViewModel.Loading) or nameof(GameListViewModel.Status)) CatalogChanged(); };
        }
    }
    private BigScreenHost H => host!;
    private ITextCatalog T => H.Text;
    private bool Moving => host is not null && H.Motion();

    // ---------------- Open / close ----------------
    public void Open()
    {
        if (host is null) return;
        Visibility = Visibility.Visible;
        clockTimer ??= CreateClock();
        clockTimer.Start(); UpdateClock();
        ShowProfile();
        OpeningSub.Text = T["BsOpeningSub"].ToUpper(CultureInfo.CurrentCulture);
        page = Page.Home; focusTag = null; homeSelected = null;
        entering = true;
        Refresh(keepFocus: false);
        active = true; UpdateMotion();
        // Take the focus at once: the title-bar icon's focus ring must not stay drawn over the opening animation.
        IsTabStop = true; UseSystemFocusVisuals = false; Focus(FocusState.Programmatic);
        if (H.Animate()) PlayOpening();
        else { Opening.Visibility = Visibility.Collapsed; Shell.Opacity = 1; ShellMove.Y = 0; LogoSlot.Opacity = 1; FocusSoon(); }
        FadeCover.Opacity = 0;
        if (QuickOn) ShowComboTip(TimeSpan.FromMilliseconds(H.Animate() ? 2600 : 700)); // once per opening
    }

    public void Close()
    {
        clockTimer?.Stop();
        opening?.Stop(); opening = null;
        Opening.Visibility = Visibility.Collapsed; ResetOpening(); Shell.Opacity = 1; ShellMove.Y = 0; LogoSlot.Opacity = 1;
        Cosmos.SetAnimating(false); Stage.SetDrifting(false);
        CloseSheet(restore: false);
        Visibility = Visibility.Collapsed;
        Stage.Show(null, animate: false);
        if (H.Catalog is { } c && searchedHere) { c.Query = ""; searchedHere = false; } // the Game list page gets its chart back
        StopRotation(); StopSlides(); HideComboTip();
        StopTvWatch();
        foreach (var p in new[] { HomePage, LibraryPage, DiscoverPage, GamePage, StorePage, DiaryPage, EntryPage, TvPage }) p.Children.Clear(); // images go back to Windows
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateClock()
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromSeconds(15);
        t.Tick += (_, _) => UpdateClock();
        return t;
    }
    private void UpdateClock() => Clock.Text = DateTime.Now.ToString("HH:mm", CultureInfo.CurrentCulture);

    // Lotus in front or not: the universe and the art only move while the player can see them.
    private bool active;
    public void SetActive(bool value) { active = value; UpdateMotion(); }
    private void UpdateMotion()
    {
        var on = IsOpen && active && Moving;
        Cosmos.SetAnimating(on); Stage.SetDrifting(on);
        if (on) ResumeSlides(); else slideTimer?.Stop();
    }

    public void SetPad(bool connected)
    {
        PadStatus.Text = T[connected ? "BsPadOn" : "BsPadOff"];
        PadDot.Fill = new SolidColorBrush(connected ? Windows.UI.Color.FromArgb(255, 0x5F, 0xD0, 0x68) : Windows.UI.Color.FromArgb(255, 0x6B, 0x5C, 0x66));
    }

    private void ShowProfile()
    {
        var (name, picture) = H.Profile();
        ProfileName.Text = name;
        ProfileInitial.Text = name.Length > 0 ? char.ToUpper(name[0], CultureInfo.CurrentCulture).ToString() : "";
        if (picture is { Length: > 0 } && File.Exists(picture))
        {
            ProfileBrush.ImageSource = new BitmapImage(new Uri(picture)) { DecodePixelWidth = 72 };
            ProfilePicture.Visibility = Visibility.Visible;
        }
        else ProfilePicture.Visibility = Visibility.Collapsed;
    }

    // ---------------- Pages ----------------
    public void Refresh() => Refresh(keepFocus: true);
    private void Refresh(bool keepFocus)
    {
        if (host is null || !IsOpen) return;
        if (keepFocus && FocusManager.GetFocusedElement(XamlRoot) is Button { Tag: string tag } b && IsInside(b, Pages)) focusTag = tag;
        ForgetHover(); // the page is built again: what the mouse pointed at is gone
        BuildTabs();
        HomePage.Visibility = Show(page == Page.Home); LibraryPage.Visibility = Show(page == Page.Library); DiscoverPage.Visibility = Show(page == Page.Discover);
        GamePage.Visibility = Show(page == Page.Game); StorePage.Visibility = Show(page == Page.Store);
        DiaryPage.Visibility = Show(page == Page.Diary); EntryPage.Visibility = Show(page == Page.Entry); TvPage.Visibility = Show(page == Page.Tv);
        if (page != Page.Tv) StopTvWatch();
        switch (page)
        {
            case Page.Home: BuildHome(); break;
            case Page.Library: BuildLibrary(); break;
            case Page.Discover: BuildDiscover(); break;
            case Page.Game: if (shownGame is { } g) BuildGame(g); break;
            case Page.Store: if (shownItem is { } i) BuildStore(i); break;
            case Page.Diary: BuildDiary(); break;
            case Page.Tv: BuildTv(); break;
            case Page.Entry: if (shownEntry is { } e) BuildEntry(e); else page = Page.Diary; break;
        }
        // The art is the main layer on Home and on game pages; on lists it only tints the universe.
        var full = page is Page.Home or Page.Game or Page.Store or Page.Entry;
        if (page != Page.Discover) StopRotation();
        if (page is not (Page.Home or Page.Game)) StopSlides();
        Stage.SetStrength(full ? 1f : 0.22f, Moving);
        SideVeil.Opacity = full ? 1 : 0.55;
        entering = false;
        if (!SheetOpen) FocusSoon();
    }
    private static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    private void Go(Page next, GameEntry? game = null, CatalogItem? item = null, FrameworkElement? from = null)
    {
        if (next is Page.Game or Page.Store or Page.Entry)
        {
            if (page is not (Page.Game or Page.Store or Page.Entry)) beforeDetail = page;
            shownGame = game; shownItem = item;
            PrepareFlight(from);
        }
        if (next != page)
        {
            Cosmos.Nudge(Order(next) < Order(page) ? -3f : 3f, next is Page.Game or Page.Store or Page.Entry ? 1.5f : 0);
            if (next is Page.Home or Page.Library or Page.Discover or Page.Diary or Page.Tv && page is Page.Home or Page.Library or Page.Discover or Page.Diary or Page.Tv) Sound(ElementSoundKind.MoveNext);
            else Sound(next is Page.Game or Page.Store or Page.Entry ? ElementSoundKind.Invoke : ElementSoundKind.GoBack);
        }
        var leaving = page;
        page = next;
        focusTag = next == leaving ? null : ReturnTag(next);
        entering = next != leaving;
        Refresh(keepFocus: false);
        if (next != leaving) EnterPage(Current());
    }
    private static int Order(Page p) => p switch { Page.Home => 0, Page.Library => 1, Page.Discover => 2, Page.Diary => 3, Page.Tv => 4, Page.Game => 5, Page.Entry => 6, _ => 7 };
    private Grid Current() => page switch { Page.Home => HomePage, Page.Library => LibraryPage, Page.Discover => DiscoverPage, Page.Diary => DiaryPage, Page.Tv => TvPage, Page.Game => GamePage, Page.Entry => EntryPage, _ => StorePage };

    // Coming back from a game page, the focus lands on the game that was opened.
    private string? lastOpenedTag;
    private string? ReturnTag(Page next) => next == beforeDetail && next is not (Page.Game or Page.Store or Page.Entry) ? lastOpenedTag : null;

    private IReadOnlyList<Page> TabPages
    {
        get
        {
            var tabs = new List<Page> { Page.Home, Page.Library };
            if (H.Catalog is not null) tabs.Add(Page.Discover);
            tabs.Add(Page.Diary);
            if (H.Tv is not null) tabs.Add(Page.Tv);
            return tabs;
        }
    }
    private Page TabOf(Page p) => p is Page.Game or Page.Store or Page.Entry ? beforeDetail : p;

    private void BuildTabs()
    {
        Tabs.Children.Clear();
        var current = TabOf(page);
        var index = 0;
        foreach (var target in TabPages)
        {
            var on = target == current;
            var label = new TextBlock { Text = T[target switch { Page.Home => "BsHome", Page.Library => "BsLibrary", Page.Diary => "BsDiaryTab", Page.Tv => "BsTvTab", _ => "BsDiscover" }], FontSize = 17, FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                Foreground = on ? Dark : Ink, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Opacity = on ? 1 : 0.78 };
            var cell = new Grid { Width = TabWidth, Height = 44, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { label } };
            if (!on)
            {
                label.OpacityTransition = new ScalarTransition { Duration = TimeSpan.FromMilliseconds(140) };
                cell.PointerEntered += (_, _) => { label.Opacity = 1; SetHand(true); };
                cell.PointerExited += (_, _) => { label.Opacity = 0.78; SetHand(false); };
            }
            var t = target;
            cell.Tapped += (_, _) => { ProbeNote("tab:" + t); Go(t); };
            Tabs.Children.Add(cell);
            if (on) MovePill(index);
            index++;
        }
    }
    private const double TabWidth = 150;
    private bool pillPlaced;
    private void MovePill(int index)
    {
        TabPill.Width = TabWidth;
        if (Moving && pillPlaced) TabPill.TranslationTransition ??= new Vector3Transition { Duration = TimeSpan.FromMilliseconds(320) };
        else TabPill.TranslationTransition = null;
        TabPill.Translation = new System.Numerics.Vector3((float)(index * TabWidth), 0, 18);
        TabPill.Opacity = 1;
        pillPlaced = true;
    }

    // ---------------- Input ----------------
    public void HandlePad(PadCommand command)
    {
        if (!IsOpen || Opening.Visibility == Visibility.Visible) return;
        // The controller after the mouse: the first direction only brings the focus to what the mouse pointed at.
        if (ExitPointerMode() && command is PadCommand.Up or PadCommand.Down or PadCommand.Left or PadCommand.Right) { Sound(ElementSoundKind.Focus); return; }
        if (sheetKind == SheetKind.Keyboard && HandleKeyboardPad(command)) return;
        if (sheetKind == SheetKind.Pin && HandlePinPad(command)) return;
        switch (command)
        {
            case PadCommand.Up: if (!ScrollReview(down: false)) Move(FocusNavigationDirection.Up); break;
            case PadCommand.Down: if (!ScrollReview(down: true)) Move(FocusNavigationDirection.Down); break;
            case PadCommand.Left: Move(FocusNavigationDirection.Left); break;
            case PadCommand.Right: Move(FocusNavigationDirection.Right); break;
            case PadCommand.Accept: InvokeFocused(); break;
            case PadCommand.Back: Back(); break;
            case PadCommand.Option: InvokeBadge("Y"); break;
            case PadCommand.Secondary: InvokeBadge("X"); break;
            case PadCommand.TabLeft: if (!SheetOpen) Tab(-1); break;
            case PadCommand.TabRight: if (!SheetOpen) Tab(1); break;
            case PadCommand.Menu: if (!SheetOpen) ConfirmExit(); break;
        }
    }

    // A hint clicked with the mouse: the same command, without leaving pointer mode.
    private void RunHint(PadCommand command)
    {
        if (!IsOpen || Opening.Visibility == Visibility.Visible) return;
        switch (command)
        {
            case PadCommand.Back: Back(); break;
            case PadCommand.Option: InvokeBadge("Y"); break;
            case PadCommand.Secondary: InvokeBadge("X"); break;
            case PadCommand.TabRight: if (!SheetOpen) { var tabs = TabPages; Go(tabs[(tabs.ToList().IndexOf(TabOf(page)) + 1) % tabs.Count]); } break;
            case PadCommand.Menu: if (!SheetOpen) ConfirmExit(); break;
        }
    }

    private void Tab(int step)
    {
        var tabs = TabPages;
        var i = tabs.ToList().IndexOf(TabOf(page));
        var next = Math.Clamp(i + step, 0, tabs.Count - 1);
        if (next == i && page == tabs[i]) { Sound(ElementSoundKind.Focus); return; }
        Go(tabs[next]);
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!H.Seen()) { e.Handled = true; return; } // meant for the game on top, controller keys included
        if (e.Key == VirtualKey.F9 && ToggleProbe()) { e.Handled = true; return; }
        if (sheetKind == SheetKind.Keyboard && TypeKey(e.Key)) { e.Handled = true; return; }
        if (sheetKind == SheetKind.Pin && PinKey(e.Key)) { e.Handled = true; return; }
        PadCommand? c = e.Key switch
        {
            VirtualKey.Up => PadCommand.Up, VirtualKey.Down => PadCommand.Down, VirtualKey.Left => PadCommand.Left, VirtualKey.Right => PadCommand.Right,
            VirtualKey.Escape or VirtualKey.Back => PadCommand.Back, VirtualKey.PageUp => PadCommand.TabLeft, VirtualKey.PageDown => PadCommand.TabRight,
            VirtualKey.Enter or VirtualKey.Space => PadCommand.Accept,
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
        if (SheetOpen) { Sound(ElementSoundKind.Hide); sheetCancel?.Invoke(); return; }
        if (page is Page.Game or Page.Store or Page.Entry) { Go(beforeDetail); return; }
        if (page != Page.Home) { Go(Page.Home); return; }
        ConfirmExit();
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
                // Going up or down between rows, the first item of the row wins over a far one (like a console dashboard).
                var score = (overlap ? 0 : 100000) + Math.Max(0, along) + Math.Abs(across) * (horizontal ? 2 : 0.5);
                if (score < bestScore) { bestScore = score; best = b; }
            }
            if (best is null) { Sound(ElementSoundKind.Focus); return; } // the edge: a soft tick, nothing moves
            best.Focus(FocusState.Keyboard);
            Sound(ElementSoundKind.Focus);
            var d = direction switch { FocusNavigationDirection.Left => (-1f, 0f), FocusNavigationDirection.Right => (1f, 0f), FocusNavigationDirection.Up => (0f, -1f), _ => (0f, 1f) };
            Cosmos.Nudge(d.Item1, d.Item2);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen focus move"); }
    }
    private Windows.Foundation.Rect Bounds(FrameworkElement e) => e.TransformToVisual(Root).TransformBounds(new Windows.Foundation.Rect(0, 0, e.ActualWidth, e.ActualHeight));
    private static Windows.Foundation.Point Center(Windows.Foundation.Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private void InvokeFocused()
    {
        if (FocusManager.GetFocusedElement(XamlRoot) is Button b && IsInside(b, SearchRoot)) { Sound(ElementSoundKind.Invoke); new ButtonAutomationPeer(b).Invoke(); }
        else FocusFirst();
    }

    // X / Y run the visible action showing that badge (the hero's or the sheet's), like the hints say.
    private void InvokeBadge(string badge)
    {
        var target = Descendants(SearchRoot).OfType<Button>().FirstOrDefault(b => Equals(b.Tag, "badge:" + badge) && b.Visibility == Visibility.Visible);
        if (target is null) return;
        Sound(ElementSoundKind.Invoke);
        new ButtonAutomationPeer(target).Invoke();
    }

    // New page elements join the visual tree on the next layout pass: focus after it.
    private void FocusSoon() => DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, FocusFirst);

    public void FocusFirst()
    {
        if (!IsOpen) return;
        var buttons = Descendants(SearchRoot).OfType<Button>().Where(b => b.IsTabStop && b.Visibility == Visibility.Visible && b.IsEnabled).ToList();
        Button? target = null;
        if (!SheetOpen && focusTag is { } tag) target = buttons.FirstOrDefault(b => Equals(b.Tag, tag));
        if (!SheetOpen) focusTag = null;
        if (!SheetOpen && defaultFocus is { } wanted) target ??= buttons.FirstOrDefault(b => Equals(b.Tag, wanted));
        target ??= buttons.FirstOrDefault();
        target?.Focus(FocusState.Keyboard);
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

    // The Fluent navigation sounds (Windows' own, quiet), only when Lotus sounds are on.
    private static void Sound(ElementSoundKind kind)
    {
        try { ElementSoundPlayer.Play(kind); } catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen sound"); }
    }

    private static CultureInfo Culture => CultureInfo.CurrentCulture;
    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private string Ago(DateTimeOffset since) => Duration(DateTimeOffset.Now - since);
    private string Duration(TimeSpan t) => t.TotalMinutes < 1 ? T["BsMomentAgo"] : t.TotalHours < 1 ? T.Format("BsMinutes", (int)t.TotalMinutes) : T.Format("BsHours", (int)t.TotalHours, t.Minutes);
    private string When(DateTimeOffset at)
    {
        var days = (DateTime.Today - at.LocalDateTime.Date).Days;
        return days <= 0 ? T["BsToday"] : days == 1 ? T["BsYesterday"] : T.Format("BsDaysAgo", days);
    }
}
