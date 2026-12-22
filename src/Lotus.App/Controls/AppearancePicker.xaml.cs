using Lotus.Core;
using Lotus.Core.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Lotus.App.Controls;

// Settings › Appearance. "Seu tema" shows the theme in use and what can be done with it (trocar, personalizar,
// compartilhar, voltar ao anterior); "Temas do Lotus" is one showcase of the modes and the ready-made themes;
// "Meus temas" holds only what the player made or pasted. "Seguir o Windows" is a switch, not a theme.
public sealed partial class AppearancePicker : UserControl
{
    private PreferencesViewModel? Vm => DataContext as PreferencesViewModel;
    private static readonly (string Id, string Label, string Fill)[] AccentList =
        [("rose", "AccentRose", "#AD245E"), ("violet", "AccentViolet", "#6D43B5"), ("blue", "AccentBlue", "#245CC1"), ("green", "AccentGreen", "#28715A"),
         ("crimson", "AccentCrimson", "#B02236"), ("gold", "AccentGold", "#8F5E16"), ("dark", "AccentDark", "#3E3239")];
    private static readonly string[] ShowcaseModes = ["Midnight", "Light", "Graphite"]; // "System" is the switch
    private const int SystemIndex = 2;

    // "Voltar ao anterior": what was in use before the last change made here (a mode index or a custom theme).
    private (int Mode, ThemeSpec? Spec)? previous;

    public AppearancePicker()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => { if (Vm is { } vm) { vm.PropertyChanged -= OnVm; vm.PropertyChanged += OnVm; Build(); } };
        Unloaded += (_, _) => { if (Vm is { } vm) vm.PropertyChanged -= OnVm; EndPreview(); };
    }
    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PreferencesViewModel.ThemeIndex) or nameof(PreferencesViewModel.Accent) or nameof(PreferencesViewModel.ThemeOptions) or nameof(PreferencesViewModel.IsCustom) or nameof(PreferencesViewModel.MyThemes) or nameof(PreferencesViewModel.ActiveCustom)) DispatcherQueue.TryEnqueueSafe(Build);
    }

    private void Build()
    {
        if (Vm is not { } vm) return;
        var t = vm.Text;
        Title.Text = t["ApThemeTitle"];
        CurrentEyebrow.Text = t["ApYourTheme"]; ChangeLabel.Text = t["ApChange"]; CustomizeLabel.Text = t["ApCustomize"]; ShareLabel.Text = t["ApShare"]; UndoLabel.Text = t["ApUndo"];
        AccentTitle.Text = t["ApAccent"]; StudioLabel.Text = t["ApStudio"];
        FollowTitle.Text = t["ApFollowWindows"]; FollowHint.Text = t["ApFollowWindowsHint"];
        foreach (var (b, k) in new[] { (ChangeButton, "ApChange"), (CustomizeButton, "ApCustomize"), (ShareButton, "ApShare"), (StudioButton, "ApStudio") }) AutomationProperties.SetName(b, t[k]);
        AutomationProperties.SetName(UndoButton, t["ApUndo"]); AutomationProperties.SetName(FollowSwitch, t["ApFollowWindows"]);
        following = true; FollowSwitch.IsOn = !vm.IsCustom && vm.ThemeIndex == SystemIndex; following = false;
        UndoButton.Visibility = previous is null ? Visibility.Collapsed : Visibility.Visible;

        // The current theme: a custom one shows itself; a mode shows the same picture as its showcase card.
        var spec = vm.ActiveCustom ?? ModeSpec(vm, CurrentMode(vm));
        CurrentArt.Child = Art(spec, big: true);
        CurrentName.Text = vm.IsCustom ? spec.Name : vm.ThemeOptions[vm.ThemeIndex >= 0 ? vm.ThemeIndex : 0];
        CurrentKind.Text = vm.IsCustom
            ? t.Format("ApBackdropLine", t["TsKind" + spec.Backdrop.Kind].ToLower(System.Globalization.CultureInfo.CurrentCulture)) + " · " + t[spec.Light ? "TsLight" : "TsDark"]
            : vm.ThemeIndex == SystemIndex ? t["ApFollowing"] : t["ApModeKind"] + " · " + AccentLabel(vm);
        BuildAccents(vm);
        BuildGallery(vm);
    }

    private static string CurrentMode(PreferencesViewModel vm) => vm.ThemeIndex == SystemIndex
        ? (ThemePalette.Instance?.IsLight == true ? "Light" : "Midnight")
        : InterfacePreferences.Themes[Math.Clamp(vm.ThemeIndex, 0, InterfacePreferences.Themes.Length - 1)];

    private string AccentLabel(PreferencesViewModel vm) => vm.Text[AccentList.FirstOrDefault(a => a.Id == vm.Accent).Label ?? "AccentRose"];

    // A Lotus mode drawn as a theme (so it can share the showcase and be shared as a code): its colors with the chosen accent.
    private static ThemeSpec ModeSpec(PreferencesViewModel vm, string mode)
    {
        var fill = AccentList.FirstOrDefault(a => a.Id == vm.Accent).Fill ?? "#AD245E";
        var name = vm.ThemeOptions[Math.Max(0, Array.IndexOf(InterfacePreferences.Themes, mode))];
        return mode switch
        {
            "Light" => ThemeGallery.Find("porcelain")!.Spec with { Name = name, Accent = fill },
            "Graphite" => new ThemeSpec { Name = name, Canvas = "#131316", Surface = "#222228", Text = "#F5F5F7", Accent = Lighter(fill), Detail = "#EEC1A8",
                                          Backdrop = new() { Kind = "lotus", Colors = ["#3A3A40", "#222228", "#131316"], Intensity = 0.5 } },
            _ => ThemeGallery.Find("lotus")!.Spec with { Name = name, Accent = Lighter(fill) },
        };
    }

    private void BuildAccents(PreferencesViewModel vm)
    {
        var t = vm.Text;
        AccentDots.Children.Clear();
        foreach (var (id, label, hex) in AccentList)
        {
            var selected = id == vm.Accent;
            var dot = new Grid { Width = 44, Height = 44 };
            dot.Children.Add(new Ellipse { Fill = Brush(hex) });
            if (selected)
            {
                dot.Children.Add(new Ellipse { Stroke = (Brush)Application.Current.Resources["MainTextBrush"], StrokeThickness = 2, Margin = new Thickness(-4) });
                dot.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 16, Foreground = new SolidColorBrush(Colors.White) });
            }
            var b = new Button { Content = dot, Width = 52, Height = 52, Padding = new Thickness(0), CornerRadius = new CornerRadius(26), Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new Thickness(0) };
            ToolTipService.SetToolTip(b, t[label]);
            AutomationProperties.SetName(b, t[label] + (selected ? " ✓" : ""));
            AutomationProperties.SetAutomationId(b, "accent-" + id);
            var accentId = id;
            b.Click += (_, _) => { vm.Accent = accentId; Motion.Pop(b); UiSound.Play(UiSound.Cue.Toggle); };
            AccentDots.Children.Add(b);
            if (selected) AccentName.Text = t[label];
        }
    }

    // ---- The three actions and the switch ----
    private void Remember(PreferencesViewModel vm) => previous = vm.IsCustom ? (-1, vm.ActiveCustom) : (vm.ThemeIndex, null);

    private void UseMode(PreferencesViewModel vm, int index)
    {
        if (!vm.IsCustom && vm.ThemeIndex == index) return;
        Remember(vm); vm.ThemeIndex = index;
    }
    private bool UseSpec(PreferencesViewModel vm, ThemeSpec spec)
    {
        if (vm.IsCustom && vm.CustomCode == ThemeEngine.ToCode(spec)) return false;
        var before = vm.IsCustom ? (-1, vm.ActiveCustom) : (vm.ThemeIndex, (ThemeSpec?)null);
        if (!vm.UseTheme(spec)) return false;
        previous = before; return true;
    }

    private void OnChange(object sender, RoutedEventArgs e) => Showcase.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.05, AnimationDesired = true });

    private void OnCustomize(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        if (vm.ActiveCustom is { } spec) { MainWindow.Shell?.OpenThemeStudio(spec); return; }   // a custom theme is changed in the studio
        CustomizePanel.Visibility = CustomizePanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }
    private void OnStudio(object sender, RoutedEventArgs e)
    {
        if (Vm is { } vm) MainWindow.Shell?.OpenThemeStudio(ModeSpec(vm, CurrentMode(vm)) with { Name = vm.Text["TsNewName"] });
    }

    private void OnShare(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm) return;
        Copy(ThemeEngine.ToCode(vm.ActiveCustom ?? ModeSpec(vm, CurrentMode(vm))));
        GalleryNote(vm.Text["ApCopied"]); UiSound.Play(UiSound.Cue.Done);
    }

    private void OnUndo(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || previous is not { } back) return;
        previous = null;
        if (back.Spec is { } spec) vm.UseTheme(spec); else vm.ThemeIndex = back.Mode;
        UiSound.Play(UiSound.Cue.Toggle);
    }

    private bool following;
    private void OnFollow(object sender, RoutedEventArgs e)
    {
        if (following || Vm is not { } vm) return;
        if (FollowSwitch.IsOn) UseMode(vm, SystemIndex);
        else UseMode(vm, Array.IndexOf(InterfacePreferences.Themes, ThemePalette.Instance?.IsLight == true ? "Light" : "Midnight"));
    }

    private static Color Hex(string hex) => Color.FromArgb(255, Convert.ToByte(hex[1..3], 16), Convert.ToByte(hex[3..5], 16), Convert.ToByte(hex[5..7], 16));
    private static SolidColorBrush Brush(string hex) => new(Hex(hex));
    private static string Lighter(string hex)
    {
        var c = Hex(hex);
        byte L(byte v) => (byte)(v + (255 - v) * 0.45);
        return $"#{L(c.R):X2}{L(c.G):X2}{L(c.B):X2}";
    }
    private static class Colors { public static Color Transparent => Color.FromArgb(0, 0, 0, 0); public static Color White => Color.FromArgb(255, 255, 255, 255); }
}
