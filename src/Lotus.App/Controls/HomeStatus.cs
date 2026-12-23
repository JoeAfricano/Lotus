using Lotus.Core;
using Lotus.Core.Games;
using Lotus.Core.Saves;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

// Home: three small cards beside "Prontidão do PC" — the last game's saves, the profile in use and the diary. One
// short answer each, and a click opens the page where it lives. Everything here is read, nothing is changed.
public sealed partial class HomeStatus : UserControl
{
    private readonly Grid row = new() { ColumnSpacing = 16, RowSpacing = 12 };
    private readonly Tile saves = new("\uE74E", "home-status-saves"), profile = new("\uE945", "home-status-profile"), diary = new("\uE736", "home-status-diary");
    private SectionViewModel? vm;
    private static bool profilesRead; // the profile history is read once per session when nobody opened Otimizar yet

    public HomeStatus()
    {
        Content = row;
        foreach (var (tile, i) in new[] { saves, profile, diary }.Select((t, i) => (t, i)))
        {
            row.ColumnDefinitions.Add(new ColumnDefinition()); row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(tile.Button, i); row.Children.Add(tile.Button);
        }
        saves.Button.Click += (_, _) => { if (vm?.Saves is { } library && vm.Games?.LastPlayed() is { } game) library.PendingOpen = game.Key; Go("saves"); };
        profile.Button.Click += (_, _) => Go("optimize");
        diary.Button.Click += (_, _) => Go("diary");
    }
    private void Go(string id) { UiSound.Play(UiSound.Cue.Navigate); vm?.Shell?.NavigateCommand.Execute(id); }

    // Narrow window: one card per line.
    public void SetStacked(bool stacked)
    {
        row.RowDefinitions[0].Height = stacked ? GridLength.Auto : new GridLength(1, GridUnitType.Star); // side by side: as tall as the readiness card, no hole under them
        for (var i = 0; i < row.Children.Count; i++)
        {
            var c = (FrameworkElement)row.Children[i];
            Grid.SetColumn(c, stacked ? 0 : i); Grid.SetColumnSpan(c, stacked ? 3 : 1); Grid.SetRow(c, stacked ? i : 0);
        }
    }

    public async void Show(SectionViewModel model)
    {
        vm = model;
        var t = model.Text;
        PaintDiary(t); PaintProfile(t);
        await PaintSavesAsync(t);
        if (model.PowerProfiles is { } p && p.AppliedProfileId is null && !profilesRead)
        {
            profilesRead = true;
            try { await p.RefreshAsync(); } catch (Exception ex) { Serilog.Log.Warning(ex, "Home profile"); }
            PaintProfile(t);
        }
    }

    private async Task PaintSavesAsync(ITextCatalog t)
    {
        if (vm?.Games?.LastPlayed() is not { } game || MainWindow.Shell?.Saves is not { } protection) { saves.Set(t["HsSaves"], t["HsSavesOpen"], t["HsSavesOpenHint"]); return; }
        var on = protection.Get(game.Key).Enabled;
        saves.Set(t["HsSaves"], t[on ? "HsSavesOn" : "HsSavesOff"], on ? game.Name : t.Format("HsSavesOffHint", game.Name), on ? "SuccessBrush" : null);
        if (!on) return;
        var last = await Task.Run(() => { try { return protection.Vault.List(game.Key).Where(m => m.IsValid).Select(m => (DateTimeOffset?)m.Created).Max(); } catch (Exception ex) { Serilog.Log.Debug(ex, "Home saves"); return null; } });
        if (last is { } when && vm.Text == t) saves.Set(t["HsSaves"], t["HsSavesOn"], t.Format("HsSavesLast", ContinueCard.Ago(t, when)), "SuccessBrush");
        else saves.Set(t["HsSaves"], t["HsSavesOn"], t["HsSavesNone"], "SuccessBrush");
    }
    private void PaintProfile(ITextCatalog t)
    {
        var id = vm?.PowerProfiles?.AppliedProfileId;
        profile.Set(t["HsProfile"], id is null ? t["HsProfileNone"] : t.Format("HsProfileOn", t["PowerProfile" + id]), t[id is null ? "HsProfileNoneHint" : "HsProfileOnHint"]);
    }
    private void PaintDiary(ITextCatalog t)
    {
        if (vm?.Diary is not { } d) return;
        diary.Set(t["HsDiary"], d.LevelText, t.Format("HsDiaryLine", d.StatCompleted, d.StatHours));
    }

    // Small caption, one strong line, one quiet line.
    private sealed class Tile
    {
        private readonly TextBlock caption = new() { FontSize = 13 }, value = new() { FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis },
            detail = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
        public Button Button { get; }
        public Tile(string glyph, string id)
        {
            var res = Application.Current.Resources;
            caption.Foreground = detail.Foreground = (Brush)res["MutedBrush"];
            var head = new Grid { ColumnSpacing = 8 }; head.ColumnDefinitions.Add(new ColumnDefinition()); head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.Children.Add(caption);
            var icon = new FontIcon { Glyph = glyph, FontSize = 16, Foreground = (Brush)res["RoseBrush"] }; Grid.SetColumn(icon, 1); head.Children.Add(icon);
            // Caption on top, the answer at the foot: the three cards line up at any height.
            var answer = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Bottom };
            answer.Children.Add(value); answer.Children.Add(detail);
            var stack = new Grid { RowSpacing = 6 };
            stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); stack.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(answer, 1); stack.Children.Add(head); stack.Children.Add(answer);
            var card = new Border { Child = stack, Padding = new Thickness(20, 16, 20, 16), MinHeight = 132, CornerRadius = new CornerRadius(20), Background = (Brush)res["CardBrush"], BorderBrush = (Brush)res["CardBorderBrush"], BorderThickness = new Thickness(1) };
            Motion.SetHover(card, 1.02);
            Button = new Button { Content = card, Style = (Style)res["CardButtonStyle"], HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
            AutomationProperties.SetAutomationId(Button, id);
        }
        public void Set(string title, string main, string line, string? brush = null)
        {
            caption.Text = title; value.Text = main; detail.Text = line;
            value.Foreground = (Brush)Application.Current.Resources[brush ?? "MainTextBrush"];
            AutomationProperties.SetName(Button, $"{title}: {main}. {line}"); ToolTipService.SetToolTip(Button, value.Text + "\n" + line);
        }
    }
}
