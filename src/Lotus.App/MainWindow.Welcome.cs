using Lotus.Core.Welcome;
using Microsoft.UI.Xaml;

namespace Lotus.App;

// "Conheça o Lotus" guide: on the first run it is the only welcome (account and look are pages of it), after each
// update it opens on Novidades; always after the opening intro has finished. Settings can open it again at any time.
public sealed partial class MainWindow
{
    public void SayRestoreFailed() => AfterIntro(() => Notice.Show(new(text["BackupCategory"], text["BkRestoreFailedTitle"], text["BkRestoreFailedBody"], "\uE777", null,
        [new(text["GsClose"], () => Notice.Hide(), Primary: true)], Seconds: 60)));

    private void StartWelcome()
    {
        var args = Environment.GetCommandLineArgs();
        var p = preferences.Current;
        var opening = WelcomePlan.Decide(p.Onboarded, p.WelcomeSeenVersion, AppVersionText(),
            args.Contains(Lotus.Infrastructure.Setup.WindowsStartup.MinimizedArgument), args.Contains("--dev-instance"),
            args.Contains(WelcomePlan.TourArgument), args.Contains(WelcomePlan.WhatsNewArgument));
        Tour.TryRequested += (_, route) => ViewModel.NavigateCommand.Execute(route);
        // Language chosen in the guide: the whole app switches (same as Settings), then the guide is redrawn.
        Tour.LanguageRequested += (_, language) =>
        {
            preferencesViewModel.LanguageIndex = language == "en-US" ? 1 : 0;
            DispatcherQueue.TryEnqueueSafe(() => { if (Tour.IsOpen) Tour.Retext(NewTourModel(tourFirstRun)); });
        };
        Tour.Closed += (_, _) =>
        {
            MarkWelcomeSeen();
            palette.Apply(preferences.Current.Theme, preferences.Current.ActiveCustom()); palette.ApplyAccent(preferences.Current.Accent);
            ShowProfile(); ShowRoute(force: true);
        };
        if (onboarding.NeedsWelcome || args.Contains(WelcomePlan.FirstRunArgument)) { AfterIntro(() => OpenTour(WelcomeOpening.Tour, firstRun: true)); return; }
        if (opening != WelcomeOpening.None) AfterIntro(() => OpenTour(opening));
        else AfterIntro(() => { if (AppWindow.IsVisible) UiSound.Play(UiSound.Cue.Startup); }); // soft hello (not when starting in the tray)
    }

    // firstRun: the guide also asks for the account and the look (saved when it closes, like the old profile setup).
    private bool tourFirstRun;
    public void OpenTour(WelcomeOpening opening, bool firstRun = false)
    {
        if (Tour.IsOpen || Onboarding.IsOpen) return;
        tourFirstRun = firstRun;
        Tour.MotionEnabled = !preferences.Current.ReduceMotion;
        Tour.Backup = backup;
        Tour.Open(NewTourModel(firstRun), opening == WelcomeOpening.None ? WelcomeOpening.Tour : opening, firstRun ? onboarding : null);
    }

    private WelcomeTourViewModel NewTourModel(bool firstRun)
    {
        WhatsNewNotes? notes = null;
        try
        {
            // Notes in the app's language: English has its own file (from the beta on); Portuguese, or no English
            // notes for this version, falls back to the main CHANGELOG.
            foreach (var file in WhatsNewReader.Files(text.Language))
            {
                var path = System.IO.Path.Combine(AppContext.BaseDirectory, file);
                if (File.Exists(path) && WhatsNewReader.Read(File.ReadAllText(path), AppVersionText()) is { } found) { notes = found; break; }
            }
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "What's new notes not read"); }
        return new WelcomeTourViewModel(text, notes, includeSetup: firstRun);
    }

    // A development instance shares the player's data: it never marks the guide as seen for the installed Lotus.
    private void MarkWelcomeSeen()
    {
        if (Environment.GetCommandLineArgs().Contains("--dev-instance")) return;
        var version = AppVersionText();
        if (version.Length > 0 && preferences.Current.WelcomeSeenVersion != version) preferences.Update(preferences.Current with { WelcomeSeenVersion = version });
    }

    // Runs after the opening intro (right away when there is none), so nothing opens or plays underneath it.
    private void AfterIntro(Action action)
    {
        DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (Intro.Visibility != Visibility.Visible) { action(); return; }
            EventHandler? handler = null;
            handler = (_, _) => { Intro.Finished -= handler; action(); };
            Intro.Finished += handler;
        });
    }
}
