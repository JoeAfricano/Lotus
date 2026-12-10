using System.Runtime.CompilerServices;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Lotus.App.Controls;

// The mouse on the big screen. The controller moves the focus; the mouse only points. While the mouse is in use
// ("pointer mode") the thing under it lights up like the focus would, without taking the focus: nothing scrolls under
// the cursor, nothing moves between press and release, so one click always lands. The caption and the background follow
// only after the cursor rests on a thing for a moment (no picture is loaded while just passing over). The first press of
// the controller or a key brings the focus to what the mouse last pointed at, and the controller goes on from there.
public sealed partial class BigScreenView
{
    // The hand cursor is set on the big screen itself, which never leaves the window, and switched while the mouse is
    // over something to click. A cursor set on the buttons crashed Lotus inside WinUI when a page was rebuilt under a
    // resting cursor (the element that owned the cursor was removed while the pointer was over it).
    private static readonly InputCursor HandCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand), ArrowCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
    private void SetHand(bool on) => ProtectedCursor = on ? HandCursor : ArrowCursor;

    private sealed record Look(Action<bool> Light, Action Settle);
    private readonly ConditionalWeakTable<Button, Look> looks = new();
    private bool pointerMode;
    private Button? hovered;
    private Windows.Foundation.Point lastPointer = new(-1, -1);
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? restTimer;
    private const int RestMs = 220; // how long the cursor rests on a thing before the caption and background follow it

    private Button? FocusedButton => XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as Button;

    // A real move of the mouse (not content sliding under a still cursor) switches to pointer mode.
    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint(Root).Position;
        var moved = lastPointer.X >= 0 && Math.Abs(p.X - lastPointer.X) + Math.Abs(p.Y - lastPointer.Y) > 3;
        lastPointer = p;
        if (moved && !pointerMode) EnterPointerMode();
    }

    // The mouse's back button works like B.
    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var props = e.GetCurrentPoint(Root).Properties;
        if (!props.IsXButton1Pressed) return;
        e.Handled = true;
        if (Opening.Visibility != Visibility.Visible) Back();
    }

    private void EnterPointerMode()
    {
        pointerMode = true;
        if (FocusedButton is { } f && !ReferenceEquals(f, hovered) && looks.TryGetValue(f, out var look)) look.Light(false);
    }

    // The controller or a key is back: the focus goes to what the mouse pointed at last. True when that was a move the
    // command should not repeat (the first press only shows where the focus is).
    private bool ExitPointerMode()
    {
        if (!pointerMode) return false;
        pointerMode = false;
        restTimer?.Stop();
        var target = hovered;
        hovered = null;
        if (target is not null && target.XamlRoot is not null && IsInside(target, SearchRoot) && looks.TryGetValue(target, out var look))
        {
            if (ReferenceEquals(FocusedButton, target)) { look.Light(true); look.Settle(); }
            else target.Focus(FocusState.Keyboard);
            return true;
        }
        if (FocusedButton is { } f && looks.TryGetValue(f, out var fl)) { fl.Light(true); return true; }
        return false;
    }

    private void Hover(Button b, PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint(Root).Position;
        if (!pointerMode)
        {
            var moved = lastPointer.X >= 0 && Math.Abs(p.X - lastPointer.X) + Math.Abs(p.Y - lastPointer.Y) > 3;
            lastPointer = p;
            if (!moved) return; // the page moved under a still cursor: the controller keeps the focus
            EnterPointerMode();
        }
        if (b.XamlRoot is null) return;
        if (hovered is { } old && !ReferenceEquals(old, b) && looks.TryGetValue(old, out var oldLook)) oldLook.Light(false);
        hovered = b;
        SetHand(true);
        if (!looks.TryGetValue(b, out var look)) return;
        look.Light(true);
        restTimer ??= CreateRestTimer();
        restTimer.Stop(); restTimer.Start();
    }

    // A rebuild removes the old elements: nothing may light or settle them afterwards.
    private void ForgetHover()
    {
        restTimer?.Stop();
        hovered = null;
        SetHand(false);
    }

    private void Unhover(Button b)
    {
        if (!ReferenceEquals(hovered, b)) return;
        hovered = null;
        restTimer?.Stop();
        SetHand(false);
        if (pointerMode && looks.TryGetValue(b, out var look)) look.Light(false);
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateRestTimer()
    {
        var t = DispatcherQueue.CreateTimer();
        t.Interval = TimeSpan.FromMilliseconds(RestMs); t.IsRepeating = false;
        t.Tick += (_, _) => { if (pointerMode && hovered is { XamlRoot: not null } h && looks.TryGetValue(h, out var look)) look.Settle(); };
        return t;
    }

    // A row that scrolls sideways (a shelf of games, chips, cards): room around its items for the focus ring, the halo and
    // the lift (a ScrollViewer clips at its edges), and the mouse wheel scrolls it sideways while the cursor is over it.
    private ScrollViewer Shelf(FrameworkElement content, double side = 34, double ends = 30)
    {
        var room = new Thickness(side, ends, side, ends);
        if (content is StackPanel panel) panel.Padding = room; else content.Margin = room;
        var scroll = new ScrollViewer
        {
            Content = content, Margin = new Thickness(-side, -ends, -side, -ends),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled,
        };
        scroll.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, e) =>
        {
            if (scroll.ScrollableWidth <= 0) return; // nothing to scroll: the page under it keeps the wheel
            var delta = e.GetCurrentPoint(scroll).Properties.MouseWheelDelta;
            scroll.ChangeView(Math.Clamp(scroll.HorizontalOffset - delta * 1.6, 0, scroll.ScrollableWidth), null, null, !Moving);
            e.Handled = true;
        }), true);
        return scroll;
    }
}
