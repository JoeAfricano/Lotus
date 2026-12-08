using System.Globalization;
using Lotus.Core.Diary;
using Lotus.Core.Games;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Lotus.App.Controls;

// The diary in the big screen (a card on the game page, the latest sessions on Home), the game's pictures from the store
// and the "Abrindo <jogo>" sheet that shows how to come back (the two middle buttons of the controller).
public sealed partial class BigScreenView
{
    private const string DiaryGlyph = "", PictureGlyph = "", GameGlyph = "";

    private DiaryEntry? DiaryOf(GameEntry g) => H.DiaryEntry(g.Store == GameStores.Steam ? DiaryEntry.SteamKey(g.Id) : g.Key) ?? H.DiaryEntry(g.Key);
    private string StatusText(DiaryStatus s) => T["DyStatus" + s];
    private string Played(int minutes) => DiaryText.Hours(minutes);
    private string At(DateTime start) => When(new DateTimeOffset(start)) + ", " + start.ToString("t", Culture); // "hoje, 14:08"
    private string SessionLine(PlaySession s) => T.Format("BsDiaryLast", When(new DateTimeOffset(s.Start)), Played(s.Minutes));

    // ---------------- Diary card (game page) ----------------
    private Border DiaryCard(GameEntry game)
    {
        var stack = new StackPanel { Spacing = 10 };
        var entry = DiaryOf(game);
        if (entry is null || (entry.Minutes == 0 && entry.Sessions.Count == 0 && entry.Rating is null && entry.Review.Length == 0))
        {
            stack.Children.Add(Body(T["BsDiaryNone"], 15, muted: true));
            return InfoCard(DiaryGlyph, T["BsDiary"], stack, 440);
        }
        var big = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        big.Children.Add(new TextBlock { Text = Played(entry.Minutes), FontFamily = Display, FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Bottom });
        big.Children.Add(new TextBlock { Text = entry.Sessions.Count == 1 ? T["BsDiaryOneSession"] : T.Format("BsDiarySessions", entry.Sessions.Count), FontSize = 15, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 5) });
        stack.Children.Add(big);
        var facts = new List<string?> { StatusText(entry.Status), entry.Rating is { } r ? T.Format("BsDiaryRating", r.ToString("0.#", Culture)) : null };
        stack.Children.Add(MetaLine(facts, 15));
        if (entry.Sessions.OrderByDescending(s => s.Start).FirstOrDefault() is { } last) stack.Children.Add(Body(SessionLine(last), 15, muted: true));
        if (entry.Review.Trim() is { Length: > 0 } note)
        {
            var quote = Body("“" + note + "”", 15, muted: true); quote.MaxLines = 2; quote.TextTrimming = TextTrimming.WordEllipsis; quote.FontStyle = Windows.UI.Text.FontStyle.Italic;
            stack.Children.Add(quote);
        }
        stack.Children.Add(SmallAction(DiaryGlyph, T["BsDiaryOpen"], () => ShowDiary(entry), "diary:open"));
        return InfoCard(DiaryGlyph, T["BsDiary"], stack, 440);
    }

    // A quiet action inside a card (no controller letter: the card's own buttons keep A/X/Y).
    private Button SmallAction(string glyph, string label, Action run, string tag)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 16, Foreground = RoseInk, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = label, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center });
        var body = new Border { Height = 46, Padding = new Thickness(18, 0, 22, 0), CornerRadius = new CornerRadius(23), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = row };
        var b = Focusable(body, body.CornerRadius, 1.04, run, tag);
        b.HorizontalAlignment = HorizontalAlignment.Left;
        b.Margin = new Thickness(0, 4, 0, 0);
        AutomationProperties.SetName(b, label);
        return b;
    }

    // The diary sheet: totals, the latest sessions and the whole note.
    private void ShowDiary(DiaryEntry entry)
    {
        var extra = new StackPanel { Spacing = 14 };
        extra.Children.Add(MetaLine([Played(entry.Minutes), entry.Sessions.Count == 1 ? T["BsDiaryOneSession"] : T.Format("BsDiarySessions", entry.Sessions.Count), StatusText(entry.Status),
            entry.Rating is { } r ? T.Format("BsDiaryRating", r.ToString("0.#", Culture)) : null], 16));
        var sessions = entry.Sessions.OrderByDescending(s => s.Start).Take(6).ToList();
        if (sessions.Count > 0)
        {
            extra.Children.Add(Eyebrow(T["BsDiaryRecentHint"]));
            var list = new StackPanel { Spacing = 8 };
            foreach (var s in sessions)
            {
                var line = new Grid { ColumnSpacing = 14 };
                line.ColumnDefinitions.Add(new ColumnDefinition());
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                line.Children.Add(new TextBlock { Text = At(s.Start), FontSize = 16, Foreground = Ink });
                var len = new TextBlock { Text = Played(s.Minutes), FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Muted };
                Grid.SetColumn(len, 1); line.Children.Add(len);
                list.Children.Add(new Border { Padding = new Thickness(16, 10, 16, 10), CornerRadius = new CornerRadius(12), Background = Glass, Child = line });
            }
            extra.Children.Add(list);
        }
        if (entry.Review.Trim() is { Length: > 0 } note)
        {
            extra.Children.Add(Eyebrow(T["BsDiaryReview"]));
            var text = Body(note, 16); text.MaxLines = 8; text.TextTrimming = TextTrimming.WordEllipsis;
            extra.Children.Add(text);
        }
        ShowSheet(entry.Name, "", extra, [("A", T["BsOk"], true, () => { }), ("B", T["BsCancel"], false, () => { })], eyebrow: T["BsDiary"]);
    }

    // ---------------- Latest sessions (Home) ----------------
    private IReadOnlyList<(DiaryEntry Entry, PlaySession Session)> RecentSessions(int count) =>
        [.. H.WantList().SelectMany(e => e.Sessions.Select(s => (e, s))).OrderByDescending(x => x.s.Start).Take(count)];

    private Button SessionTile(DiaryEntry entry, PlaySession session, IReadOnlyList<GameEntry> games)
    {
        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var installed = games.FirstOrDefault(g => Same(g.Key, entry.Key) || (entry.AppId is { } id && g.Store == GameStores.Steam && g.Id == id));
        var cover = CoverBody(entry.Name, installed?.CoverPath ?? entry.Cover, 56, 84, entry.AppId);
        cover.CornerRadius = new CornerRadius(8);
        grid.Children.Add(cover);
        var text = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = entry.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 });
        text.Children.Add(new TextBlock { Text = At(session.Start), FontSize = 14, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = Played(session.Minutes), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = RoseInk });
        Grid.SetColumn(text, 1);
        grid.Children.Add(text);
        var body = new Border { Width = 300, Height = 108, Padding = new Thickness(12), CornerRadius = new CornerRadius(16), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = grid };
        var tag = "session:" + entry.Key + ":" + session.Start.Ticks.ToString(CultureInfo.InvariantCulture);
        var b = Focusable(body, body.CornerRadius, 1.05, () =>
        {
            if (installed is not null) { lastOpenedTag = tag; Go(Page.Game, installed, from: body); }
            else ShowDiary(entry);
        }, tag, () => (entry.Name, SessionLine(session)));
        AutomationProperties.SetName(b, entry.Name);
        return b;
    }

    // ---------------- Pictures of the game (store page and game page) ----------------
    // Steam's screenshots come in full size; the store also keeps a 600x338 copy, used for the small tiles.
    private static string Thumb(string full) => System.Text.RegularExpressions.Regex.Replace(full, @"\.\d+x\d+\.jpg", ".600x338.jpg");

    private Border PicturesCard(Func<Task<IReadOnlyList<string>>> load, string key)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        row.Children.Add(Body(T["BsChecking"], 15, muted: true));
        var card = InfoCard(PictureGlyph, T["BsScreenshots"], row, 820);
        _ = FillPicturesAsync(load, key, row, card);
        return card;
    }

    private async Task FillPicturesAsync(Func<Task<IReadOnlyList<string>>> load, string key, StackPanel row, Border card)
    {
        IReadOnlyList<string> shots = [];
        try { shots = await load(); } catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen pictures"); }
        if (row.XamlRoot is null && !IsOpen) return;
        row.Children.Clear();
        if (shots.Count == 0) { card.Visibility = Visibility.Collapsed; return; }
        var list = shots.Take(6).ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var index = i;
            var image = new Image { Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
            Chain(image, [Thumb(list[i]), list[i]], 480);
            var body = new Border { Width = 240, Height = 135, CornerRadius = new CornerRadius(12), Background = Dark, BorderBrush = Solid(0x1F, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1), Child = image };
            var b = Focusable(body, body.CornerRadius, 1.07, () => ShowPicture(list, index), "shot:" + key + ":" + i, () => (T["BsScreenshots"], T["BsScreenshotHint"]));
            AutomationProperties.SetName(b, T["BsScreenshots"] + " " + (i + 1));
            row.Children.Add(b);
        }
        card.Width = double.NaN;
        if (Moving) Cascade(row.Children, step: 40, start: 0);
    }

    // One picture over the whole screen: A shows the next, B goes back.
    private void ShowPicture(IReadOnlyList<string> shots, int index)
    {
        SheetContent.Children.Clear();
        sheetKind = SheetKind.Dialog;
        var w = Math.Max(760, Math.Min(ActualWidth - 160, 1680));
        Sheet.Width = w; Sheet.VerticalAlignment = VerticalAlignment.Center; Sheet.Margin = new Thickness(0);
        SheetContent.Spacing = 16;
        var px = (int)Math.Min(3840, w * (XamlRoot?.RasterizationScale ?? 1));
        var image = new Image { Stretch = Stretch.Uniform, MaxHeight = Math.Max(300, ActualHeight - 300), Source = Source(shots[index], px) };
        SheetContent.Children.Add(new Border { CornerRadius = new CornerRadius(14), Background = Dark, Child = image });
        var bar = new Grid { ColumnSpacing = 18 };
        bar.ColumnDefinitions.Add(new ColumnDefinition());
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.Children.Add(new TextBlock { Text = T.Format("BsShotOf", index + 1, shots.Count), FontSize = 16, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        if (shots.Count > 1)
        {
            var next = Pill("A", T["BsShotNext"], true, () => ShowPicture(shots, (index + 1) % shots.Count), "");
            Grid.SetColumn(next, 1); bar.Children.Add(next);
        }
        SheetContent.Children.Add(bar);
        sheetCancel = () => CloseSheet();
        OpenSheetLayer(0.9);
        SetHints(shots.Count > 1 ? [("A", "BsShotNext"), ("B", "BsHintBack")] : [("B", "BsHintBack")]);
        FocusSoon();
    }

    // ---------------- The controller's two middle buttons ----------------
    // A drawn controller with the two small middle buttons lit, so "os dois botões do meio" is clear at a glance.
    // Vector art in a Viewbox: sharp at any size.
    private const string ControllerXaml = """
        <Canvas xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="200" Height="130">
          <Path Fill="#2EFFFFFF" Stroke="#99F6EAF0" StrokeThickness="2.5" StrokeLineJoin="Round"
                Data="M52,20 C80,26 120,26 148,20 C170,20 182,34 188,60 C196,92 194,118 174,122 C160,125 150,110 138,96 L62,96 C50,110 40,125 26,122 C6,118 4,92 12,60 C18,34 30,20 52,20 Z"/>
          <Ellipse Canvas.Left="38" Canvas.Top="38" Width="28" Height="28" Fill="#33F6EAF0" Stroke="#80F6EAF0" StrokeThickness="1.5"/>
          <Ellipse Canvas.Left="113" Canvas.Top="67" Width="22" Height="22" Fill="#33F6EAF0" Stroke="#80F6EAF0" StrokeThickness="1.5"/>
          <Path Fill="#80F6EAF0" Data="M72,70 h8 v6 h6 v8 h-6 v6 h-8 v-6 h-6 v-8 h6 Z"/>
          <Ellipse Canvas.Left="145" Canvas.Top="33" Width="10" Height="10" Fill="#99F6EAF0"/>
          <Ellipse Canvas.Left="157" Canvas.Top="45" Width="10" Height="10" Fill="#99F6EAF0"/>
          <Ellipse Canvas.Left="133" Canvas.Top="45" Width="10" Height="10" Fill="#99F6EAF0"/>
          <Ellipse Canvas.Left="145" Canvas.Top="57" Width="10" Height="10" Fill="#99F6EAF0"/>
          <Ellipse Canvas.Left="94" Canvas.Top="60" Width="12" Height="12" Fill="#4DF6EAF0"/>
          <Ellipse Canvas.Left="73" Canvas.Top="32" Width="30" Height="26" Fill="#66F27BA8"/>
          <Ellipse Canvas.Left="97" Canvas.Top="32" Width="30" Height="26" Fill="#66F27BA8"/>
          <Rectangle Canvas.Left="80" Canvas.Top="41" Width="16" Height="9" RadiusX="4.5" RadiusY="4.5" Fill="#FFF27BA8" Stroke="#FFFFFFFF" StrokeThickness="1"/>
          <Rectangle Canvas.Left="104" Canvas.Top="41" Width="16" Height="9" RadiusX="4.5" RadiusY="4.5" Fill="#FFF27BA8" Stroke="#FFFFFFFF" StrokeThickness="1"/>
        </Canvas>
        """;

    private static FrameworkElement MiddleButtonsArt(double width = 170)
    {
        try { return new Viewbox { Width = width, Height = width * 130 / 200, Child = (UIElement)Microsoft.UI.Xaml.Markup.XamlReader.Load(ControllerXaml) }; }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Controller art"); return new FontIcon { Glyph = GameGlyph, FontSize = width / 3, Foreground = RoseInk }; }
    }

    private StackPanel MiddleButtonsTip(double width = 150)
    {
        var tip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        tip.Children.Add(MiddleButtonsArt(width));
        tip.Children.Add(new TextBlock { Text = T["BsMiddleButtons"], FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxWidth = 420, VerticalAlignment = VerticalAlignment.Center });
        return tip;
    }

    // ---------------- "Abrindo <jogo>" ----------------
    // Shown when a game starts from the big screen: the name, the art and how to come back. It leaves by itself when the
    // game is running (or after a while), or with B.
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? launchTimer;
    private void ShowLaunching(GameEntry game)
    {
        var header = new StackPanel { Spacing = 18 };
        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22 };
        top.Children.Add(CoverBody(game.Name, game.CoverPath, 92, 138, SteamIdOf(game)));
        var words = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(Eyebrow(game.Store));
        words.Children.Add(new TextBlock { Text = T.Format("BsLaunching", game.Name), FontFamily = Display, FontSize = 34, FontWeight = FontWeights.Bold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxWidth = 520 });
        var waiting = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        waiting.Children.Add(new ProgressRing { IsActive = true, Width = 22, Height = 22, Foreground = Solid(0xFF, 0xF2, 0x7B, 0xA8) });
        waiting.Children.Add(new TextBlock { Text = T["BsLaunchingSub"], FontSize = 16, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        words.Children.Add(waiting);
        top.Children.Add(words);
        header.Children.Add(top);
        UIElement? extra = QuickOn ? new Border { Padding = new Thickness(20, 16, 20, 16), CornerRadius = new CornerRadius(18), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = MiddleButtonsTip() } : null;
        ShowSheet(T.Format("BsLaunching", game.Name), "", extra, [("B", T["BsOk"], false, () => { })], header: header);
        SetHints([("B", "BsHintClose")]);
        var started = DateTimeOffset.Now;
        launchTimer?.Stop();
        launchTimer = DispatcherQueue.CreateTimer();
        launchTimer.Interval = TimeSpan.FromMilliseconds(800);
        launchTimer.Tick += (t, _) =>
        {
            var up = H.Running() is { } r && Same(r.Key, game.Key);
            var mine = SheetLayer.Visibility == Visibility.Visible && SheetContent.Children.Contains(header); // still this sheet, not one opened after it
            if (mine && !up && DateTimeOffset.Now - started < TimeSpan.FromSeconds(25)) return;
            t.Stop();
            if (mine) CloseSheet();
        };
        launchTimer.Start();
    }
}
