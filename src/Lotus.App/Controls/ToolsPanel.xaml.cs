using Lotus.Core.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

public sealed partial class ToolsPanel : UserControl
{
    public ToolsPanel()
    {
        InitializeComponent();
        Hub.SizeChanged += (_, e) => Arrange(e.NewSize.Width); // once: tiles are rebuilt on every visit
        // The Check-up outlives this tab: drop the ring handler when the tab leaves the screen.
        Unloaded += (_, _) => { if (!IsLoaded && ringSource is not null && ringHandler is not null) { ringSource.PropertyChanged -= ringHandler; ringSource = null; ringHandler = null; } };
        Loaded += async (_, _) =>
        {
            if (DataContext is not ToolsViewModel vm) return;
            BuildTiles(vm);
            // Arrived from Home or the PC X-ray with a tool in mind: open it; "checkup" also starts the Check-up right away.
            if (PendingOpen is { } id) { PendingOpen = null; await OpenPendingAsync(vm, id); }
            await vm.RefreshAsync();
        };
    }
    public static string? PendingOpen { get; set; }
    private async Task OpenPendingAsync(ToolsViewModel vm, string id)
    {
        if (!cards.ContainsKey(id)) return;
        Open(id);
        if (id == "checkup" && vm.Checkup is { Busy: false } c) { try { await c.RunAsync(); } catch (Exception ex) { Serilog.Log.Warning(ex, "Check-up from Home"); } }
    }

    // ---- Hub (premium 3.0): three highlight cards and two balanced panels, filtered by category pills and search ----
    private readonly Dictionary<string, FrameworkElement> cards = [];
    private sealed record HubItem(string Id, Button View, string Name, TextBlock Line, string Category);
    private readonly List<HubItem> highlights = [];
    private readonly List<(Border Panel, StackPanel Rows, TextBlock Count, List<HubItem> Items)> panels = [];
    private readonly List<(ToggleButton Button, string? Category)> categoryButtons = [];
    private string? selectedCategory;
    // Categories used by the filter pills (the same four groups as before).
    private static readonly (string Title, string[] Ids)[] Groups =
    [
        ("ToolGroupClean", ["clean", "temp", "store", "unin"]),
        ("ToolGroupSpeed", ["proc", "mem", "startup", "monitor", "features", "overlays"]),
        ("ToolGroupDiagnose", ["crash", "health", "disk", "drivers"]),
        ("ToolGroupSystem", ["windows", "net"]),
    ];
    // Each slot shows its first available tool (the simpler fallback only when the full tool is missing).
    private static readonly string[][] HighlightSlots = [["clean", "temp"], ["proc", "mem"], ["drivers"]];
    private static readonly (string Title, string[][] Slots)[] PanelDefs =
    [
        ("ToolPanelSystem", [["store"], ["unin"], ["startup"], ["windows"], ["net"]]),
        ("ToolPanelGames", [["monitor"], ["features"], ["overlays"], ["crash"], ["health", "disk"]]),
    ];
    private static readonly Dictionary<string, (string Glyph, string Title, string Status)> Defs = new()
    {
        ["clean"] = ("", "ClTitle", "Clean.TileStatus"), ["proc"] = ("", "PrTitle", "Processes.TileStatus"), ["store"] = ("", "StTitle", "Storage.TileStatus"), ["startup"] = ("", "SuTitle", "Startup.TileStatus"),
        ["monitor"] = ("", "MnTitle", "Gaming.MonitorTile"), ["features"] = ("", "GfTitle", "Gaming.FeaturesTile"), ["crash"] = ("", "CrashTitle", "Crashes.TileStatus"), ["windows"] = ("", "WuTitle", "Upkeep.TileStatus"),
        ["mem"] = ("", "ToolMemTitle", "MemoryStatus"), ["temp"] = ("", "ToolTempTitle", "TempStatus"), ["unin"] = ("", "UninTitle", "Uninstall.Summary"), ["net"] = ("", "ToolNetTile", "NetTileStatus"),
        ["health"] = ("", "DkTitle", "DiskTool.TileStatus"), ["disk"] = ("", "ToolDiskTitle", "DiskTileStatus"), ["drivers"] = ("", "ToolDriverTitle", "DriverStatus"), ["overlays"] = ("", "OvTitle", "Overlays.Summary"),
    };
    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];
    private static string CategoryOf(string id) => Groups.First(g => g.Ids.Contains(id)).Title;
    private void BuildTiles(ToolsViewModel vm)
    {
        if (highlights.Count > 0 || panels.Count > 0) return;
        cards["mem"] = MemCard; cards["temp"] = TempCard; cards["clean"] = CleanCard; cards["proc"] = ProcCard; cards["store"] = StoreCard; cards["startup"] = StartCard; cards["health"] = HealthCard; cards["monitor"] = MonitorCard; cards["features"] = FeaturesCard; cards["crash"] = CrashCard; cards["windows"] = UpkeepCard; cards["checkup"] = CheckupCard; cards["unin"] = UninCard; cards["net"] = NetCard; cards["disk"] = DiskCard; cards["drivers"] = DriverCard; cards["overlays"] = OverlayCard;
        cards["colors"] = ColorCard;
        StyleChrome();
        foreach (var key in new string?[] { null }.Concat(Groups.Select(g => (string?)g.Title)))
        {
            var filter = new ToggleButton { Content = vm.Text[key ?? "ToolsAllShort"], IsChecked = key is null, FontSize = 12,
                Padding = new Thickness(14, 6, 14, 6), CornerRadius = new(14), MinWidth = 0 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(filter, "tools-filter-" + (key ?? "all"));
            var category = key;
            filter.Click += (_, _) =>
            {
                selectedCategory = category;
                foreach (var item in categoryButtons) item.Button.IsChecked = item.Category == category;
                FilterTiles();
            };
            CategoryFilters.Children.Add(filter); categoryButtons.Add((filter, key));
        }
        foreach (var slot in HighlightSlots)
            if (slot.FirstOrDefault(id => Available(vm, id)) is { } id) highlights.Add(HighlightCard(vm, id));
        foreach (var (title, slots) in PanelDefs)
        {
            var items = slots.Select(s => s.FirstOrDefault(id => Available(vm, id))).OfType<string>().Select(id => PanelRow(vm, id)).ToList();
            if (items.Count == 0) continue;
            var rows = new StackPanel();
            var count = new TextBlock { FontSize = 11, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center };
            var head = new Grid { Padding = new Thickness(16, 12, 16, 12), BorderBrush = Res("DividerBrush"), BorderThickness = new Thickness(0, 0, 0, 1) };
            head.ColumnDefinitions.Add(new()); head.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            head.Children.Add(new TextBlock { Text = vm.Text[title].ToUpper(System.Globalization.CultureInfo.CurrentCulture), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                CharacterSpacing = 140, Foreground = Res("RoseBrush"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(count, 1); head.Children.Add(count);
            var body = new StackPanel(); body.Children.Add(head); body.Children.Add(rows);
            var panel = new Border { Child = body, Background = Res("CardBrush"), BorderBrush = Res("CardBorderBrush"), BorderThickness = new Thickness(1),
                CornerRadius = (CornerRadius)Application.Current.Resources["CardRadius"], VerticalAlignment = VerticalAlignment.Top };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(panel, "tools-panel-" + panels.Count);
            panels.Add((panel, rows, count, items));
        }
        // One ring handler at a time (this runs on every build), and none while the tab is off screen.
        if (ringSource is not null && ringHandler is not null) ringSource.PropertyChanged -= ringHandler;
        ringSource = null; ringHandler = null;
        if (vm.Checkup is { } checkup)
        {
            ringHandler = (_, _) => DispatcherQueue.TryEnqueueSafe(() => { if (IsLoaded) UpdateRing(checkup); });
            checkup.PropertyChanged += ringHandler; ringSource = checkup; UpdateRing(checkup);
        }
        FilterTiles();
    }
    // Theme brushes only (light and dark themes stay correct); hover keeps the card's own colors.
    private void StyleChrome()
    {
        SafetyPill.Background = Res("AccentSoftBrush"); SafetyPill.BorderBrush = Res("CardBorderBrush");
        StudioCard.Background = Res("HeroBrush"); StudioCard.BorderBrush = Res("CardBorderBrush");
        Hover(StudioCard, "CardHoverBrush", "CardHoverBorderBrush");
    }
    private static void Hover(Button button, string background, string? border)
    {
        button.Resources["ButtonBackgroundPointerOver"] = Res(background); button.Resources["ButtonBackgroundPressed"] = Res(background);
        if (border is not null) { button.Resources["ButtonBorderBrushPointerOver"] = Res(border); button.Resources["ButtonBorderBrushPressed"] = Res(border); }
    }
    private static TextBlock Bound(string path, double size, string brush)
    {
        var text = new TextBlock { FontSize = size, Foreground = Res(brush), TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
        text.SetBinding(TextBlock.TextProperty, new Microsoft.UI.Xaml.Data.Binding { Path = new PropertyPath(path) });
        return text;
    }
    private HubItem HighlightCard(ToolsViewModel vm, string id)
    {
        var (glyph, title, status) = Defs[id];
        var name = new TextBlock { Text = vm.Text[title], FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        TextBlock badge = id switch
        {
            "drivers" => Bound("DriverShort", 11, "RoseBrush"),
            "proc" or "mem" => new TextBlock { Text = vm.Text["ToolBadgeLive"], FontSize = 11, Foreground = Res("RoseBrush") },
            _ => new TextBlock { Text = vm.Text["ToolBadgeLowRisk"], FontSize = 11, Foreground = Res("SuccessBrush") },
        };
        if (id == "drivers") { badge.FontFamily = new FontFamily("Consolas"); badge.MaxLines = 1; }
        var titles = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center }; titles.Children.Add(name); titles.Children.Add(badge);
        var top = new Grid { ColumnSpacing = 10 };
        top.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); top.ColumnDefinitions.Add(new()); top.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        top.Children.Add(new Border { Width = 36, Height = 36, CornerRadius = new(10), Background = Res("AccentSoftBrush"), BorderBrush = Res("CardBorderBrush"), BorderThickness = new Thickness(1),
            Child = new FontIcon { Glyph = glyph, FontSize = 16, Foreground = Res("RoseBrush") } });
        Grid.SetColumn(titles, 1); top.Children.Add(titles);
        var arrow = new FontIcon { Glyph = "", FontSize = 11, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Top };
        Grid.SetColumn(arrow, 2); top.Children.Add(arrow);
        var line = Bound(status, 12, "MutedBrush"); line.LineHeight = 17;
        var content = new StackPanel { Spacing = 12 }; content.Children.Add(top); content.Children.Add(line);
        var card = new Button
        {
            Padding = new Thickness(16), CornerRadius = (CornerRadius)Application.Current.Resources["CardRadius"], HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
            Background = Res("CardBrush"), BorderBrush = Res("CardBorderBrush"), BorderThickness = new Thickness(1), Content = content, Tag = id
        };
        return Wire(vm, card, id, title, line);
    }
    private HubItem PanelRow(ToolsViewModel vm, string id)
    {
        var (_, title, status) = Defs[id];
        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = vm.Text[title], FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var line = Bound(status, 11, "MutedBrush"); line.MaxLines = 1; text.Children.Add(line);
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new()); grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.Children.Add(text);
        if (id == "unin")
        {
            // Number of installed programs, shown only once the list was actually read.
            var number = Bound("Uninstall.CountBadge", 11, "MainTextBrush"); number.FontFamily = new FontFamily("Consolas");
            var chip = new Border { CornerRadius = new(6), Padding = new Thickness(8, 2, 8, 2), Background = Res("SubtleBrush"), VerticalAlignment = VerticalAlignment.Center, Child = number };
            chip.SetBinding(VisibilityProperty, new Microsoft.UI.Xaml.Data.Binding { Path = new PropertyPath("Uninstall.CountBadge"), Converter = (Microsoft.UI.Xaml.Data.IValueConverter)Application.Current.Resources["PresenceVisibility"] });
            Grid.SetColumn(chip, 1); grid.Children.Add(chip);
        }
        var arrow = new FontIcon { Glyph = "", FontSize = 11, Foreground = Res("MutedBrush"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(arrow, 2); grid.Children.Add(arrow);
        var row = new Button
        {
            Padding = new Thickness(16, 12, 16, 12), CornerRadius = new(0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderBrush = Res("DividerBrush"), BorderThickness = new Thickness(0, 1, 0, 0), Content = grid, Tag = id
        };
        return Wire(vm, row, id, title, line);
    }
    private HubItem Wire(ToolsViewModel vm, Button view, string id, string title, TextBlock line)
    {
        Hover(view, "CardHoverBrush", view.CornerRadius.TopLeft > 0 ? "CardHoverBorderBrush" : null);
        Motion.SetPress(view, true);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(view, "tools-tile-" + id);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(view, vm.Text[title]);
        ToolTipService.SetToolTip(view, vm.Text["ToolOpen"]);
        view.Click += (_, _) => Open(id);
        return new(id, view, vm.Text[title], line, CategoryOf(id));
    }
    // Check-up ring: items in order out of items checked (measured counts, not a score). Busy shows the spinner.
    private Lotus.Core.Maintenance.CheckupViewModel? ringSource;
    private System.ComponentModel.PropertyChangedEventHandler? ringHandler;
    private void UpdateRing(Lotus.Core.Maintenance.CheckupViewModel c)
    {
        var total = c.Good + c.Tips + c.Attention;
        var show = c.Done && !c.Busy && total > 0;
        HealthRing.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        HealthIcon.Visibility = !show && !c.Busy ? Visibility.Visible : Visibility.Collapsed;
        HealthLabel.Text = show ? $"{c.Good}/{total}" : "";
        if (show)
        {
            var circumference = Math.PI * (56 - 4.5) / 4.5; // in stroke-thickness units, as StrokeDashArray expects
            HealthRing.StrokeDashArray = new DoubleCollection { Math.Max(.01, c.Good / (double)total * circumference), circumference + 1 };
            HealthRing.Stroke = Res(c.Attention > 0 ? "WarningBrush" : "SuccessBrush");
        }
        if (HealthLabel.Parent is FrameworkElement tipHost) ToolTipService.SetToolTip(tipHost, show && DataContext is ToolsViewModel vm ? vm.Text.Format("CkRingTip", c.Good, total) : null);
    }
    private static bool Available(ToolsViewModel vm, string id) => id switch
    {
        "unin" => vm.Uninstall is not null, "clean" => vm.Clean is not null, "proc" => vm.Processes is not null, "store" => vm.Storage is not null,
        "startup" => vm.Startup is not null, "health" => vm.DiskTool is not null, "monitor" or "features" => vm.Gaming is not null, "crash" => vm.Crashes is not null,
        "windows" => vm.Upkeep is not null, "overlays" => vm.Overlays is not null,
        "disk" => vm.DiskTool is null, // Saúde do Disco replaces the short list
        "mem" => vm.Processes is null, // Memória e Processos replaces the simple list
        "temp" => vm.Clean is null, // Lotus Clean covers the temporary files (and much more)
        _ => true,
    };
    private void OnToolSearch(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => FilterTiles();
    private bool Matches(HubItem item, string query) => (selectedCategory is null || item.Category == selectedCategory) &&
        (query.Length == 0 || Fold(item.Name).Contains(query) || Fold(item.Line.Text ?? "").Contains(query));
    // Hides what does not match and re-lays out the rest, so no empty slot or empty panel is ever left behind.
    private void FilterTiles()
    {
        var query = Fold(ToolSearch.Text.Trim());
        foreach (var item in highlights) item.View.Visibility = Matches(item, query) ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (panel, rows, count, items) in panels)
        {
            rows.Children.Clear();
            foreach (var item in items.Where(i => Matches(i, query)))
            {
                item.View.BorderThickness = new Thickness(0, rows.Children.Count == 0 ? 0 : 1, 0, 0);
                rows.Children.Add(item.View);
            }
            count.Text = DataContext is ToolsViewModel vm ? vm.Text.Format(rows.Children.Count == 1 ? "ToolPanelCountOne" : "ToolPanelCount", rows.Children.Count) : "";
            panel.Visibility = rows.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        var any = highlights.Any(h => h.View.Visibility == Visibility.Visible) || panels.Any(p => p.Rows.Children.Count > 0);
        ToolSearchEmpty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        Arrange(Hub.ActualWidth);
    }
    private static string Fold(string text)
    {
        var d = text.Normalize(System.Text.NormalizationForm.FormD);
        return new string(d.Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
    }
    // Responsive grid: duo 7/5, highlights in as many columns as there are visible cards, panels 50/50; one column when narrow.
    private void Arrange(double width)
    {
        if (width < 1) width = 1200;
        var wide = width >= 900;
        var checkup = CheckupHero.Visibility == Visibility.Visible;
        Duo.ColumnDefinitions[0].Width = checkup ? new GridLength(7, GridUnitType.Star) : new GridLength(0);
        Duo.ColumnDefinitions[1].Width = wide || !checkup ? new GridLength(5, GridUnitType.Star) : new GridLength(0);
        if (!wide && checkup) Duo.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(StudioCard, wide || !checkup ? 1 : 0); Grid.SetRow(StudioCard, wide || !checkup ? 0 : 1);
        Duo.ColumnSpacing = wide && checkup ? 16 : 0;

        var searchBeside = width >= 760;
        FilterBar.ColumnDefinitions[1].Width = searchBeside ? new GridLength(300) : new GridLength(0);
        Grid.SetColumn(ToolSearch, searchBeside ? 1 : 0); Grid.SetRow(ToolSearch, searchBeside ? 0 : 1);
        FilterBar.ColumnSpacing = searchBeside ? 12 : 0;

        var visible = highlights.Where(h => h.View.Visibility == Visibility.Visible).ToList();
        Place(Highlights, visible.Select(h => (FrameworkElement)h.View).ToList(), width >= 760 ? Math.Max(1, visible.Count) : 1);
        var shown = panels.Where(p => p.Panel.Visibility == Visibility.Visible).Select(p => (FrameworkElement)p.Panel).ToList();
        Place(Panels, shown, wide ? Math.Max(1, shown.Count) : 1);
    }
    private static void Place(Grid grid, List<FrameworkElement> items, int columns)
    {
        grid.Children.Clear(); grid.ColumnDefinitions.Clear(); grid.RowDefinitions.Clear();
        for (var c = 0; c < columns; c++) grid.ColumnDefinitions.Add(new());
        for (var r = 0; r < (items.Count + columns - 1) / columns; r++) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (var i = 0; i < items.Count; i++) { Grid.SetColumn(items[i], i % columns); Grid.SetRow(items[i], i / columns); grid.Children.Add(items[i]); }
        grid.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    private void OnStudioOpen(object sender, RoutedEventArgs e) => Open("colors");
    private void Open(string id)
    {
        ColorCard.Content = id == "colors" ? ColorCard.Content ?? new MonitorColorsPanel { DataContext = DataContext } : null;
        Hub.Visibility = Visibility.Collapsed; BackButton.Visibility = Visibility.Visible;
        foreach (var (key, card) in cards) card.Visibility = key == id ? Visibility.Visible : Visibility.Collapsed;
        if (id == "store" && DataContext is ToolsViewModel { Storage: { } st }) st.Load(); // drive space only; reading, no scan
        if (id == "startup" && DataContext is ToolsViewModel { Startup: { Rows.Count: 0 } su }) _ = su.LoadAsync(); // reading only
        if (id == "health" && DataContext is ToolsViewModel { DiskTool: { Rows.Count: 0 } dk }) _ = dk.LoadAsync(); // reading only
        if (id is "monitor" or "features" && DataContext is ToolsViewModel { Gaming: { Monitor: null, Rows.Count: 0 } gm }) _ = gm.LoadAsync(); // reading only
        if (id == "crash" && DataContext is ToolsViewModel { Crashes: { Loaded: false } cr }) _ = cr.LoadAsync(); // reading only
        if (id == "windows" && DataContext is ToolsViewModel { Upkeep: { Loaded: false } up }) _ = up.LoadAsync(); // reading only
        if (id == "drivers" && DataContext is ToolsViewModel tv) _ = tv.LoadShaderCacheAsync(); // reading only (NVIDIA driver settings)
        Motion.EnterPage(cards[id]);
    }
    private void OnBack(object sender, RoutedEventArgs e)
    {
        ColorCard.Content = null;
        foreach (var card in cards.Values) card.Visibility = Visibility.Collapsed;
        BackButton.Visibility = Visibility.Collapsed; Hub.Visibility = Visibility.Visible;
        Motion.EnterPage(Hub);
    }

    private async void OnScanOverlays(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Overlays: { } o }) { try { await o.ScanAsync(); } catch (Exception ex) { Serilog.Log.Warning(ex, "Overlay check"); } } }
    private async void OnRefresh(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel vm) await vm.RefreshAsync(); }

    // Always asks: lists the chosen apps and explains they close normally (unsaved work prompts stay with them).
    private async void OnCloseApps(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ToolsViewModel vm) return;
        var chosen = vm.Apps.Where(a => a.Selected).Select(a => a.Name).ToList();
        if (chosen.Count == 0) { await Confirm(vm.Text["ToolMemTitle"], vm.Text["ToolMemNoneChosen"], null, vm); return; }
        if (await Confirm(vm.Text["ToolMemConfirmTitle"], vm.Text.Format("ToolMemConfirmBody", string.Join(", ", chosen)), vm.Text["ToolMemClose"], vm))
            await vm.CloseSelectedAsync();
    }
    private async void OnCleanTemp(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel vm && await Confirm(vm.Text["ToolTempTitle"], vm.Text["ToolTempConfirm"], vm.Text["ToolTempClean"], vm))
            await vm.RecycleTempAsync();
    }
    // ---- Check-up: runs every read-only analysis, then shows the summary; each line opens its tool ----
    private async void OnCheckupRun(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ToolsViewModel { Checkup: { } c }) return;
        await c.RunAsync();
        if (c.Done && CheckupCard.Visibility != Visibility.Visible) Open("checkup");
    }
    private void OnCheckupOpen(object sender, RoutedEventArgs e) => Open("checkup");
    private void OnCheckupGo(object sender, RoutedEventArgs e) { if ((sender as FrameworkElement)?.Tag is string id && cards.ContainsKey(id)) Open(id); }

    // ---- Monitor and Windows gaming features (the same reversible actions as Otimizar) ----
    private async void OnMonitorRaise(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Gaming: { Monitor: { } m } g } vm
            && await Confirm(vm.Text.Format("MnConfirmTitle", m.MaxHz), vm.Text["MnConfirmBody"], g.RaiseLabel, vm))
            await g.ApplyAsync(Lotus.Core.Optimization.DisplayRefreshAction.FeatureId);
    }
    private async void OnMonitorUndo(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Gaming: { } g } vm && await Confirm(vm.Text["FeatConfirmUndoTitle"], vm.Text["FeatConfirmUndoBody"], vm.Text["MnUndo"], vm))
            await g.UndoAsync(Lotus.Core.Optimization.DisplayRefreshAction.FeatureId);
    }
    private async void OnMonitorSettings(object sender, RoutedEventArgs e) => await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:display-advanced"));
    private async void OnFeatureApply(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Gaming: { } g } vm && (sender as FrameworkElement)?.Tag is string id
            && await Confirm(vm.Text.Format("FeatConfirmTitle", vm.Text["FeatName" + id]), vm.Text["FeatConfirmBody"], vm.Text["GfApply"], vm))
            await g.ApplyAsync(id);
    }
    private async void OnFeatureUndo(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Gaming: { } g } vm && (sender as FrameworkElement)?.Tag is string id
            && await Confirm(vm.Text["FeatConfirmUndoTitle"], vm.Text["FeatConfirmUndoBody"], vm.Text["MnUndo"], vm))
            await g.UndoAsync(id);
    }
    // Only Windows Settings pages (ms-settings:) are opened from here.
    private async void OnFeatureSettings(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string uri && uri.StartsWith("ms-settings:", StringComparison.Ordinal)) await Windows.System.Launcher.LaunchUriAsync(new Uri(uri));
    }

    // ---- Game crashes and Windows upkeep ----
    private async void OnCrashRefresh(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Crashes: { } c }) await c.LoadAsync(); }
    private void OnOpenWindowsUpdateSettings(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Upkeep: { } u }) u.OpenWindowsUpdate(); }
    private void OnRestoreOpen(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Upkeep: { } u }) u.OpenSystemRestore(); }
    private async void OnRestoreCreate(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Upkeep: { } u } vm && await Confirm(vm.Text["WuRestoreConfirmTitle"], vm.Text["WuRestoreConfirmBody"], vm.Text["WuRestoreCreate"], vm))
            await u.CreateRestorePointAsync();
    }

    private async void OnMemoryEnable(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Upkeep: { } u } vm && await Confirm(vm.Text["MzConfirmTitle"], vm.Text["MzConfirmBody"], vm.Text["MzEnable"], vm))
            await u.EnableMemoryAsync();
    }
    private async void OnMemoryUndo(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Upkeep: { } u } vm && await Confirm(vm.Text["MzUndoConfirmTitle"], vm.Text["MzUndoConfirmBody"], vm.Text["MzUndo"], vm))
            await u.UndoMemoryAsync();
    }

    // ---- Disk health and system ----
    private async void OnDiskRefresh(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { DiskTool: { } d }) await d.LoadAsync(); }
    private async void OnDiskScan(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { DiskTool: { } d } vm && (sender as FrameworkElement)?.Tag is string letter
            && await Confirm(vm.Text.Format("DkScanTitle", letter), vm.Text["DkScanBody"], vm.Text["DkScanGo"], vm)) d.StartScan(letter);
    }
    private async void OnSystemLoad(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { SystemTool: { } s }) await s.LoadAsync(); }
    private async void OnSystemSfc(object sender, RoutedEventArgs e) => await Repair("sfc");
    private async void OnSystemDism(object sender, RoutedEventArgs e) => await Repair("dism");
    private async Task Repair(string tool)
    {
        if (DataContext is ToolsViewModel { SystemTool: { } s } vm && await Confirm(vm.Text[tool == "sfc" ? "SySfc" : "SyDism"], vm.Text[tool == "sfc" ? "SySfcBody" : "SyDismBody"], vm.Text["SyRepairGo"], vm)) s.StartRepair(tool);
    }

    // ---- Windows startup ----
    private async void OnStartupRefresh(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Startup: { } s }) await s.LoadAsync(); }
    private async void OnStartupToggle(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ToolsViewModel { Startup: { } s } vm || (sender as FrameworkElement)?.DataContext is not Lotus.Core.Maintenance.StartupToolRow row) return;
        var on = row.IsDisabled;
        if (await Confirm(vm.Text.Format(on ? "SuConfirmOnTitle" : "SuConfirmOffTitle", row.Title), vm.Text[on ? "SuConfirmOnBody" : "SuConfirmOffBody"], row.ToggleLabel, vm)) await s.ToggleAsync(row);
    }

    // ---- Files and storage ----
    private async void OnStoreScan(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Storage: { } s }) await s.ScanAsync(); }
    private void OnStoreCancel(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Storage: { } s }) s.Cancel(); }
    private void OnStoreReveal(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Storage: { } s } && (sender as FrameworkElement)?.DataContext is Lotus.Core.Maintenance.StorageRow row) s.Reveal(row); }
    // Lists what goes to the Recycle Bin; for duplicates one copy of each content must stay.
    private async void OnStoreRecycle(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ToolsViewModel { Storage: { } s } vm) return;
        var chosen = s.Chosen;
        if (chosen.Count == 0) { await Confirm(vm.Text["StTitle"], vm.Text["StNoneChosen"], null, vm); return; }
        if (!s.KeepsOneCopyOfEach()) { await Confirm(vm.Text["StTitle"], vm.Text["StKeepOne"], null, vm); return; }
        var names = string.Join(", ", chosen.Take(8).Select(r => r.Title)) + (chosen.Count > 8 ? vm.Text.Format("StAndMore", chosen.Count - 8) : "");
        if (await Confirm(vm.Text["StConfirmTitle"], vm.Text.Format("StConfirmBody", chosen.Count, s.Size(s.ChosenBytes), names), vm.Text["StRecycle"], vm)) await s.RecycleSelectedAsync();
    }

    // ---- Memory and processes ----
    private async void OnProcRefresh(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Processes: { } p }) await p.RefreshAsync(); }
    private void OnProcToggleList(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Processes: { } p } && (sender as FrameworkElement)?.DataContext is Lotus.Core.Maintenance.ProcessRow row) p.ToggleInList(row); }
    private void OnProcToggleKeep(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Processes: { } p } && (sender as FrameworkElement)?.DataContext is Lotus.Core.Maintenance.ProcessRow row) p.ToggleKeep(row); }
    private async void OnProcPickList(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { Processes: { } p } vm && p.SelectCloseList() == 0) await Confirm(vm.Text["PrTitle"], vm.Text["PrListEmpty"], null, vm);
    }
    private async void OnProcClose(object sender, RoutedEventArgs e) => await CloseProcesses(false);
    private async void OnProcForce(object sender, RoutedEventArgs e) => await CloseProcesses(true);
    // Always asks, naming each program; forcing gets its own, stronger warning (unsaved work is lost).
    private async Task CloseProcesses(bool force)
    {
        if (DataContext is not ToolsViewModel { Processes: { } p } vm) return;
        var chosen = p.Chosen;
        if (chosen.Count == 0) { await Confirm(vm.Text["PrTitle"], vm.Text["PrNoneChosen"], null, vm); return; }
        var names = string.Join(", ", chosen.Select(r => r.Name));
        if (await Confirm(vm.Text[force ? "PrForceTitle" : "PrConfirmTitle"], vm.Text.Format(force ? "PrForceBody" : "PrConfirmBody", names), vm.Text[force ? "PrForceGo" : "PrClose"], vm))
            await p.CloseSelectedAsync(force);
    }

    // ---- Lotus Clean ----
    private async void OnCleanAnalyze(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Clean: { } c }) await c.AnalyzeAsync(); }
    private void OnCleanCancel(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Clean: { } c }) c.Cancel(); }
    private void OnCleanPickSafe(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Clean: { } c }) c.SelectRecommended(); }
    private void OnCleanPickNone(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel { Clean: { } c }) c.SelectNone(); }
    // Always asks, listing what will go; the Recycle Bin gets its own warning (emptying it cannot be undone).
    private async void OnCleanRun(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ToolsViewModel { Clean: { } c } vm) return;
        var chosen = c.Rows.Where(r => r.Selected && r.CanSelect).ToList();
        if (chosen.Count == 0) return;
        var body = vm.Text.Format("ClConfirmBody", c.Size(c.SelectedBytes), string.Join(", ", chosen.Select(r => r.Title)));
        if (chosen.Any(r => r.Id == "RecycleBin")) body += "\n\n" + vm.Text["ClConfirmBin"];
        if (await Confirm(vm.Text["ClConfirmTitle"], body, vm.Text["ClClean"], vm)) await c.CleanAsync();
    }
    private async void OnTestNet(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel vm) await vm.TestConnectionAsync(); }
    private async void OnCheckDrivers(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel vm) await vm.CheckDriversAsync(); }
    // Only NVIDIA's own driver page (validated in the service) and Windows' optional updates page.
    private async void OnOpenGpuUpdate(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { GpuUpdateUrl: { } url } && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host.EndsWith("nvidia.com", StringComparison.OrdinalIgnoreCase))
            await Windows.System.Launcher.LaunchUriAsync(u);
    }
    private async void OnOpenWindowsUpdate(object sender, RoutedEventArgs e) =>
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:windowsupdate-optionalupdates"));
    private async void OnTestDns(object sender, RoutedEventArgs e) { if (DataContext is ToolsViewModel vm) await vm.BenchmarkDnsAsync(); }
    private async void OnApplyDns(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel vm && await Confirm(vm.RecommendedDnsLabel, vm.Text["ToolDnsConfirm"], vm.Text["FeatConfirm"], vm))
            await vm.ApplyDnsAsync();
    }
    private async void OnRestoreDns(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel vm && await Confirm(vm.Text["ToolDnsRestore"], vm.Text["ToolDnsRestoreConfirm"], vm.Text["FeatConfirm"], vm))
            await vm.RestoreDnsAsync();
    }
    // Opens only the GPU maker's official driver page; Lotus never downloads or installs drivers.
    private async void OnOpenDriverSite(object sender, RoutedEventArgs e)
    {
        if (DataContext is ToolsViewModel { DriverUrl: { } url } && url.StartsWith("https://", StringComparison.Ordinal))
            await Windows.System.Launcher.LaunchUriAsync(new Uri(url));
    }

    private async Task<bool> Confirm(string title, string body, string? primary, ToolsViewModel vm)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = title, RequestedTheme = ThemePalette.Element, DefaultButton = ContentDialogButton.Close,
            Content = RichText.Block(body), CloseButtonText = vm.Text[primary is null ? "GsClose" : "DlgCancel"]
        };
        if (primary is not null) dialog.PrimaryButtonText = primary;
        return await dialog.ShowQueuedAsync() == ContentDialogResult.Primary;
    }
}
