using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace Lotus.App.Controls;

// Things that come and go on their own: the floating "two middle buttons" tip, the Descobrir background that turns
// through the games while nothing moves, and the fade to black into and out of a game. Timers run only while needed.
public sealed partial class BigScreenView
{
    // ---------------- Floating tip ----------------
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? tipTimer;
    private void ShowComboTip(TimeSpan delay)
    {
        tipTimer?.Stop();
        tipTimer = DispatcherQueue.CreateTimer();
        tipTimer.IsRepeating = false;
        var step = 0;
        tipTimer.Interval = delay;
        tipTimer.Tick += (t, _) =>
        {
            if (!IsOpen) { HideComboTip(); return; }
            if (step++ == 0)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
                row.Children.Add(MiddleButtonsArt(118));
                var words = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 330 };
                words.Children.Add(new TextBlock { Text = T["BsMiddleButtonsShort"], FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
                words.Children.Add(new TextBlock { Text = T["BsComboHint"], FontSize = 14, Foreground = Muted, TextWrapping = TextWrapping.Wrap });
                row.Children.Add(words);
                TipToast.Child = row;
                TipToast.Visibility = Visibility.Visible;
                Fade(TipToast, 0, 1, 26, 0, 420);
                t.Interval = TimeSpan.FromSeconds(7);
                t.Start();
            }
            else HideComboTip(animate: true);
        };
        tipTimer.Start();
    }

    private void HideComboTip(bool animate = false)
    {
        tipTimer?.Stop(); tipTimer = null;
        if (TipToast.Visibility != Visibility.Visible) return;
        if (!animate || !Moving) { TipToast.Visibility = Visibility.Collapsed; TipToast.Child = null; return; }
        var sb = Fade(TipToast, 1, 0, 0, 16, 320);
        sb.Completed += (_, _) => { TipToast.Visibility = Visibility.Collapsed; TipToast.Child = null; };
    }

    // Opacity (and a small rise) on an element, as a storyboard; immediate when motion is off.
    private Storyboard Fade(UIElement target, double from, double to, double riseFrom, double riseTo, int ms)
    {
        var sb = new Storyboard();
        var transform = target.RenderTransform as Microsoft.UI.Xaml.Media.TranslateTransform ?? new Microsoft.UI.Xaml.Media.TranslateTransform();
        target.RenderTransform = transform;
        var duration = TimeSpan.FromMilliseconds(Moving ? ms : 1);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var o = new DoubleAnimation { From = from, To = to, Duration = duration, EasingFunction = ease };
        Storyboard.SetTarget(o, target); Storyboard.SetTargetProperty(o, "Opacity");
        var y = new DoubleAnimation { From = riseFrom, To = riseTo, Duration = duration, EasingFunction = ease };
        Storyboard.SetTarget(y, transform); Storyboard.SetTargetProperty(y, "Y");
        sb.Children.Add(o); sb.Children.Add(y);
        sb.Begin();
        return sb;
    }

    // ---------------- Descobrir: the background turns through the games ----------------
    // The background follows the cover in focus; after a while without moving it goes on to the next games of the page
    // (high-quality hero art), one every few seconds. Only on Descobrir, only while motion is allowed.
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? rotation;
    private int rotationIndex;

    private void RestartRotation()
    {
        rotation?.Stop();
        if (!Moving || page != Page.Discover || H.Catalog is not { } c || c.Items.Count < 2) return;
        rotation ??= CreateRotation();
        rotation.Interval = TimeSpan.FromSeconds(9);
        rotation.Start();
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateRotation()
    {
        var t = DispatcherQueue.CreateTimer();
        t.IsRepeating = true;
        t.Tick += (_, _) =>
        {
            if (!IsOpen || page != Page.Discover || SheetOpen || H.Catalog is not { } c || c.Items.Count < 2) { StopRotation(); return; }
            rotationIndex = (rotationIndex + 1) % Math.Min(c.Items.Count, 40);
            var item = c.Items[rotationIndex].Item;
            ShowCatalogArt(item.AppId, item.Wide);
            t.Interval = TimeSpan.FromSeconds(7);
        };
        return t;
    }

    private void StopRotation() => rotation?.Stop();

    // ---------------- Into and out of the game ----------------
    // The big screen goes to black before the game takes the screen, and comes back from black after it is kept.
    private Task FadeToBlack(int ms = 320)
    {
        var done = new TaskCompletionSource();
        if (!Moving) { FadeCover.Opacity = 1; done.SetResult(); return done.Task; }
        var sb = Fade(FadeCover, FadeCover.Opacity, 1, 0, 0, ms);
        sb.Completed += (_, _) => done.TrySetResult();
        return done.Task;
    }

    // Lotus came back in front by some other way (the game closed, the PC woke): no black left over.
    public void Reveal() => FadeFromBlack();

    private void FadeFromBlack(int ms = 420)
    {
        if (FadeCover.Opacity <= 0) return;
        if (!Moving) { FadeCover.Opacity = 0; return; }
        Fade(FadeCover, FadeCover.Opacity, 0, 0, 0, ms);
    }
}
