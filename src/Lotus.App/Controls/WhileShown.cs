namespace Lotus.App.Controls;

// Pages are rebuilt on every visit while their view models live as long as the window. A handler left on such a
// view model keeps the old page (and its images) alive and keeps repainting it off screen, so hook it only while
// the control is on screen. The IsLoaded check skips WinUI's late Unloaded that follows a re-parent's Loaded.
internal static class WhileShown
{
    public static void Hook(Microsoft.UI.Xaml.FrameworkElement owner, Action attach, Action detach)
    {
        owner.Loaded += (_, _) => { detach(); attach(); };
        owner.Unloaded += (_, _) => { if (!owner.IsLoaded) detach(); };
    }
}
