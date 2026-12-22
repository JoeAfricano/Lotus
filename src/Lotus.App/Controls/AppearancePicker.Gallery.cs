using Lotus.Core;
using Lotus.Core.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Lotus.App.Controls;

// Settings › Appearance, the cards: "Temas do Lotus" (modes + ready-made themes) and "Meus temas", with a live preview on hover.
public sealed partial class AppearancePicker
{
    private void BuildGallery(PreferencesViewModel vm)
    {
        var t = vm.Text;
        GalleryTitle.Text = t["ApLotusThemes"]; GalleryHint.Text = t["ApLotusThemesHint"]; PasteLabel.Text = t["ApPaste"]; CreateLabel.Text = t["ApCreate"];
        AutomationProperties.SetName(PasteButton, t["ApPaste"]); AutomationProperties.SetName(CreateButton, t["ApCreate"]);
        MineTitle.Text = t["ApMine"]; MineEmpty.Text = vm.MyThemes.Count == 0 ? t["ApMineEmpty"] : t["ApMineHint"];
        var active = vm.IsCustom ? vm.CustomCode : null;
        GalleryCards.Children.Clear();
        foreach (var mode in ShowcaseModes)
        {
            var index = Array.IndexOf(InterfacePreferences.Themes, mode);
            var inUse = !vm.IsCustom && vm.ThemeIndex == index;
            GalleryCards.Children.Add(ThemeCard(vm, ModeSpec(vm, mode), vm.ThemeOptions[index], inUse, t["ApModeKind"], mine: null, "theme-" + mode.ToLowerInvariant(),
                use: () => UseMode(vm, index), preview: () => MainWindow.Shell?.PreviewTheme(mode, null)));
        }
        foreach (var p in ThemeGallery.All)
            GalleryCards.Children.Add(ThemeCard(vm, p.Spec, t["ThPreset" + p.Id], active == ThemeEngine.ToCode(p.Spec), null, mine: null, "theme-preset-" + p.Id));
        MineCards.Children.Clear();
        foreach (var code in vm.MyThemes)
            if (ThemeEngine.TryFromCode(code, out var s)) MineCards.Children.Add(ThemeCard(vm, s, s.Name, active == ThemeEngine.ToCode(s), null, mine: code, "theme-mine"));
    }

    // The picture of a theme: its background colors with a little card in its surface color, the accent and the detail.
    private static FrameworkElement Art(ThemeSpec spec, bool big = false)
    {
        var k = ThemeEngine.Derive(spec);
        static SolidColorBrush B(ThemeColor c, byte a = 255) => new(Color.FromArgb(a, c.R, c.G, c.B));
        var stops = new GradientStopCollection();
        var cs = spec.Backdrop.Colors;
        for (var i = 0; i < cs.Count; i++) { var c = ThemeColor.Parse(cs[i]); stops.Add(new GradientStop { Color = Color.FromArgb(255, c.R, c.G, c.B), Offset = (double)i / Math.Max(1, cs.Count - 1) }); }
        var art = new Grid { CornerRadius = new CornerRadius(big ? 12 : 10), Background = B(k.Canvas) };
        art.Children.Add(new Border { Background = new LinearGradientBrush(stops, 30) { Opacity = spec.Light ? 0.75 : 0.9 } });
        var scale = big ? 1.6 : 1;
        var mini = new Border
        {
            Width = 116 * scale, Height = 46 * scale, CornerRadius = new CornerRadius(8 * scale), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(10 * scale, 0, 0, 10 * scale), Padding = new Thickness(9 * scale, 7 * scale, 9 * scale, 7 * scale), BorderThickness = new Thickness(1),
            Background = B(k.Card, (byte)Math.Round(k.CardOpacity * 255)), BorderBrush = B(k.Border),
        };
        var lines = new StackPanel { Spacing = 5 * scale };
        lines.Children.Add(new Border { Height = 6 * scale, Width = 70 * scale, CornerRadius = new CornerRadius(3 * scale), HorizontalAlignment = HorizontalAlignment.Left, Background = B(k.Text) });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 * scale };
        row.Children.Add(new Border { Height = 12 * scale, Width = 40 * scale, CornerRadius = new CornerRadius(6 * scale), Background = B(k.AccentFill) });
        row.Children.Add(new Ellipse { Width = 12 * scale, Height = 12 * scale, Fill = B(k.Detail) });
        lines.Children.Add(row); mini.Child = lines; art.Children.Add(mini);
        return art;
    }

    private FrameworkElement ThemeCard(PreferencesViewModel vm, ThemeSpec spec, string name, bool inUse, string? kindText, string? mine, string id, Action? use = null, Action? preview = null)
    {
        var t = vm.Text;
        var k = ThemeEngine.Derive(spec);
        static SolidColorBrush B(ThemeColor c, byte a = 255) => new(Color.FromArgb(a, c.R, c.G, c.B));
        use ??= () => UseSpec(vm, spec);
        preview ??= () => MainWindow.Shell?.PreviewTheme(null, spec);

        var art = Art(spec); ((Grid)art).Height = 74;
        if (inUse)
        {
            // "Em uso": a pill on the picture, so the choice never depends on a border color alone
            var pill = new Border { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6), Padding = new Thickness(8, 3, 9, 3), CornerRadius = new CornerRadius(10), Background = B(k.AccentFill) };
            var pillRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            pillRow.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 10, Foreground = B(k.OnAccent) });
            pillRow.Children.Add(new TextBlock { Text = t["ApInUse"], FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = B(k.OnAccent) });
            pill.Child = pillRow; ((Grid)art).Children.Add(pill);
        }
        var title = new TextBlock { Text = name, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = B(k.Text), TextTrimming = TextTrimming.CharacterEllipsis };
        var kind = new TextBlock { Text = kindText ?? t.Format("ApBackdropLine", t["TsKind" + spec.Backdrop.Kind].ToLower(System.Globalization.CultureInfo.CurrentCulture)) + " · " + t[spec.Light ? "TsLight" : "TsDark"], FontSize = 11.5, Foreground = B(k.TextSecondary) };
        var body = new StackPanel { Spacing = 6, Padding = new Thickness(10) };
        body.Children.Add(art); body.Children.Add(title); body.Children.Add(kind);
        var surface = new Border
        {
            Child = body, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 12, 12), Background = B(k.Canvas), BorderThickness = new Thickness(inUse ? 2 : 1),
            BorderBrush = inUse ? (Brush)Application.Current.Resources["RoseBrush"] : (Brush)Application.Current.Resources["CardBorderBrush"],
        };
        var button = new Button
        {
            Content = surface, Padding = new Thickness(0), Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        Motion.SetHover(button, 1.03);
        AutomationProperties.SetName(button, name + (inUse ? " · " + t["ApInUse"] : ""));
        AutomationProperties.SetAutomationId(button, id);
        ToolTipService.SetToolTip(button, t["ApCardHint"]);
        button.Click += (_, _) => { EndPreview(); use(); UiSound.Play(UiSound.Cue.Toggle); };
        // Hover: after a short rest the whole of Lotus shows the theme; leaving the card puts the theme in use back.
        if (!inUse)
        {
            button.PointerEntered += (_, _) => StartPreview(preview);
            button.PointerExited += (_, _) => EndPreview();
        }

        // Right click: use, edit in the studio, copy the code, delete one of "Meus temas".
        var menu = new MenuFlyout();
        void Item(string label, string glyph, Action act) { var i = new MenuFlyoutItem { Text = label, Icon = new FontIcon { Glyph = glyph } }; i.Click += (_, _) => act(); menu.Items.Add(i); }
        Item(t["ApUse"], "\uE73E", () => { EndPreview(); use(); });
        Item(t["ApEdit"], "\uE70F", () => { EndPreview(); MainWindow.Shell?.OpenThemeStudio(mine is null ? spec with { Name = name } : spec); });
        Item(t["TsCopy"], "\uE8C8", () => { Copy(ThemeEngine.ToCode(spec with { Name = name })); GalleryNote(t["ApCopied"]); });
        if (mine is not null) { menu.Items.Add(new MenuFlyoutSeparator()); Item(t["ApDelete"], "\uE74D", () => vm.DeleteMyTheme(mine)); }
        button.ContextFlyout = menu;
        return button;
    }

    // ---- Hover preview: one timer, at most one theme previewed, always put back ----
    private DispatcherTimer? hoverTimer;
    private Action? pendingPreview;
    private bool previewing;
    private void StartPreview(Action preview)
    {
        pendingPreview = preview;
        if (hoverTimer is null) { hoverTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; hoverTimer.Tick += (_, _) => { hoverTimer!.Stop(); if (pendingPreview is { } p) { previewing = true; p(); } }; }
        hoverTimer.Stop(); hoverTimer.Start();
    }
    private void EndPreview()
    {
        hoverTimer?.Stop(); pendingPreview = null;
        if (!previewing) return;
        previewing = false; MainWindow.Shell?.EndThemePreview();
    }

    private static void Copy(string value)
    {
        var data = new Windows.ApplicationModel.DataTransfer.DataPackage(); data.SetText(value);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
    }
    private void GalleryNote(string message) { GalleryMessage.Text = message; GalleryMessage.Visibility = Visibility.Visible; }
    private void OnCreate(object sender, RoutedEventArgs e) { if (MainWindow.Shell is { } shell) shell.OpenThemeStudio(shell.StudioStart()); }

    // Paste: any text with a Lotus theme code in it (a whole chat message works too). It is used and kept in "Meus temas";
    // a theme of the player's with the same name is kept too (the pasted one gets a new name).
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
        if (ThemeEngine.TryFromCode(clip, out var spec))
        {
            spec = vm.FreeName(spec);
            if (vm.SaveMyTheme(spec) && UseSpec(vm, spec)) { GalleryNote(vm.Text.Format("ApPasted", spec.Name)); UiSound.Play(UiSound.Cue.Done); return; }
        }
        GalleryNote(vm.Text["ApPasteNone"]);
    }
}
