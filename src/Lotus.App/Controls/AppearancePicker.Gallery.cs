using Lotus.Core;
using Lotus.Core.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Lotus.App.Controls;

// The gallery: every theme in one place (Lotus modes, ready-made themes, "Meus temas"), with filters. One click uses a
// theme; the "⋯" on each card (or a right click) edits, copies and deletes.
public sealed partial class AppearancePicker
{
    private string filter = "all";
    // Cards already drawn, by what they show: choosing a theme redraws only the two cards that changed.
    private readonly Dictionary<string, FrameworkElement> drawn = [];

    private void BuildGallery(PreferencesViewModel vm)
    {
        var t = vm.Text;
        GalleryTitle.Text = t["ApGallery"]; GalleryHint.Text = t["ApGalleryHint"]; PasteLabel.Text = t["ApPaste"]; CreateLabel.Text = t["ApCreate"];
        ToolTipService.SetToolTip(PasteButton, t["ApPasteTip"]);
        Filters.Children.Clear();
        foreach (var (id, key) in new[] { ("all", "ApFilterAll"), ("dark", "ApFilterDark"), ("light", "ApFilterLight"), ("mine", "ApFilterMine") }) Filters.Children.Add(FilterChip(t[key], id));

        var items = vm.Gallery(filter);
        var keys = items.Select(i => $"{t.Language}|{i.Id}|{i.Mine}|{i.Name}|{i.InUse}|{i.Edited}|{ThemeEngine.ToCode(i.Spec)}").ToList();
        var next = new List<FrameworkElement>();
        for (var n = 0; n < items.Count; n++)
        {
            if (!drawn.TryGetValue(keys[n], out var card)) drawn[keys[n]] = card = ThemeCard(vm, items[n]);
            next.Add(card);
        }
        // Same cards in the same places: nothing to lay out again.
        if (!next.SequenceEqual(GalleryCards.Children.OfType<FrameworkElement>())) { GalleryCards.Children.Clear(); foreach (var card in next) GalleryCards.Children.Add(card); }
        foreach (var old in drawn.Keys.Except(keys).ToList()) drawn.Remove(old);
        MineEmpty.Text = t["ApMineEmpty"]; MineEmpty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private Button FilterChip(string label, string id)
    {
        var on = filter == id; var res = Application.Current.Resources;
        var b = new Button
        {
            Content = label, Padding = new Thickness(14, 6, 14, 6), CornerRadius = new CornerRadius(16), MinHeight = 34, BorderThickness = new Thickness(on ? 1.5 : 1),
            Background = (Brush)res[on ? "AccentSoftBrush" : "SubtleBrush"], BorderBrush = (Brush)res[on ? "RoseBrush" : "CardBorderBrush"],
            FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
        };
        AutomationProperties.SetName(b, label + (on ? " ✓" : "")); AutomationProperties.SetAutomationId(b, "theme-filter-" + id);
        b.Click += (_, _) => { filter = id; UiSound.Play(UiSound.Cue.Toggle); if (Vm is { } vm) BuildGallery(vm); };
        return b;
    }

    private static string Kind(ITextCatalog t, ThemeItem item) => item.Mode switch
    {
        "System" => t["ApFollows"],
        { } => t[item.Spec.Light ? "TsLight" : "TsDark"],
        _ => t[item.Spec.Light ? "TsLight" : "TsDark"] + " · " + t["TsKind" + item.Spec.Backdrop.Kind],
    };

    // A small Lotus window in the theme: background, menu, a card with text, a button and the detail color.
    private static FrameworkElement Art(ThemeSpec spec, bool split, double height, bool large = false)
    {
        if (split) // follows Windows: half light, half dark
        {
            var both = new Grid { Height = height };
            both.ColumnDefinitions.Add(new ColumnDefinition()); both.ColumnDefinitions.Add(new ColumnDefinition());
            both.Children.Add(Art(PreferencesViewModel.ModeSpec("Light", "rose") with { Accent = spec.Accent }, false, height, large));
            var dark = Art(PreferencesViewModel.ModeSpec("Midnight", "rose") with { Accent = spec.Accent }, false, height, large); Grid.SetColumn(dark, 1); both.Children.Add(dark);
            return new Border { Child = both, CornerRadius = new CornerRadius(large ? 14 : 10) };
        }
        var k = ThemeEngine.Derive(spec);
        static SolidColorBrush B(ThemeColor c, byte a = 255) => new(Color.FromArgb(a, c.R, c.G, c.B));
        var unit = large ? 1.7 : 1;
        var stops = new GradientStopCollection();
        var cs = spec.Backdrop.Colors;
        for (var i = 0; i < cs.Count; i++) stops.Add(new GradientStop { Color = Hex(cs[i]), Offset = (double)i / Math.Max(1, cs.Count - 1) });
        var window = new Grid { Height = height, Background = B(k.Canvas), CornerRadius = new CornerRadius(large ? 14 : 10) };
        if (spec.Backdrop.Kind != "none") window.Children.Add(new Rectangle { Fill = new LinearGradientBrush(stops, 30) { Opacity = 0.35 + spec.Backdrop.Intensity * 0.55 } });
        window.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26 * unit) }); window.ColumnDefinitions.Add(new ColumnDefinition());
        if (window.Children.Count > 0) Grid.SetColumnSpan((FrameworkElement)window.Children[0], 2);
        var menu = new StackPanel { Spacing = 5 * unit, Padding = new Thickness(6 * unit, 9 * unit, 6 * unit, 0), Background = B(k.Shell, 0xE0) };
        for (var i = 0; i < 4; i++) menu.Children.Add(new Border { Height = 5 * unit, CornerRadius = new CornerRadius(2.5 * unit), Background = i == 0 ? B(k.AccentText) : B(k.TextSecondary, 0x77) });
        window.Children.Add(menu);
        var card = new StackPanel { Spacing = 5 * unit };
        card.Children.Add(new Border { Height = 6 * unit, Width = 62 * unit, CornerRadius = new CornerRadius(3 * unit), HorizontalAlignment = HorizontalAlignment.Left, Background = B(k.Text) });
        card.Children.Add(new Border { Height = 4 * unit, Width = 44 * unit, CornerRadius = new CornerRadius(2 * unit), HorizontalAlignment = HorizontalAlignment.Left, Background = B(k.TextSecondary) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 * unit };
        row.Children.Add(new Border { Height = 12 * unit, Width = 38 * unit, CornerRadius = new CornerRadius(6 * unit), Background = B(k.AccentFill) });
        row.Children.Add(new Ellipse { Width = 10 * unit, Height = 10 * unit, Fill = B(k.Detail), VerticalAlignment = VerticalAlignment.Center });
        card.Children.Add(row);
        var surface = new Border { Child = card, Padding = new Thickness(10 * unit, 9 * unit, 10 * unit, 9 * unit), Margin = new Thickness(10 * unit, 0, 10 * unit, 10 * unit), CornerRadius = new CornerRadius(8 * unit), VerticalAlignment = VerticalAlignment.Bottom,
            Background = B(k.Card, (byte)Math.Round(k.CardOpacity * 255)), BorderBrush = B(k.Border), BorderThickness = new Thickness(1) };
        Grid.SetColumn(surface, 1); window.Children.Add(surface);
        return window;
    }

    private Grid ThemeCard(PreferencesViewModel vm, ThemeItem item)
    {
        var t = vm.Text; var res = Application.Current.Resources;
        var info = new StackPanel { Spacing = 1, Padding = new Thickness(4, 0, 36, 0) };
        info.Children.Add(new TextBlock { Text = item.Name, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        info.Children.Add(new TextBlock { Text = item.Edited ? t["ApEdited"] : item.Mine is not null || item.Id == "current" ? t["ApYours"] + " · " + t[item.Spec.Light ? "TsLight" : "TsDark"] : Kind(t, item), FontSize = 12, Foreground = (Brush)res["MutedBrush"], TextTrimming = TextTrimming.CharacterEllipsis });
        var art = new Grid(); art.Children.Add(Art(item.Spec, item.Mode == "System", 100));
        if (item.InUse)
        {
            var tag = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            tag.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 11, Foreground = (Brush)res["OnRoseBrush"] });
            tag.Children.Add(new TextBlock { Text = t["ApInUse"], FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = (Brush)res["OnRoseBrush"] });
            art.Children.Add(new Border { Child = tag, Background = (Brush)res["AccentFillColorDefaultBrush"], CornerRadius = new CornerRadius(11), Padding = new Thickness(9, 3, 10, 3), Margin = new Thickness(0, 8, 8, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top });
        }
        var body = new StackPanel { Spacing = 8, Padding = new Thickness(8) };
        body.Children.Add(art); body.Children.Add(info);
        var surface = new Border
        {
            Child = body, CornerRadius = new CornerRadius(14), Background = (Brush)res["CardBrush"], BorderThickness = new Thickness(item.InUse ? 2 : 1),
            BorderBrush = (Brush)res[item.InUse ? "RoseBrush" : "CardBorderBrush"],
        };
        var button = new Button
        {
            Content = surface, Padding = new Thickness(0), CornerRadius = new CornerRadius(14), Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        AutomationProperties.SetName(button, item.Name + (item.InUse ? " ✓ " + t["ApInUse"] : ""));
        AutomationProperties.SetAutomationId(button, "theme-" + (item.Mode?.ToLowerInvariant() ?? item.Id));
        button.Click += (_, _) => { if (!item.InUse && vm.Use(item)) UiSound.Play(UiSound.Cue.Toggle); };

        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
        void Item(string label, string glyph, Action act) { var i = new MenuFlyoutItem { Text = label, Icon = new FontIcon { Glyph = glyph } }; i.Click += (_, _) => act(); menu.Items.Add(i); }
        if (!item.InUse) Item(t["ApUse"], "\uE73E", () => vm.Use(item));
        Item(t[item.Mine is null ? "ApEdit" : "ApEditMine"], "\uE70F", () => Edit(item));
        if (item.Mode is null) Item(t["TsCopy"], "\uE8C8", () => { Copy(ThemeEngine.ToCode(item.Spec with { Name = item.Name })); GalleryNote(t["ApCopied"]); });
        if (item.Mine is { } code) { menu.Items.Add(new MenuFlyoutSeparator()); Item(t["ApDelete"], "\uE74D", () => _ = DeleteAsync(vm, item.Name, code)); }
        button.ContextFlyout = menu;
        var more = new Button
        {
            Content = new FontIcon { Glyph = "\uE712", FontSize = 14 }, Width = 34, Height = 34, Padding = new Thickness(0), CornerRadius = new CornerRadius(17), Margin = new Thickness(0, 0, 8, 10),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0), Flyout = menu,
        };
        ToolTipService.SetToolTip(more, t["ApMore"]);
        AutomationProperties.SetName(more, t["ApMore"] + ": " + item.Name); AutomationProperties.SetAutomationId(more, "theme-more-" + (item.Mode?.ToLowerInvariant() ?? item.Id));

        var cell = new Grid { Margin = new Thickness(0, 0, 12, 12) };
        cell.Children.Add(button); cell.Children.Add(more);
        Motion.SetHover(cell, 1.02);
        return cell;
    }

    // A ready-made theme or a mode opens as a new theme; only one of "Meus temas" is changed in place.
    private void Edit(ThemeItem item)
    {
        if (MainWindow.Shell is not { } shell || Vm is not { } vm) return;
        shell.OpenThemeStudio(item.Spec with { Name = item.Mode is null ? item.Name : vm.Text["TsNewName"] }, item.Mine);
    }
    private async Task DeleteAsync(PreferencesViewModel vm, string name, string code)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, RequestedTheme = ThemePalette.Element, Title = vm.Text.Format("ApDeleteTitle", name), Content = new TextBlock { Text = vm.Text["ApDeleteBody"], TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = vm.Text["ApDelete"], CloseButtonText = vm.Text["DlgCancel"], DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowQueuedAsync() == ContentDialogResult.Primary) vm.DeleteMyTheme(code);
    }

    private static void Copy(string value)
    {
        var data = new Windows.ApplicationModel.DataTransfer.DataPackage(); data.SetText(value);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
    }
    private void GalleryNote(string message) { GalleryMessage.Text = message; GalleryMessage.Visibility = Visibility.Visible; }
    private void OnCreate(object sender, RoutedEventArgs e) { if (MainWindow.Shell is { } shell) shell.OpenThemeStudio(shell.StudioStart()); }

    // Paste: any text with a Lotus theme code in it (a whole chat message works too). It is used and kept in "Meus temas".
    private async void OnPaste(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        string? clip = null;
        try
        {
            var content = Windows.ApplicationModel.DataTransfer.Clipboard.GetContent();
            if (content.Contains(Windows.ApplicationModel.DataTransfer.StandardDataFormats.Text)) clip = await content.GetTextAsync();
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
        if (ThemeEngine.TryFromCode(clip, out var spec) && vm.SaveMyTheme(spec) is { } saved && vm.UseTheme(saved)) { GalleryNote(vm.Text.Format("ApPasted", saved.Name)); UiSound.Play(UiSound.Cue.Done); }
        else GalleryNote(vm.Text["ApPasteNone"]);
    }
}
