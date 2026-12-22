using Lotus.Core.Diary;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Lotus.App.Controls;

// "Meu diário": the player's profile, progress, badges and every logged game. A click on a game edits it.
public sealed partial class DiaryPanel : UserControl
{
    public event EventHandler? GameListRequested;
    private DiaryViewModel? Vm => DataContext as DiaryViewModel;
    public DiaryPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => { Hook(); Render(); PaintShowcase(); };
        // The page is kept between visits: listen again each time it shows (once was not enough: from the second visit on,
        // changes no longer reached the chips and the level).
        DataContextChanged += (_, _) => { if (IsLoaded) { Hook(); Render(); } };
        WhileShown.Hook(this, Hook, Unhook);
    }

    private DiaryViewModel? hooked;
    private void Hook()
    {
        if (ReferenceEquals(hooked, Vm)) return;
        Unhook();
        if (Vm is not { } vm) return;
        hooked = vm; vm.PropertyChanged += OnVm; vm.Showcase.CollectionChanged += OnShowcaseChanged;
    }
    private void Unhook()
    {
        if (hooked is not { } vm) return;
        hooked = null; vm.PropertyChanged -= OnVm; vm.Showcase.CollectionChanged -= OnShowcaseChanged;
    }

    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DiaryViewModel.LevelPercent) or nameof(DiaryViewModel.Progress)) DispatcherQueue.TryEnqueueSafe(Render);
        if (e.PropertyName is nameof(DiaryViewModel.Section)) DispatcherQueue.TryEnqueueSafe(() => ShowSection(animate: true));
        if (e.PropertyName is nameof(DiaryViewModel.GenreOptions) or nameof(DiaryViewModel.ActiveFilters) or nameof(DiaryViewModel.Tab)) DispatcherQueue.TryEnqueueSafe(BuildChips);
        if (e.PropertyName is nameof(DiaryViewModel.ViewMode)) DispatcherQueue.TryEnqueueSafe(PaintView);
    }

    // Games, achievements or Steam. The bar follows the view model (a toast can open "Conquistas" directly).
    private bool showing;
    private void ShowSection(bool animate)
    {
        if (Vm is not { } vm) return;
        showing = true;
        SectionBar.SelectedItem = vm.Section switch { "stats" => SectionStats, "trophies" => SectionTrophies, "steam" => SectionSteam, _ => SectionGames };
        showing = false;
        var target = vm.Section switch { "stats" => (FrameworkElement)StatsArea, "trophies" => TrophiesArea, "steam" => SteamArea, _ => GamesArea };
        foreach (var area in new FrameworkElement[] { GamesArea, StatsArea, TrophiesArea, SteamArea })
            area.Visibility = area == target ? Visibility.Visible : Visibility.Collapsed;
        if (animate) Motion.EnterPage(target);
        if (target == TrophiesArea) TrophiesArea.Celebrate();
        // Opened on one game (from a game page): bring that game into view.
        if (target == SteamArea && vm.Achievements?.HasSelected == true)
            DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => SteamArea.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = Motion.Active, VerticalAlignmentRatio = 0 }));
    }
    private void OnRecap(object? sender, int year) => MainWindow.Shell?.OpenDiaryRecap(year);
    private void OnSection(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (showing || Vm is not { } vm || sender.SelectedItem?.Tag is not string id || id == vm.Section) return;
        UiSound.Play(UiSound.Cue.Toggle);
        vm.Section = id;
    }

    private string? shownAvatar, shownChips;
    private void Render()
    {
        if (Vm is not { } vm) return;
        FullInitial.Text = Initial.Text = vm.Name.Length > 0 ? char.ToUpperInvariant(vm.Name[0]).ToString() : "P";
        Picture.Visibility = FullPicture.Visibility = Visibility.Collapsed;
        if (vm.Avatar is { Length: > 0 } a && File.Exists(a))
        {
            var stamp = a + File.GetLastWriteTimeUtc(a).Ticks; // decode the picture again only when it changed
            if (shownAvatar != stamp) { shownAvatar = stamp; FullPictureBrush.ImageSource = PictureBrush.ImageSource = new BitmapImage(new Uri(a)) { DecodePixelWidth = 200 }; }
            Picture.Visibility = FullPicture.Visibility = Visibility.Visible;
        }
        PaintHeader();
        // XP bar glides to its value.
        var target = vm.LevelPercent; var from = XpBar.Value;
        Motion.Tween(XpBar, TimeSpan.FromMilliseconds(800), p => XpBar.Value = FullXpBar.Value = from + (target - from) * p, Motion.EaseOutQuart);
        PaintTabs();
        BuildChips(); PaintView();
        _ = vm.Deals?.RefreshAsync();
        ShowSection(animate: false);
    }

    // Status tabs ("Todos 7", "Jogando 2"…) as a SelectorBar, the same style as the sections and the layout switch.
    // Items are updated in place so the selection pill doesn't jump when the counts change.
    private bool painting;
    private void PaintTabs()
    {
        if (Vm is not { } vm) return;
        DispatcherQueue.TryEnqueueSafe(() =>
        {
            painting = true;
            try
            {
                var tabs = vm.Tabs.ToList();
                if (TabBar.Items.Count != tabs.Count) { TabBar.Items.Clear(); foreach (var _ in tabs) TabBar.Items.Add(new SelectorBarItem()); }
                for (var i = 0; i < tabs.Count; i++)
                {
                    var item = TabBar.Items[i];
                    item.Text = $"{tabs[i].Label}  {tabs[i].Count}"; item.Tag = tabs[i].Id;
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(item, $"{tabs[i].Label} {tabs[i].Count}");
                    if (tabs[i].Id == vm.Tab && TabBar.SelectedItem != item) TabBar.SelectedItem = item;
                }
            }
            finally { painting = false; }
        });
    }

    private void OnTabBar(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (painting || Vm is not { } vm || sender.SelectedItem?.Tag is not string id || id == vm.Tab) return;
        vm.Tab = id; UiSound.Play(UiSound.Cue.Toggle); PaintTabs();
    }
    private void OnSearch(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) { if (Vm is { } vm && args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) vm.Query = sender.Text; }
    private void OnEntry(object sender, RoutedEventArgs e) { if (sender is FrameworkElement { DataContext: DiaryCard card }) MainWindow.Shell?.OpenDiaryEditor(card.Entry); }

    // ---- Layout switch ----
    private void OnViewBar(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (painting || Vm is not { } vm || sender.SelectedItem?.Tag is not string mode || mode == vm.ViewMode) return;
        vm.ViewMode = mode; UiSound.Play(UiSound.Cue.Toggle);
    }
    // The active layout is the selected item of the layout SelectorBar.
    private void PaintView()
    {
        if (Vm is not { } vm) return;
        var item = new[] { ViewGrid, ViewList, ViewTable }.FirstOrDefault(i => (string)i.Tag == vm.ViewMode);
        if (item is null || ViewBar.SelectedItem == item) return;
        painting = true;
        try { ViewBar.SelectedItem = item; } finally { painting = false; }
    }
    private async void OnDeal(object sender, RoutedEventArgs e) { if (sender is FrameworkElement { DataContext: DealRow d } && Uri.TryCreate(d.StoreUrl, UriKind.Absolute, out var u)) await Windows.System.Launcher.LaunchUriAsync(u); }
    private void OnGridItem(object sender, ItemClickEventArgs e) { if (e.ClickedItem is DiaryCard card) MainWindow.Shell?.OpenDiaryEditor(card.Entry); }
    // Table headers sort by that column (a second click on the same column goes back to "recent").
    private void OnColumnSort(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || sender is not FrameworkElement { Tag: string sort }) return;
        vm.Sort = vm.Sort == sort ? "recent" : sort;
    }
    private void OnClearFilters(object sender, RoutedEventArgs e) { Vm?.ClearFilters(); UiSound.Play(UiSound.Cue.Toggle); }

    // ---- Filter chips: one dropdown per dimension, built from the player's own games ----
    private void BuildChips()
    {
        if (Vm is not { } vm) return;
        // Five menus with every genre, store and year: built again only when one of them changed.
        static string Of(IReadOnlyList<DiaryTab> tabs, string? current) => string.Join(",", tabs.Select(t => t.Id + t.Label + t.Count)) + ">" + current;
        var signature = string.Join("|", vm.Text.Language, Of(vm.GenreOptions, vm.Genre), Of(vm.PlatformOptions, vm.Platform), Of(vm.StoreOptions, vm.Store), Of(vm.RatingOptions, vm.RatingBand), Of(vm.YearOptions, vm.Year),
            string.Join(",", vm.SavedFilters.Select(f => f.ToString())), vm.HasFilters, vm.Tab);
        if (signature == shownChips && FilterChips.Children.Count > 0) return;
        shownChips = signature;
        FilterChips.Children.Clear();
        Chip(vm.Text["DyFilterGenre"], vm.GenreOptions, vm.Genre, v => vm.Genre = v, "genre");
        Chip(vm.Text["DyFilterPlatform"], vm.PlatformOptions, vm.Platform, v => vm.Platform = v, "platform");
        Chip(vm.Text["DyFilterStore"], vm.StoreOptions, vm.Store, v => vm.Store = v, "store");
        Chip(vm.Text["DyFilterRating"], vm.RatingOptions, vm.RatingBand, v => vm.RatingBand = v, "rating");
        Chip(vm.Text["DyFilterYear"], vm.YearOptions, vm.Year, v => vm.Year = v, "year");
        SavedChip(vm);

        void Chip(string title, IReadOnlyList<DiaryTab> options, string? current, Action<string?> set, string id)
        {
            if (options.Count == 0) return;
            var label = current is null ? title : $"{title}: {options.FirstOrDefault(o => o.Id == current)?.Label ?? current}";
            var menu = new MenuFlyout();
            var any = new RadioMenuFlyoutItem { Text = vm.Text["DyFilterAny"], GroupName = id, IsChecked = current is null };
            any.Click += (_, _) => set(null); menu.Items.Add(any);
            foreach (var o in options)
            {
                var item = new RadioMenuFlyoutItem { Text = $"{o.Label}  ({o.Count})", GroupName = id, IsChecked = o.Id == current };
                item.Click += (_, _) => set(o.Id); menu.Items.Add(item);
            }
            FilterChips.Children.Add(ChipButton(label, current is not null, menu, "diary-filter-" + id));
        }
    }
    private void SavedChip(DiaryViewModel vm)
    {
        var menu = new MenuFlyout();
        foreach (var f in vm.SavedFilters)
        {
            var sub = new MenuFlyoutSubItem { Text = f.Name };
            var apply = new MenuFlyoutItem { Text = f.Name, Icon = new FontIcon { Glyph = "\uE71C" } }; apply.Click += (_, _) => vm.ApplyFilter(f);
            var delete = new MenuFlyoutItem { Text = vm.Text["DyDeleteFilter"], Icon = new FontIcon { Glyph = "\uE74D" } }; delete.Click += (_, _) => vm.DeleteFilter(f.Name);
            sub.Items.Add(apply); sub.Items.Add(delete); menu.Items.Add(sub);
        }
        if (vm.SavedFilters.Count == 0) menu.Items.Add(new MenuFlyoutItem { Text = vm.Text["DySavedNone"], IsEnabled = false });
        menu.Items.Add(new MenuFlyoutSeparator());
        var save = new MenuFlyoutItem { Text = vm.Text["DySaveFilter"], Icon = new FontIcon { Glyph = "\uE74E" }, IsEnabled = vm.HasFilters || vm.Tab != "all" };
        save.Click += async (_, _) => await AskFilterName(vm);
        menu.Items.Add(save);
        FilterChips.Children.Add(ChipButton("★ " + vm.Text["DySaved"], false, menu, "diary-filter-saved"));
    }
    private Button ChipButton(string label, bool active, MenuFlyout menu, string id)
    {
        var b = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new TextBlock { Text = label, FontSize = 12.5, FontWeight = active ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal }, new FontIcon { Glyph = "\uE70D", FontSize = 9 } } },
            Padding = new Thickness(12, 5, 10, 6), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Flyout = menu,
            Background = (Brush)Application.Current.Resources[active ? "AccentSoftBrush" : "CardBrush"],
            BorderBrush = (Brush)Application.Current.Resources[active ? "RoseBrush" : "CardBorderBrush"],
            Foreground = (Brush)Application.Current.Resources[active ? "RoseBrush" : "MainTextBrush"],
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(b, id);
        return b;
    }
    private async Task AskFilterName(DiaryViewModel vm)
    {
        var box = new TextBox { PlaceholderText = vm.Text["DySaveFilterName"], MaxLength = 40, MinWidth = 320 };
        var dialog = new ContentDialog { XamlRoot = XamlRoot, RequestedTheme = ThemePalette.Element, Title = vm.Text["DySaveFilterTitle"], Content = box, PrimaryButtonText = vm.Text["DySave"], CloseButtonText = vm.Text["DlgCancel"], DefaultButton = ContentDialogButton.Primary };
        box.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = box.Text.Trim().Length > 0; dialog.IsPrimaryButtonEnabled = false;
        if (await dialog.ShowQueuedAsync() == ContentDialogResult.Primary) { vm.SaveCurrentFilter(box.Text); UiSound.Play(UiSound.Cue.Done); BuildChips(); }
    }

    // ---- Top 4 empty: a single invitation (it opens the first slot's list) ----
    private void OnShowcaseChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => DispatcherQueue.TryEnqueueSafe(PaintShowcase);
    private void PaintShowcase()
    {
        if (Vm is not { } vm) return;
        var empty = vm.Showcase.Count > 0 && vm.Showcase.All(s => s.IsEmpty);
        ShowcaseRow.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        ShowcaseInvite.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
    }
    private void OnShowcaseInvite(object sender, RoutedEventArgs e)
    {
        if (Vm is not { Showcase.Count: > 0 } vm) return;
        ShowShowcaseMenu(vm.Showcase[0], ShowcaseInvite);
    }

    // ---- "Top 4" showcase: an empty slot lists the diary's games; a filled one opens, swaps or clears ----
    private void OnShowcaseSlot(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ShowcaseSlot slot } anchor) ShowShowcaseMenu(slot, anchor);
    }
    private void ShowShowcaseMenu(ShowcaseSlot slot, FrameworkElement anchor)
    {
        if (Vm is not { } vm) return;
        var menu = new MenuFlyout();
        MenuFlyoutItemBase Pick(DiaryEntry entry)
        {
            var item = new MenuFlyoutItem { Text = entry.Rating is { } r ? $"{entry.Name}  ·  {r:0.#}" : entry.Name };
            item.Click += (_, _) => { vm.SetShowcase(slot.Index, entry.Key); UiSound.Play(UiSound.Cue.Done); };
            return item;
        }
        var candidates = vm.ShowcaseCandidates().Where(c => c.Key != slot.Card?.Key).Take(20).ToList();
        if (slot.Card is { } card)
        {
            var open = new MenuFlyoutItem { Text = vm.Text["DyShowcaseOpen"], Icon = new FontIcon { Glyph = "\uE70F" } }; open.Click += (_, _) => MainWindow.Shell?.OpenDiaryEditor(card.Entry);
            var swap = new MenuFlyoutSubItem { Text = vm.Text["DyShowcaseSwap"], Icon = new FontIcon { Glyph = "\uE8AB" } };
            foreach (var c in candidates) swap.Items.Add(Pick(c));
            var remove = new MenuFlyoutItem { Text = vm.Text["DyShowcaseRemove"], Icon = new FontIcon { Glyph = "\uE711" } }; remove.Click += (_, _) => vm.SetShowcase(slot.Index, null);
            menu.Items.Add(open); if (candidates.Count > 0) menu.Items.Add(swap); menu.Items.Add(remove);
        }
        else if (candidates.Count == 0) menu.Items.Add(new MenuFlyoutItem { Text = vm.Text["DyShowcaseEmpty"], IsEnabled = false });
        else foreach (var c in candidates) menu.Items.Add(Pick(c));
        menu.ShowAt(anchor);
    }

    // ---- Profile header: compact band or the full layout ----
    private void OnHeaderToggle(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        vm.HeaderCompact = !vm.HeaderCompact; UiSound.Play(UiSound.Cue.Toggle);
        PaintHeader(); Motion.Settle(vm.HeaderCompact ? HeaderCompact : HeaderFull);
    }
    private void PaintHeader()
    {
        if (Vm is not { } vm) return;
        HeaderCompact.Visibility = vm.HeaderCompact ? Visibility.Visible : Visibility.Collapsed;
        HeaderFull.Visibility = vm.HeaderCompact ? Visibility.Collapsed : Visibility.Visible;
        HeaderToggleIcon.Glyph = vm.HeaderCompact ? "\uE740" : "\uE73F"; // expand / collapse
        var tip = vm.Text[vm.HeaderCompact ? "DyHeaderExpand" : "DyHeaderCompact"];
        ToolTipService.SetToolTip(HeaderToggle, tip); Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(HeaderToggle, tip);
    }
    private void OnOpenGameList(object sender, RoutedEventArgs e) => GameListRequested?.Invoke(this, EventArgs.Empty);
}
