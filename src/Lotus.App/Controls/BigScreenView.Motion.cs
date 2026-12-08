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

    // ---------------- Home and game page: the game's pictures in the background ----------------
    // The key art first (about 6 s), then the game's own screenshots (full size, cached by the catalog) cross-fade one by
    // one and the cycle goes back to the key art. Only while this screen is in front, on Home or a game page, with motion
    // allowed and no game running; one picture is loaded at a time (the next one). Without screenshots, the art stays.
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? slideTimer;
    private string? slideKey, slideHero;
    private IReadOnlyList<string> slides = [];
    private int slideIndex, slideToken;

    private async void StartSlides(string key, string? steamId)
    {
        slideTimer?.Stop();
        slides = []; slideIndex = -1; slideKey = key; slideHero = null;
        var mine = ++slideToken;
        if (steamId is null) return;
        IReadOnlyList<string> shots = [];
        try
        {
            shots = (await H.Details(steamId))?.Screenshots ?? [];
            slideHero = (await ArtOf(key, steamId, null)).Hero.FirstOrDefault();
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen slideshow"); }
        if (mine != slideToken || shots.Count == 0) return;
        slides = [.. shots.Take(12)];
        ResumeSlides();
    }

    private bool SlidesAllowed => IsOpen && active && Moving && !SheetOpen && page is Page.Home or Page.Game
        && !(H.Running() is { } r && !H.Resume.IsPaused(r));

    private void ResumeSlides()
    {
        if (slides.Count == 0 || !SlidesAllowed) return;
        if (slideTimer is null)
        {
            slideTimer = DispatcherQueue.CreateTimer();
            slideTimer.IsRepeating = true;
            slideTimer.Tick += (t, _) =>
            {
                if (!SlidesAllowed || slides.Count == 0) { t.Stop(); return; }
                slideIndex++;
                if (slideIndex >= slides.Count) slideIndex = slideHero is null ? 0 : -1; // the cycle goes back to the key art
                var next = slideIndex < 0 ? slideHero : slides[slideIndex];
                Stage.FadeMs = 1200;
                Stage.Show(next, true);
                t.Interval = TimeSpan.FromSeconds(slideIndex < 0 ? 6 : 7);
            };
        }
        slideTimer.Interval = TimeSpan.FromSeconds(6);
        slideTimer.Start();
    }

    private void StopSlides()
    {
        slideTimer?.Stop();
        slideToken++; slides = []; slideKey = null; slideHero = null;
    }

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
