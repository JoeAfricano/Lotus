using Lotus.Core;
using Lotus.Core.Themes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Lotus.App.Controls;

// Settings › Appearance. On top, the theme in use with its button color, "Personalizar" and the way back to the theme
// before; under it, one gallery (AppearancePicker.Gallery.cs). Applied live and saved. What is selected always carries
// a check mark or a label, so the choice never depends on color alone.
public sealed partial class AppearancePicker : UserControl
{
    private PreferencesViewModel? Vm => DataContext as PreferencesViewModel;
    private bool queued;

    public AppearancePicker()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => { if (Vm is { } vm) { vm.PropertyChanged -= OnVm; vm.PropertyChanged += OnVm; Build(); } };
        Unloaded += (_, _) => { if (Vm is { } vm) vm.PropertyChanged -= OnVm; };
        Loaded += (_, _) => { if (Vm is { } vm) { vm.PropertyChanged -= OnVm; vm.PropertyChanged += OnVm; Queue(); } }; // the page is kept between visits
    }
    private void OnVm(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PreferencesViewModel.ThemeIndex) or nameof(PreferencesViewModel.Accent) or nameof(PreferencesViewModel.ThemeOptions) or nameof(PreferencesViewModel.IsCustom) or nameof(PreferencesViewModel.MyThemes) or nameof(PreferencesViewModel.ActiveCustom)) Queue();
    }
    // One choice raises several changes: they are drawn together, once.
    private void Queue()
    {
        if (queued) return;
        queued = true;
        DispatcherQueue.TryEnqueueSafe(() => { queued = false; Build(); });
    }

    private void Build()
    {
        if (Vm is not { } vm) return;
        var t = vm.Text;
        var now = vm.ThemeInUse;
        var look = vm.ActiveCustom ?? now.Spec;
        Title.Text = t["ApThemeTitle"];
        NowEyebrow.Text = t["ApInUse"].ToUpperInvariant(); NowName.Text = now.Name;
        NowKind.Text = Kind(t, now) + (now.Edited ? " · " + t["ApEdited"] : "");
        NowArt.Child = Art(look, now.Mode == "System", 176, large: true);
        CustomizeLabel.Text = t["ApCustomize"];
        BackLabel.Text = vm.PreviousName is { } back ? t.Format("ApBack", back) : "";
        BackButton.Visibility = vm.PreviousName is null ? Visibility.Collapsed : Visibility.Visible;

        AccentTitle.Text = t["ApAccent"];
        AccentDots.Children.Clear();
        var chosen = vm.ButtonColorId;
        if (vm.OwnAccent is { } own) AccentDots.Children.Add(Dot(vm, "own", t["ApAccentOwn"], own, chosen == "own"));
        foreach (var c in PreferencesViewModel.ButtonColors) AccentDots.Children.Add(Dot(vm, c.Id, t[c.NameKey], c.Hex, chosen == c.Id));
        BuildGallery(vm);
    }

    private static Button Dot(PreferencesViewModel vm, string id, string label, string hex, bool selected)
    {
        var dot = new Grid { Width = 30, Height = 30 };
        dot.Children.Add(new Ellipse { Fill = Brush(hex) });
        if (selected)
        {
            dot.Children.Add(new Ellipse { Stroke = (Brush)Application.Current.Resources["MainTextBrush"], StrokeThickness = 2, Margin = new Thickness(-4) });
            var white = ThemeColor.White.Contrast(ThemeColor.Parse(hex)) >= 3;
            dot.Children.Add(new FontIcon { Glyph = "\uE73E", FontSize = 13, Foreground = Brush(white ? "#FFFFFF" : "#141018") });
        }
        // The theme's own color is told apart by a small drop, not only by its place in the row.
        else if (id == "own") dot.Children.Add(new FontIcon { Glyph = "\uE790", FontSize = 13, Foreground = Brush(ThemeColor.White.Contrast(ThemeColor.Parse(hex)) >= 3 ? "#FFFFFF" : "#141018") });
        var b = new Button { Content = dot, Width = 44, Height = 44, Padding = new Thickness(0), CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0) };
        ToolTipService.SetToolTip(b, label);
        AutomationProperties.SetName(b, label + (selected ? " ✓" : ""));
        AutomationProperties.SetAutomationId(b, "accent-" + id);
        b.Click += (_, _) => { if (!vm.UseButtonColor(id)) return; Motion.Pop(b); UiSound.Play(UiSound.Cue.Toggle); };
        return b;
    }

    private void OnCustomize(object sender, RoutedEventArgs e)
    {
        if (Vm is not { } vm || MainWindow.Shell is not { } shell) return;
        var now = vm.ThemeInUse;
        // A built-in mode has no theme file: the studio starts from the ready-made theme with the same look.
        if (now.Mode is not null) shell.OpenThemeStudio(shell.StudioStart()); else Edit(now with { Spec = vm.ActiveCustom ?? now.Spec });
    }
    private void OnPrevious(object sender, RoutedEventArgs e) { if (Vm?.UsePrevious() == true) UiSound.Play(UiSound.Cue.Toggle); }

    // Narrow window: the drawing goes above the text.
    private void OnNowSize(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < 640;
        NowArtColumn.Width = narrow ? new GridLength(0) : new GridLength(Math.Clamp(e.NewSize.Width * 0.34, 240, 340));
        Grid.SetColumnSpan(NowArt, narrow ? 2 : 1); Grid.SetRow(NowInfo, narrow ? 1 : 0); Grid.SetColumn(NowInfo, narrow ? 0 : 1); Grid.SetColumnSpan(NowInfo, narrow ? 2 : 1);
        NowGrid.ColumnSpacing = narrow ? 0 : 24;
        Grid.SetRow(GalleryActions, narrow ? 1 : 0); Grid.SetColumn(GalleryActions, narrow ? 0 : 1);
    }

    private static Color Hex(string hex) { var c = ThemeColor.Parse(hex); return Color.FromArgb(255, c.R, c.G, c.B); }
    private static SolidColorBrush Brush(string hex) => new(Hex(hex));
}
