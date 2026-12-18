using System.Numerics;
using Lotus.Core.Games;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace Lotus.App.Controls;

// Sheets (frosted acrylic over the dimmed screen): confirmations, the in-game menu, the options and the on-screen keyboard.
// B always means "back" (it is shown in the hints, not as a big button); every action that changes something says so.
public sealed partial class BigScreenView
{
    private enum SheetKind { None, Dialog, Keyboard, Pin }

    private void ShowSheet(string title, string body, UIElement? extra, IReadOnlyList<(string Badge, string Label, bool Primary, Action Run)> actions,
        string? eyebrow = null, UIElement? header = null, IReadOnlyDictionary<string, (string? Detail, string? Glyph)>? decor = null)
    {
        SheetContent.Children.Clear();
        sheetKind = SheetKind.Dialog;
        Sheet.Width = 760; Sheet.VerticalAlignment = VerticalAlignment.Center; Sheet.Margin = new Thickness(0);
        SheetContent.Spacing = 16;
        if (header is not null) SheetContent.Children.Add(header);
        else
        {
            if (eyebrow is { Length: > 0 }) SheetContent.Children.Add(Eyebrow(eyebrow));
            SheetContent.Children.Add(new TextBlock { Text = title, FontFamily = Display, FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.Bold, CharacterSpacing = -10, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
        }
        if (body.Length > 0) SheetContent.Children.Add(Body(body, 17, muted: true));
        if (extra is not null) SheetContent.Children.Add(extra);
        var list = new StackPanel { Spacing = 12, Margin = new Thickness(0, 10, 0, 0) };
        sheetCancel = null;
        foreach (var (badge, label, primary, run) in actions)
        {
            var act = run;
            if (badge == "B") { sheetCancel = () => { CloseSheet(); act(); }; continue; } // B is "back": in the hints, not a big button
            var (detail, glyph) = decor?.GetValueOrDefault(badge) ?? (null, null);
            list.Children.Add(Row(badge, label, primary, () => { CloseSheet(); act(); }, detail, glyph));
        }
        if (list.Children.Count > 0) SheetContent.Children.Add(list);
        sheetCancel ??= () => CloseSheet();
        OpenSheetLayer(0.72);
        SetHints([("A", "BsHintSelect"), ("B", "BsHintBack")]);
        FocusSoon();
    }

    private void OpenSheetLayer(double dim)
    {
        var first = SheetLayer.Visibility != Visibility.Visible;
        SheetLayer.Visibility = Visibility.Visible;
        SheetDim.Opacity = dim;
        if (first) Sound(ElementSoundKind.Show);
        if (!first || !Moving) return;
        // The dim fades in, the sheet rises a little and settles (compositor).
        try
        {
            var dimVisual = ElementCompositionPreview.GetElementVisual(SheetDim);
            var c = dimVisual.Compositor;
            var ease = c.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f));
            var fade = c.CreateScalarKeyFrameAnimation(); fade.InsertKeyFrame(0, 0); fade.InsertKeyFrame(1, 1, ease); fade.Duration = TimeSpan.FromMilliseconds(240);
            dimVisual.StartAnimation("Opacity", fade);
            var v = ElementCompositionPreview.GetElementVisual(Sheet);
            ElementCompositionPreview.SetIsTranslationEnabled(Sheet, true);
            v.CenterPoint = new Vector3((float)Sheet.Width / 2, 200, 0);
            var grow = c.CreateVector3KeyFrameAnimation(); grow.InsertKeyFrame(0, new Vector3(0.95f, 0.95f, 1)); grow.InsertKeyFrame(1, Vector3.One, ease); grow.Duration = TimeSpan.FromMilliseconds(320);
            var rise = c.CreateVector3KeyFrameAnimation(); rise.InsertKeyFrame(0, new Vector3(0, 26, 0)); rise.InsertKeyFrame(1, Vector3.Zero, ease); rise.Duration = TimeSpan.FromMilliseconds(320);
            var show = c.CreateScalarKeyFrameAnimation(); show.InsertKeyFrame(0, 0); show.InsertKeyFrame(1, 1, ease); show.Duration = TimeSpan.FromMilliseconds(220);
            v.StartAnimation("Scale", grow); v.StartAnimation("Translation", rise); v.StartAnimation("Opacity", show);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen sheet motion"); }
    }

    private void CloseSheet(bool restore = true)
    {
        if (SheetLayer.Visibility != Visibility.Visible) return;
        SheetLayer.Visibility = Visibility.Collapsed;
        sheetCancel = null; sheetKind = SheetKind.None; keyText = null; keyStatus = null;
        SheetContent.Children.Clear();
        if (restore && IsOpen) Refresh();
    }

    // ---------------- Flows ----------------
    private void StartGame(GameEntry game, bool prepare = true)
    {
        if (H.Resume.Paused is { } paused && !Same(paused.GameKey, game.Key))
        {
            var memory = paused.MemoryBytes is { } b ? QuickResume.Gigabytes(b, Culture) : "?";
            ShowSheet(T.Format("BsAnotherPausedTitle", paused.Name), T.Format("BsAnotherPausedBody", paused.Name, memory, game.Name), null,
            [
                ("A", T["BsClosePausedAndPlay"], true, () => { H.Resume.Close(); Launch(game, prepare); }),
                ("X", T["BsPlayAnyway"], false, () => Launch(game, prepare)),
                ("B", T["BsCancel"], false, () => { }),
            ], eyebrow: T["BsQuickResume"]);
            return;
        }
        Launch(game, prepare);
    }

    // When "Jogar" was last pressed: on the TV, Lotus waits for a slow launcher before taking the screen back.
    public DateTimeOffset LastLaunch { get; private set; }

    private async void Launch(GameEntry game, bool prepare)
    {
        LastLaunch = DateTimeOffset.Now;
        var vm = H.Games;
        UiSound.Play(UiSound.Cue.Open);
        ShowLaunching(game);
        try
        {
            if (!prepare || !vm.CanPrepare) { vm.Play(game); return; }
            if (await vm.PlanPlayAsync(vm.CardFor(game)) is not { } plan) { vm.Play(game); return; }
            // The game page listed the changes and the button said "Preparar e jogar": that is the confirmation.
            await vm.PlayAsync(plan, applyProfile: true, precompile: false);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: launch"); }
    }

    // The big screen goes to black, the game wakes behind it and its sound fades in; on failure the screen comes back.
    private bool continuing;
    private async void ContinuePaused()
    {
        if (continuing) return;
        continuing = true;
        bool ok;
        try
        {
            HideComboTip();
            LastLaunch = DateTimeOffset.Now;
            await FadeToBlack();
            ok = await H.Continue();
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: continue"); ok = false; }
        finally { continuing = false; }
        if (ok) return;
        FadeFromBlack();
        if (H.Resume.Paused is not null) { ShowSheet(T["BsContinueFailedTitle"], T["BsContinueFailed"], null, [("A", T["BsOk"], true, () => { })]); return; }
        ShowSheet(T["BsGoneTitle"], T["BsGone"], null, [("A", T["BsOk"], true, () => { })]);
    }

    // A kept game is closed: the kept scene is lost, so "Desligar guardando" comes first (José, 08/12/2026).
    private void ConfirmCloseKept(PausedGame kept)
    {
        var actions = new List<(string, string, bool, Action)>();
        var decor = new Dictionary<string, (string?, string?)>();
        if (H.CanHibernate()) { actions.Add(("A", T["BsShutdownKeep"], true, () => ConfirmShutdownKeep(kept))); decor["A"] = (T["BsShutdownKeepDetail"], ""); }
        actions.Add(("X", T["BsCloseAnyway"], !H.CanHibernate(), () => { H.Resume.Close(); Refresh(); })); decor["X"] = (T["BsCloseDetail"], "");
        actions.Add(("B", T["BsGoBack"], false, () => { }));
        ShowSheet(T["BsCloseKeptTitle"], T["BsCloseKeptBody"], null, actions, eyebrow: kept.Name, decor: decor);
    }

    // "Desligar guardando": the PC hibernates and the kept game comes back at the same scene when it starts.
    private void ConfirmShutdownKeep(PausedGame kept)
    {
        if (!H.CanHibernate()) { ShowSheet(T["BsShutdownKeep"], T["BsNoHibernate"], null, [("A", T["BsOk"], true, () => { })]); return; }
        ShowSheet(T.Format("BsShutdownKeepTitle", kept.Name), T.Format("BsShutdownKeepBody", kept.Name), null,
        [
            ("A", T["BsShutdownKeepGo"], true, () =>
            {
                if (!H.Hibernate()) ShowSheet(T["BsShutdownKeep"], T["BsHibernateFailed"], null, [("A", T["BsOk"], true, () => { })]);
            }),
            ("B", T["BsGoBack"], false, () => { }),
        ], eyebrow: T["BsQuickResume"], decor: new Dictionary<string, (string?, string?)> { ["A"] = (T["BsShutdownKeepDetail"], "") });
    }

    private void ConfirmClose(string name, Action close) =>
        ShowSheet(T.Format("BsCloseTitle", name), T["BsCloseBody"], null,
        [
            ("A", T["BsCloseGame"], true, () => { close(); Refresh(); }),
            ("B", T["BsCancel"], false, () => { }),
        ], decor: new Dictionary<string, (string?, string?)> { ["A"] = (T["BsCloseDetail"], "") });

    private void ConfirmExit()
    {
        var actions = new List<(string, string, bool, Action)> { ("A", T["BsExit"], false, () => H.Exit()) };
        var decor = new Dictionary<string, (string?, string?)> { ["A"] = (null, "") };
        if (H.Resume.Paused is { } kept && H.CanHibernate()) { actions.Add(("Y", T["BsShutdownKeep"], false, () => ConfirmShutdownKeep(kept))); decor["Y"] = (T["BsShutdownKeepDetail"], ""); }
        actions.Add(("B", T["BsStay"], false, () => { }));
        ShowSheet(T["BsExitTitle"], T["BsExitBody"], OptionsExtra(), actions, eyebrow: "Lotus", decor: decor);
    }

    // The options inside the exit sheet: the quick pause switch (for every game), one press away; with a kept game, what
    // turning the PC off does to it.
    private StackPanel OptionsExtra()
    {
        var s = new StackPanel { Spacing = 10 };
        if (H.Resume.Paused is { } kept) s.Children.Add(Warning(T.Format("BsShutdownKeepTitle", kept.Name), H.CanHibernate() ? T["BsBeforePauseBody"] : T["BsNoHibernate"]));
        s.Children.Add(Toggle(T["BsQuickSwitch"], QuickOn, () => { H.SetQuickResume(!QuickOn); Sound(ElementSoundKind.Invoke); ConfirmExit(); }, "quick-switch"));
        s.Children.Add(Body(QuickOn ? T["BsQuickOnNote"] : T["BsQuickOffBody"], 14, muted: true));
        return s;
    }

    // From the home hero or the in-game menu: freeze the game where it is.
    private bool pausing;
    private async void PauseFlow(GameEntry game)
    {
        if (!QuickOn || pausing) return;
        var check = H.Resume.Check(game);
        if (!check.CanPause) { ShowBlocked(game, check); return; }
        pausing = true;
        FreezeResult result;
        try { result = await H.Pause(game); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: keep"); result = FreezeResult.Failed; }
        finally { pausing = false; }
        FadeFromBlack();
        if (result == FreezeResult.Ok) { CloseSheet(restore: false); page = Page.Home; homeSelected = game; focusTag = null; UiSound.Play(UiSound.Cue.Done); Refresh(keepFocus: false); EnterPage(HomePage); return; }
        ShowSheet(T["BsPauseFailedTitle"], T[result == FreezeResult.AccessDenied ? "BsPauseAdmin" : "BsPauseFailed"], null, [("A", T["BsOk"], true, () => { })]);
    }

    private void ShowBlocked(GameEntry game, PauseCheck check)
    {
        var body = check.Block switch
        {
            PauseBlock.AntiCheat => T.Format("BsBlockedAntiCheat", check.AntiCheat ?? ""),
            PauseBlock.OnlineOnly => T["BsBlockedOnline"],
            PauseBlock.AnotherPaused => T.Format("BsBlockedAnother", H.Resume.Paused?.Name ?? ""),
            _ => T["BsPauseFailed"],
        };
        ShowSheet(T["BsBlockedTitle"], body, null,
        [
            ("A", T["BsBackToGame"], true, () => H.BackToGame(game)),
            ("Y", T["BsCloseGame"], false, () => ConfirmClose(game.Name, () => H.CloseGame(game))),
            ("B", T["BsCancel"], false, () => { }),
        ], eyebrow: game.Name, decor: new Dictionary<string, (string?, string?)> { ["A"] = (null, ""), ["Y"] = (null, "") });
    }

    // Opened by View + Menu during a game (or the Lotus menu while a game runs).
    public void ShowInGameMenu(GameEntry game, GameEntry? askVerdictFor = null)
    {
        if (host is null) return;
        FadeFromBlack(); // back from the game: the black it went out on lifts
        if (QuickOn && askVerdictFor is { } asked && H.Resume.Verdict(asked) is null)
        {
            ShowSheet(T.Format("BsVerdictTitle", asked.Name), T["BsVerdictBody"], null,
            [
                ("A", T["BsVerdictGood"], true, () => { H.Resume.SetVerdict(asked, true); ShowInGameMenu(game); }),
                ("X", T["BsVerdictBad"], false, () => { H.Resume.SetVerdict(asked, false); ShowInGameMenu(game); }),
                ("B", T["BsLater"], false, () => ShowInGameMenu(game)),
            ], eyebrow: T["BsQuickResume"], decor: new Dictionary<string, (string?, string?)> { ["A"] = (null, ""), ["X"] = (null, "") });
            return;
        }
        var check = H.Resume.Check(game);
        if (QuickOn && !check.CanPause && check.Block != PauseBlock.AnotherPaused) { ShowBlocked(game, check); return; }

        // Header: the game's cover, its name and how long this session has been running.
        var header = new Grid { ColumnSpacing = 22 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition());
        header.Children.Add(CoverBody(game.Name, game.CoverPath, 92, 138));
        var titles = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(Status("", T["BsPlaying"]));
        titles.Children.Add(new TextBlock { Text = game.Name, FontFamily = Display, FontSize = 32, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = Ink, TextWrapping = TextWrapping.Wrap, MaxLines = 2 });
        if (H.RunningSince() is { } s) titles.Children.Add(new TextBlock { Text = T.Format("BsSession", Duration(DateTimeOffset.Now - s)), FontSize = 16, Foreground = Muted });
        Grid.SetColumn(titles, 1); header.Children.Add(titles);

        var extra = new StackPanel { Spacing = 14 };
        if (QuickOn && H.Memory() is { } m)
        {
            var line = new Grid();
            line.Children.Add(new TextBlock { Text = T["BsPcMemory"].ToUpper(Culture), FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, CharacterSpacing = 160, Foreground = EyebrowInk });
            line.Children.Add(new TextBlock { Text = T.Format("BsMemoryOf", m.Used.ToString("0.0", Culture), m.Total.ToString("0", Culture)) + "  •  " + T.Format("BsMemoryFree", Math.Max(0, m.Total - m.Used).ToString("0.0", Culture)), FontSize = 15, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Right });
            extra.Children.Add(line);
            extra.Children.Add(MemoryBar(m.Used / m.Total));
        }
        var actions = new List<(string, string, bool, Action)>();
        var decor = new Dictionary<string, (string?, string?)>();
        if (!QuickOn)
        {
            extra.Children.Add(Body(T["BsQuickOffBody"], 15, muted: true));
            extra.Children.Add(Toggle(T["BsQuickSwitch"], false, () => { H.SetQuickResume(true); Sound(ElementSoundKind.Invoke); ShowInGameMenu(game); }, "quick-switch"));
            actions.Add(("A", T["BsBackToGame"], true, () => H.BackToGame(game))); decor["A"] = (null, "");
        }
        else
        {
            extra.Children.Add(Warning(T["BsBeforePause"], check.CameBackBadly ? T["BsBeforePauseBad"] : T["BsBeforePauseBody"]));
            if (check.Block == PauseBlock.AnotherPaused) extra.Children.Insert(0, Warning(T["BsBlockedTitle"], T.Format("BsBlockedAnother", H.Resume.Paused?.Name ?? "")));
            else { actions.Add(("A", T["BsPauseAndBack"], true, () => PauseFlow(game))); decor["A"] = (T["BsPauseAndBackDetail"], ""); }
            actions.Add(("X", T["BsBackToGame"], check.Block == PauseBlock.AnotherPaused, () => H.BackToGame(game))); decor["X"] = (null, "");
        }
        actions.Add(("Y", T["BsCloseGame"], false, () => ConfirmClose(game.Name, () => H.CloseGame(game)))); decor["Y"] = (null, "");
        actions.Add(("B", T["BsSeeLotus"], false, () => { }));
        ShowSheet(game.Name, "", extra, actions, header: header, decor: decor);
    }

    private Grid MemoryBar(double share)
    {
        var bar = new Grid { Height = 10, CornerRadius = new CornerRadius(5), Background = Glass };
        var fill = new Border { CornerRadius = new CornerRadius(5), Background = RoseGradient(), HorizontalAlignment = HorizontalAlignment.Left };
        bar.SizeChanged += (_, e) =>
        {
            fill.Width = Math.Max(10, e.NewSize.Width * Math.Clamp(share, 0.02, 1));
            if (!Moving) return;
            try
            {
                var v = ElementCompositionPreview.GetElementVisual(fill); var c = v.Compositor;
                var grow = c.CreateVector3KeyFrameAnimation(); grow.InsertKeyFrame(0, new Vector3(0, 1, 1)); grow.InsertKeyFrame(1, Vector3.One, c.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1f)));
                grow.Duration = TimeSpan.FromMilliseconds(700); grow.DelayTime = TimeSpan.FromMilliseconds(180); grow.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
                v.StartAnimation("Scale", grow);
            }
            catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen memory bar"); }
        };
        bar.Children.Add(fill);
        return bar;
    }

    // ---------------- On-screen keyboard (search in Descobrir) ----------------
    private TextBlock? keyText, keyStatus;
    private string keyQuery = "";
    private static readonly string[] KeyRows = ["1234567890", "qwertyuiop", "asdfghjklç", "zxcvbnm-:'"];

    private void OpenKeyboard()
    {
        if (H.Catalog is null) return;
        keyQuery = Catalog.Query;
        SheetContent.Children.Clear();
        sheetKind = SheetKind.Keyboard;
        Sheet.Width = 1060; Sheet.VerticalAlignment = VerticalAlignment.Bottom; Sheet.Margin = new Thickness(0, 0, 0, 34);
        SheetContent.Spacing = 14;
        // The field: what is typed, a blinking caret, and what the search found.
        var field = new Grid { Height = 64, Padding = new Thickness(22, 0, 22, 0), CornerRadius = new CornerRadius(32), Background = Solid(0x4D, 0x0B, 0x07, 0x10), BorderBrush = Solid(0x66, 0xF2, 0x7B, 0xA8), BorderThickness = new Thickness(1.5) };
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(new FontIcon { Glyph = "", FontSize = 20, Foreground = EyebrowInk });
        keyText = new TextBlock { FontSize = 26, Foreground = Ink, VerticalAlignment = VerticalAlignment.Center };
        line.Children.Add(keyText);
        var caret = new Rectangle { Width = 2.5, Height = 30, Fill = Solid(0xFF, 0xF2, 0x7B, 0xA8), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(-10, 0, 0, 0) };
        line.Children.Add(caret);
        field.Children.Add(line);
        SheetContent.Children.Add(field);
        keyStatus = new TextBlock { FontSize = 15, Foreground = Muted, Margin = new Thickness(6, 0, 0, 4) };
        SheetContent.Children.Add(keyStatus);
        var rows = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var keys in KeyRows)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var k in keys) { var ch = k.ToString(); row.Children.Add(Key(ch, 84, () => Type(ch), "key:" + ch)); }
            rows.Children.Add(row);
        }
        var last = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        last.Children.Add(Key(T["BsKeySpace"], 368, () => Type(" "), "key:space", "Y"));
        last.Children.Add(Key(T["BsKeyDelete"], 180, Delete, "key:delete", "X", ""));
        last.Children.Add(Key(T["BsKeyClear"], 180, () => SetQuery(""), "key:clear", null, ""));
        last.Children.Add(Key(T["BsKeyDone"], 190, DoneTyping, "key:done", "≡", "", primary: true));
        rows.Children.Add(last);
        SheetContent.Children.Add(rows);
        sheetCancel = DoneTyping;
        UpdateKeyField();
        OpenSheetLayer(0.45);
        Blink(caret);
        SetHints([("A", "BsHintType"), ("X", "BsKeyDelete"), ("Y", "BsKeySpace"), ("≡", "BsKeyDone"), ("B", "BsHintClose")]);
        DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            Descendants(SheetContent).OfType<Button>().FirstOrDefault(b => Equals(b.Tag, "key:q"))?.Focus(FocusState.Keyboard));
    }

    private Button Key(string label, double width, Action run, string tag, string? badge = null, string? glyph = null, bool primary = false)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (badge is not null) row.Children.Add(Badge(badge));
        if (glyph is not null) row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 17, Foreground = primary ? new SolidColorBrush(Microsoft.UI.Colors.White) : Ink });
        row.Children.Add(new TextBlock { Text = label, FontSize = label.Length == 1 ? 24 : 17, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = primary ? new SolidColorBrush(Microsoft.UI.Colors.White) : Ink, VerticalAlignment = VerticalAlignment.Center });
        var body = new Border { Width = width, Height = 64, CornerRadius = new CornerRadius(16), Background = primary ? RoseGradient() : Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = row };
        var b = Focusable(body, body.CornerRadius, 1.08, () => { Sound(ElementSoundKind.Invoke); run(); }, tag);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(b, label);
        return b;
    }

    private bool HandleKeyboardPad(PadCommand command)
    {
        switch (command)
        {
            case PadCommand.Secondary: Sound(ElementSoundKind.Invoke); Delete(); return true;
            case PadCommand.Option: Sound(ElementSoundKind.Invoke); Type(" "); return true;
            case PadCommand.Menu: Sound(ElementSoundKind.Invoke); DoneTyping(); return true;
            case PadCommand.TabLeft or PadCommand.TabRight: return true;
            default: return false;
        }
    }

    // A physical keyboard types too while the on-screen one is open.
    private bool TypeKey(VirtualKey key)
    {
        if (key is >= VirtualKey.A and <= VirtualKey.Z) { Type(((char)('a' + (key - VirtualKey.A))).ToString()); return true; }
        if (key is >= VirtualKey.Number0 and <= VirtualKey.Number9) { Type(((char)('0' + (key - VirtualKey.Number0))).ToString()); return true; }
        if (key is >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9) { Type(((char)('0' + (key - VirtualKey.NumberPad0))).ToString()); return true; }
        switch (key)
        {
            case VirtualKey.Space: Type(" "); return true;
            case VirtualKey.Back: Delete(); return true;
            case VirtualKey.Enter: DoneTyping(); return true;
            case VirtualKey.Subtract or (VirtualKey)189: Type("-"); return true;
            default: return false;
        }
    }

    private void Type(string text) { if (keyQuery.Length < 60) SetQuery(keyQuery + text); }
    private void Delete() { if (keyQuery.Length > 0) SetQuery(keyQuery[..^1]); }
    private void SetQuery(string text)
    {
        keyQuery = text;
        discoverMode = "chart";
        searchedHere = true;
        Catalog.Query = text; // searches the Steam store after a short pause (same as the Game list page)
        UpdateKeyField();
    }
    private void UpdateKeyField()
    {
        if (keyText is null) return;
        keyText.Text = keyQuery.Length > 0 ? keyQuery : T["BsSearchPlaceholder"];
        keyText.Foreground = keyQuery.Length > 0 ? Ink : Muted;
        if (keyStatus is not null) keyStatus.Text = keyQuery.Trim().Length >= 2 ? Catalog.Status : T["BsSearchHint"];
    }
    private void DoneTyping()
    {
        if (sheetKind != SheetKind.Keyboard) return;
        focusTag = null;
        CloseSheet();
    }

    private void Blink(UIElement caret)
    {
        if (!Moving) return;
        try
        {
            var v = ElementCompositionPreview.GetElementVisual(caret); var c = v.Compositor;
            var a = c.CreateScalarKeyFrameAnimation();
            a.InsertKeyFrame(0, 1); a.InsertKeyFrame(0.45f, 1); a.InsertKeyFrame(0.5f, 0); a.InsertKeyFrame(0.95f, 0); a.InsertKeyFrame(1, 1);
            a.Duration = TimeSpan.FromMilliseconds(1060); a.IterationBehavior = AnimationIterationBehavior.Forever;
            v.StartAnimation("Opacity", a);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen caret"); }
    }
}
