using Lotus.Core.Games;
using Lotus.Core.TvStream;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Lotus.App.Controls;

// "Na TV": play on the living-room TV. The PC runs the game and Sunshine sends the picture; the TV runs Moonlight (Google
// Play) and sends the controller back. Three steps on one page, each with its state: Sunshine on the PC (Lotus installs
// it from its official GitHub release after the player confirms, then creates its login and settings), Moonlight on the
// TV, and the PIN the TV shows (typed here with the controller). While the page is visible Lotus asks Sunshine every
// 2 s whether a TV is waiting for its PIN, so the PIN sheet opens by itself.
public sealed partial class BigScreenView
{
    private TvHostState? tvState;
    private IReadOnlyList<TvDevice> tvDevices = [];
    private bool? tvPad;
    private string? tvBusy;          // a step running now ("install", "setup", "undo", "pair"): its line on the page
    private double tvProgress;
    private string? tvError;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? tvTimer;
    private CancellationTokenSource? tvCts;
    private readonly HashSet<string> tvAsked = []; // pairing requests already offered (a "B" doesn't reopen them)
    private IReadOnlyList<(string Id, string Name)> tvPending = [];
    private int tvShownPercent = -1;
    private bool tvAppChecked;
    private static string? DevArgument => Environment.GetCommandLineArgs().Contains("--dev-instance") ? "--dev-instance" : null;

    private Lotus.Infrastructure.TvStream.SunshineHost Tv => H.Tv!;

    private void BuildTv()
    {
        TvPage.Children.Clear();
        tvState ??= Tv.State();
        var state = tvState;
        var stage = TvStreamPlan.Stage(state);
        var root = new Grid { RowSpacing = 26 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new StackPanel { Spacing = 8 };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        titleRow.Children.Add(PageTitle(T["BsTvTitle"]));
        var beta = Status("\uE7BA", T["BsTvExperimental"]); beta.VerticalAlignment = VerticalAlignment.Center; beta.Margin = new Thickness(0, 8, 0, 0);
        titleRow.Children.Add(beta);
        head.Children.Add(titleRow);
        head.Children.Add(Body(T["BsTvLead"] + " " + T["BsTvExperimentalNote"], 18, muted: true));
        root.Children.Add(head);

        // ---- The three steps ----
        var steps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24 };
        steps.Children.Add(StepCard(1, "\uE977", T["BsTvStepPc"], PcLine(state, stage), stage != TvStage.NotInstalled && stage != TvStage.NotConfigured ? StepState.Done : StepState.Now, PcAction(stage)));
        // The TV step is a short live guide: what to tap on the TV, this PC's name and address, and it ticks itself off
        // as soon as the TV reaches this PC (a PIN request or a paired TV).
        var tvReached = tvDevices.Count > 0 || tvPending.Count > 0;
        steps.Children.Add(StepCard(2, "\uE7F4", T["BsTvStepTv"], "", stage == TvStage.Ready ? (tvReached ? StepState.Done : StepState.Now) : StepState.Later, null,
            Guide(tvReached ? [T["BsTvGuideReached"]] : [T["BsTvGuide1"], T.Format("BsTvGuide2", Environment.MachineName), T.Format("BsTvGuide3", state.Address ?? "?")])));
        // A TV waiting for its PIN (the sheet opens by itself once; after a "B" this button brings it back).
        var waiting = stage == TvStage.Ready && tvBusy is null ? tvPending.FirstOrDefault() : default;
        var pairAction = waiting.Id is { Length: > 0 } ? Pill("A", T["BsTvTypePin"], true, () => OpenPin(waiting.Id, waiting.Name), "\uE765") : null;
        steps.Children.Add(StepCard(3, "\uE72E", T["BsTvStepPair"], tvDevices.Count > 0 ? T.Format("BsTvPaired", string.Join(", ", tvDevices.Select(d => d.Name))) : tvPending.Count > 0 ? T["BsTvPairWaiting"] : T["BsTvStepPairBody"],
            tvDevices.Count > 0 && pairAction is null ? StepState.Done : stage == TvStage.Ready ? StepState.Now : StepState.Later, pairAction));
        var stepRow = Shelf(steps, 24, 22);
        Grid.SetRow(stepRow, 1);
        root.Children.Add(stepRow);

        // ---- What makes it smooth + how to start ----
        var lower = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24, VerticalAlignment = VerticalAlignment.Top };
        lower.Children.Add(InfoCard("\uEC05", T["BsTvCheckTitle"], Checks(state), 520));
        lower.Children.Add(InfoCard("\uE7FC", T["BsTvTipsTitle"], Tips(), 520));
        var more = new StackPanel { Spacing = 14, VerticalAlignment = VerticalAlignment.Top };
        if (stage == TvStage.Ready) more.Children.Add(Pill("Y", T["BsTvOptions"], false, TvOptions, "\uE713"));
        lower.Children.Add(more);
        var lowerRow = Shelf(lower, 24, 22);
        Grid.SetRow(lowerRow, 2);
        root.Children.Add(lowerRow);

        TvPage.Children.Add(root);
        defaultFocus = "badge:A";
        SetHints(stage == TvStage.Ready ? [("Y", "BsTvOptions"), ("LB", "BsHintTabs"), ("B", "BsHintBack")] : [("A", "BsHintSelect"), ("LB", "BsHintTabs"), ("B", "BsHintBack")]);
        Stage.Show(null, Moving);
        StartTvWatch();
    }

    private string PcLine(TvHostState s, TvStage stage)
    {
        if (tvBusy == "install") return T.Format("BsTvInstalling", (int)Math.Round(tvProgress * 100));
        if (tvBusy == "setup") return T["BsTvConfiguring"];
        if (tvBusy == "undo") return T["BsTvUndoing"];
        if (tvError is { } e) return e;
        return stage switch
        {
            TvStage.NotInstalled => T["BsTvPcMissing"],
            TvStage.NotConfigured => T["BsTvPcNoLogin"],
            TvStage.Stopped => T["BsTvPcStopped"],
            _ => T.Format("BsTvPcReady", s.Version ?? "?"),
        };
    }

    private Button? PcAction(TvStage stage)
    {
        if (tvBusy is not null) return null;
        return stage switch
        {
            TvStage.NotInstalled => Pill("A", T["BsTvInstall"], true, ConfirmInstall, "\uE896"),
            TvStage.NotConfigured => Pill("A", T["BsTvSetup"], true, () => _ = RunSetup(), "\uE713"),
            TvStage.Stopped => Pill("A", T["BsTvStart"], true, StartSunshine, "\uE768"),
            _ => null,
        };
    }

    private enum StepState { Done, Now, Later }
    private Border StepCard(int number, string glyph, string title, string body, StepState state, Button? action, UIElement? extra = null)
    {
        var disc = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(22), HorizontalAlignment = HorizontalAlignment.Left,
            Background = state == StepState.Done ? Solid(0xFF, 0x5F, 0xD0, 0x68) : state == StepState.Now ? RoseGradient() : Glass,
            BorderBrush = GlassEdge, BorderThickness = new Thickness(state == StepState.Later ? 1 : 0),
            Child = state == StepState.Done
                ? new FontIcon { Glyph = "\uE73E", FontSize = 18, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) }
                : new TextBlock { Text = number.ToString(Culture), FontSize = 19, FontWeight = FontWeights.Bold, Foreground = state == StepState.Now ? new SolidColorBrush(Microsoft.UI.Colors.White) : Muted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
        top.Children.Add(disc);
        top.Children.Add(new FontIcon { Glyph = glyph, FontSize = 22, Foreground = EyebrowInk, VerticalAlignment = VerticalAlignment.Center });
        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(top);
        stack.Children.Add(new TextBlock { Text = title, FontFamily = Display, FontSize = 24, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
        if (body.Length > 0) stack.Children.Add(Body(body, 16, muted: state != StepState.Now));
        if (extra is not null) stack.Children.Add(extra);
        if (tvBusy == "install" && number == 1) stack.Children.Add(TvBar(tvProgress));
        else if (tvBusy is not null && number == 1) stack.Children.Add(new ProgressRing { IsActive = true, Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Left, Foreground = Solid(0xFF, 0xF2, 0x7B, 0xA8) });
        if (action is not null) { action.HorizontalAlignment = HorizontalAlignment.Left; action.Margin = new Thickness(0, 6, 0, 0); stack.Children.Add(action); }
        return new Border
        {
            Width = 420, MinHeight = 250, Padding = new Thickness(26, 24, 26, 24), CornerRadius = new CornerRadius(24),
            Background = Panel, BorderThickness = new Thickness(state == StepState.Now ? 1.5 : 1),
            BorderBrush = state == StepState.Now ? Solid(0x99, 0xF5, 0x8B, 0xB7) : Solid(0x26, 0xFF, 0xFF, 0xFF),
            Opacity = state == StepState.Later ? 0.72 : 1, Child = stack,
        };
    }

    private static StackPanel Guide(IReadOnlyList<string> lines)
    {
        var list = new StackPanel { Spacing = 8 };
        var n = 1;
        foreach (var line in lines)
        {
            var g = new Grid { ColumnSpacing = 10 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = lines.Count > 1 ? n++ + "." : "✓", FontSize = 16, FontWeight = FontWeights.SemiBold, Foreground = EyebrowInk });
            var t = Body(line, 16); Grid.SetColumn(t, 1); g.Children.Add(t);
            list.Children.Add(g);
        }
        return list;
    }

    private static Grid TvBar(double share)
    {
        var track = new Grid { Height = 10, CornerRadius = new CornerRadius(5), Background = Solid(0x26, 0xFF, 0xFF, 0xFF) };
        track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, share), GridUnitType.Star) });
        track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.001, 1 - share), GridUnitType.Star) });
        track.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = RoseGradient() });
        return track;
    }

    // What the player should know about this PC: the link to the router, the controller, the screen.
    private StackPanel Checks(TvHostState s)
    {
        var list = new StackPanel { Spacing = 4 };
        list.Children.Add(TvLine(TvStreamPlan.Network(s.Wired, s.WifiBand) switch
        {
            TvStreamPlan.NetAdvice.Wired when s.LinkMbps is > 0 and <= 100 => (false, T.Format("BsTvNetSlowCable", s.LinkMbps)),
            TvStreamPlan.NetAdvice.Wired => (true, T["BsTvNetWired"]),
            TvStreamPlan.NetAdvice.Wifi5 => (true, T["BsTvNetWifi5"]),
            TvStreamPlan.NetAdvice.Wifi24 => (false, T["BsTvNetWifi24"]),
            _ => (false, T["BsTvNetWifi"]),
        }));
        list.Children.Add(TvLine(tvPad switch { true => (true, T["BsTvPadOk"]), false => (false, T["BsTvPadMissing"]), _ => ((bool?)null, T[tvState is { } st2 && TvStreamPlan.Stage(st2) == TvStage.Ready ? "BsTvPadChecking" : "BsTvPadUnknown"]) }));
        list.Children.Add(TvLine((true, T["BsTvScreen"])));
        return list;
    }
    private static Grid TvLine((bool? Ok, string Text) line)
    {
        var g = new Grid { ColumnSpacing = 12, Margin = new Thickness(0, 0, 0, 8) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(new FontIcon
        {
            Glyph = line.Ok switch { true => "\uE73E", false => "\uE7BA", _ => "\uE9CE" }, FontSize = 15, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0),
            Foreground = line.Ok switch { true => Solid(0xFF, 0x8A, 0xD6, 0xB3), false => Gold, _ => Faint },
        });
        var t = Body(line.Text, 15); Grid.SetColumn(t, 1); g.Children.Add(t);
        return g;
    }
    private StackPanel Tips()
    {
        var list = new StackPanel { Spacing = 2 };
        var st = tvState;
        var cable = TvStreamPlan.SuggestedBitrate(st?.Wired ?? false, st?.LinkMbps ?? 0, st?.WifiBand, tvWired: true);
        var wifi = TvStreamPlan.SuggestedBitrate(st?.Wired ?? false, st?.LinkMbps ?? 0, st?.WifiBand, tvWired: false);
        foreach (var line in new[] { T["BsTvTipCodec"], T["BsTvTipOpen"], T["BsTvTipRes"], T.Format("BsTvTipBitrate", cable, wifi), T["BsTvTipPacing"], T["BsTvTipGameMode"], T["BsTvTipGameHz"] }) list.Children.Add(CheckLine(line));
        return list;
    }

    // ---------------- Watching (only while the page is visible) ----------------
    private void StartTvWatch()
    {
        if (tvTimer is { IsRunning: true }) return;
        tvCts ??= new CancellationTokenSource();
        tvTimer ??= CreateTvTimer();
        tvTimer.Start();
        _ = PollTvAsync();
    }
    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateTvTimer()
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromSeconds(2);
        t.Tick += (_, _) => _ = PollTvAsync();
        return t;
    }
    private void StopTvWatch()
    {
        tvTimer?.Stop();
        tvCts?.Cancel(); tvCts?.Dispose(); tvCts = null;
    }

    private bool tvPolling;
    private bool tvStale;
    private async Task PollTvAsync()
    {
        if (tvPolling || host is null || H.Tv is null || page != Page.Tv || !IsOpen) return;
        tvPolling = true;
        try
        {
            var token = tvCts?.Token ?? CancellationToken.None;
            var before = (tvState, tvDevices.Count, tvPad, tvPending.Count);
            var state = await Task.Run(Tv.State, token);
            var ready = TvStreamPlan.Stage(state) == TvStage.Ready;
            if (ready && !tvAppChecked) { tvAppChecked = true; await Tv.EnsureAppAsync(Environment.ProcessPath ?? "", DevArgument, token, allowRestart: !H.TvStreaming()); }
            var devices = ready ? await Tv.DevicesAsync(token) : [];
            var pad = ready ? await Tv.ControllerReadyAsync(token) : null;
            var pending = ready ? await Tv.PendingAsync(token) : [];
            if (page != Page.Tv || !IsOpen) return;
            tvState = state; tvDevices = devices; tvPad = pad; tvPending = pending;
            // A change seen while a sheet is open or a step is busy is drawn as soon as the page is free again
            // (the first load after Sunshine restarted stayed unticked until the player left the page).
            if (before != (tvState, tvDevices.Count, tvPad, tvPending.Count)) tvStale = true;
            if (tvStale && !SheetOpen && tvBusy is null) { tvStale = false; Refresh(); }
            var waiting = pending.FirstOrDefault(p => !tvAsked.Contains(p.Id));
            if (waiting.Id is { Length: > 0 } && !SheetOpen && tvBusy is null) { tvAsked.Add(waiting.Id); OpenPin(waiting.Id, waiting.Name); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Serilog.Log.Debug(ex, "TV page refresh"); }
        finally { tvPolling = false; }
    }

    // ---------------- Install / set up ----------------
    private void ConfirmInstall()
    {
        var what = new StackPanel { Spacing = 2 };
        foreach (var key in new[] { "BsTvWhat1", "BsTvWhat2", "BsTvWhat3", "BsTvWhat4" }) what.Children.Add(CheckLine(T[key]));
        ShowSheet(T["BsTvInstallTitle"], T["BsTvInstallBody"], what,
        [
            ("A", T["BsTvInstallGo"], true, () => _ = InstallAsync()),
            ("B", T["BsCancel"], false, () => { }),
        ], eyebrow: "Sunshine", decor: new Dictionary<string, (string?, string?)> { ["A"] = (T["BsTvInstallDetail"], "\uE896") });
    }

    private async Task InstallAsync()
    {
        tvError = null; tvBusy = "install"; tvProgress = 0; Refresh();
        try
        {
            var installer = await Tv.LatestAsync(CancellationToken.None);
            if (installer is null) { tvError = T["BsTvNoInstaller"]; return; }
            var progress = new Progress<double>(p =>
            {
                tvProgress = p;
                var shown = (int)(p * 20); // a new step every 5 %
                if (shown != tvShownPercent && page == Page.Tv && !SheetOpen) { tvShownPercent = shown; Refresh(); }
            });
            if (!await Tv.InstallAsync(installer, progress, CancellationToken.None)) { tvError = T["BsTvInstallFailed"]; return; }
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Sunshine install"); tvError = T["BsTvInstallFailed"]; return; }
        finally { tvBusy = null; tvState = null; if (IsOpen) Refresh(); }
        await RunSetup();
    }

    private async Task RunSetup()
    {
        tvError = null; tvBusy = "setup"; Refresh();
        string? failure;
        try { failure = await Tv.ConfigureAsync(Environment.ProcessPath ?? "", CancellationToken.None,
            DevArgument); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Sunshine setup"); failure = "failed"; }
        tvBusy = null; tvState = null;
        tvError = failure switch { null => null, "login" => T["BsTvLoginTaken"], "offline" => T["BsTvOffline"], _ => T["BsTvSetupFailed"] };
        if (failure is null) Serilog.Log.Information("Sunshine set up for Modo Lotus");
        if (IsOpen) Refresh();
    }

    private void StartSunshine()
    {
        // The service starts with Windows; when it is stopped, Windows' Services asks for administrator to start it.
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sc.exe", "start " + TvStreamPlan.ServiceName) { UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden });
            p?.WaitForExit(15000);
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Sunshine start"); }
        tvState = null; Refresh();
    }

    private void TvOptions()
    {
        // "Fechar" first and focused: the safe choice is the one A presses. Undo sits last, behind Y.
        var actions = new List<(string, string, bool, Action)> { ("A", T["BsTvClose"], true, () => { }) };
        var decor = new Dictionary<string, (string?, string?)> { ["A"] = (null, "\uE711") };
        if (tvDevices.FirstOrDefault() is { } device)
        {
            actions.Add(("X", T.Format("BsTvForget", device.Name), false, () => _ = ForgetAsync(device)));
            decor["X"] = (T["BsTvForgetDetail"], "\uE74D");
        }
        actions.Add(("Y", T["BsTvUndo"], false, () => _ = UndoAsync()));
        decor["Y"] = (tvState?.InstalledByLotus == true ? T["BsTvUndoDetailUninstall"] : T["BsTvUndoDetail"], "\uE7A7");
        actions.Add(("B", T["BsCancel"], false, () => { }));
        ShowSheet(T["BsTvOptions"], "", null, actions, eyebrow: T["BsTvTab"], decor: decor);
    }

    private async Task ForgetAsync(TvDevice device)
    {
        await Tv.ForgetAsync(device.Id, CancellationToken.None);
        tvDevices = await Tv.DevicesAsync(CancellationToken.None);
        Refresh();
    }

    private async Task UndoAsync()
    {
        tvBusy = "undo"; tvError = null; Refresh();
        var ok = await Tv.UndoAsync(CancellationToken.None);
        if (ok && tvState?.InstalledByLotus == true) ok = await Tv.UninstallAsync();
        tvBusy = null; tvState = null; tvDevices = [];
        if (!ok) tvError = T["BsTvUndoFailed"];
        Refresh();
    }

    // ---------------- PIN (typed with the controller) ----------------
    private string pin = "", pinPairing = "", pinDevice = "";
    private TextBlock? pinText, pinStatus;

    private void OpenPin(string pairingId, string device)
    {
        pin = ""; pinPairing = pairingId; pinDevice = device;
        SheetContent.Children.Clear();
        sheetKind = SheetKind.Pin;
        Sheet.Width = 620; Sheet.VerticalAlignment = VerticalAlignment.Center; Sheet.Margin = new Thickness(0);
        SheetContent.Spacing = 16;
        SheetContent.Children.Add(Eyebrow(T["BsTvTab"]));
        SheetContent.Children.Add(new TextBlock { Text = T.Format("BsTvPinTitle", device.Length > 0 ? device : T["BsTvSomeTv"]), FontFamily = Display, FontSize = 32, FontWeight = FontWeights.Bold, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
        SheetContent.Children.Add(Body(T["BsTvPinBody"], 16, muted: true));
        pinText = new TextBlock { FontFamily = Display, FontSize = 56, FontWeight = FontWeights.Bold, CharacterSpacing = 600, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center };
        SheetContent.Children.Add(new Border { Height = 92, CornerRadius = new CornerRadius(24), Background = Solid(0x4D, 0x0B, 0x07, 0x10), BorderBrush = Solid(0x66, 0xF2, 0x7B, 0xA8), BorderThickness = new Thickness(1.5), Child = pinText });
        pinStatus = new TextBlock { FontSize = 15, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center };
        SheetContent.Children.Add(pinStatus);
        var pad = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var row in new[] { "123", "456", "789" })
        {
            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            foreach (var k in row) { var ch = k.ToString(); r.Children.Add(Key(ch, 120, () => PinType(ch), "pin:" + ch)); }
            pad.Children.Add(r);
        }
        var last = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        last.Children.Add(Key(T["BsKeyDelete"], 120, PinDelete, "pin:del", "X"));
        last.Children.Add(Key("0", 120, () => PinType("0"), "pin:0"));
        last.Children.Add(Key(T["BsTvPinOk"], 120, () => _ = PinSubmit(), "pin:ok", null, null, primary: true));
        pad.Children.Add(last);
        SheetContent.Children.Add(pad);
        sheetCancel = () => CloseSheet();
        UpdatePin();
        OpenSheetLayer(0.72);
        SetHints([("A", "BsHintType"), ("X", "BsKeyDelete"), ("B", "BsHintClose")]);
        DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            Descendants(SheetContent).OfType<Button>().FirstOrDefault(b => Equals(b.Tag, "pin:1"))?.Focus(FocusState.Keyboard));
    }

    private void PinType(string digit) { if (pin.Length < 4) { pin += digit; UpdatePin(); if (pin.Length == 4) FocusPinOk(); } }
    private void PinDelete() { if (pin.Length > 0) { pin = pin[..^1]; UpdatePin(); } }
    private void FocusPinOk() => Descendants(SheetContent).OfType<Button>().FirstOrDefault(b => Equals(b.Tag, "pin:ok"))?.Focus(FocusState.Keyboard);
    private void UpdatePin()
    {
        if (pinText is null) return;
        pinText.Text = string.Concat(Enumerable.Range(0, 4).Select(i => i < pin.Length ? pin[i].ToString() : "–"));
        if (pinStatus is not null && tvBusy != "pair") pinStatus.Text = T["BsTvPinHint"];
    }

    private async Task PinSubmit()
    {
        if (!TvStreamPlan.ValidPin(pin) || tvBusy is not null) { Sound(ElementSoundKind.Focus); return; }
        tvBusy = "pair";
        if (pinStatus is not null) pinStatus.Text = T["BsTvPairing"];
        var ok = await Tv.PairAsync(pinPairing, pin, pinDevice.Length > 0 ? pinDevice : "TV", CancellationToken.None);
        tvBusy = null;
        if (ok)
        {
            Serilog.Log.Information("TV paired through Sunshine");
            CloseSheet(restore: false);
            tvDevices = await Tv.DevicesAsync(CancellationToken.None);
            tvPending = [];
            ShowSheet(T["BsTvPairedTitle"], T["BsTvPairedBody"], null, [("A", T["BsTvGotIt"], true, () => { })], eyebrow: T["BsTvTab"]);
            return;
        }
        pin = ""; UpdatePin();
        if (pinStatus is not null) pinStatus.Text = T["BsTvPinWrong"];
    }

    private bool HandlePinPad(PadCommand command)
    {
        switch (command)
        {
            case PadCommand.Secondary: Sound(ElementSoundKind.Invoke); PinDelete(); return true;
            case PadCommand.Menu: _ = PinSubmit(); return true;
            case PadCommand.TabLeft or PadCommand.TabRight or PadCommand.Option: return true;
            default: return false;
        }
    }
    private bool PinKey(VirtualKey key)
    {
        if (key is >= VirtualKey.Number0 and <= VirtualKey.Number9) { PinType(((char)('0' + (key - VirtualKey.Number0))).ToString()); return true; }
        if (key is >= VirtualKey.NumberPad0 and <= VirtualKey.NumberPad9) { PinType(((char)('0' + (key - VirtualKey.NumberPad0))).ToString()); return true; }
        if (key == VirtualKey.Back) { PinDelete(); return true; }
        if (key == VirtualKey.Enter) { _ = PinSubmit(); return true; }
        return false;
    }
}
