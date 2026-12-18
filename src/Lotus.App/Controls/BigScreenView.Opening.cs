using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Animation;

namespace Lotus.App.Controls;

// Opening (about 1.9 s): the lotus unfolds petal by petal from the back to the front, a light runs along its gold rim, a rosé ring and glow bloom, "Lotus" rises with
// a light passing over it, then the flower flies to the top bar and becomes its logo while the screen rises behind it.
// One storyboard of independent animations (transforms and opacity run on the compositor), so building the pages at the
// same moment never makes it stutter. Skipped with Reduce motion.
public sealed partial class BigScreenView
{
    private Storyboard? opening;

    private void PlayOpening()
    {
        opening?.Stop();
        Opening.Visibility = Visibility.Visible;
        LogoSlot.Opacity = 0;
        ShellMove.Y = 0; Shell.Opacity = 0;
        Root.UpdateLayout();
        // Where the flower lands: the logo in the top bar (measured with the shell in its final place). Before the window
        // has its first layout (opened at launch, from the TV) there is nothing to measure: the screen shows at once.
        Windows.Foundation.Point flower, logo;
        try
        {
            flower = OpeningFlower.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point(OpeningFlower.ActualWidth / 2, OpeningFlower.ActualHeight / 2));
            logo = LogoSlot.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point(LogoSlot.ActualWidth / 2, LogoSlot.ActualHeight / 2));
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ArgumentException)
        {
            Serilog.Log.Debug(ex, "Big screen opening skipped (no layout yet)");
            Opening.Visibility = Visibility.Collapsed; Shell.Opacity = 1; ShellMove.Y = 0; LogoSlot.Opacity = 1;
            FocusSoon();
            return;
        }
        var scale = OpeningFlower.ActualWidth > 0 ? LogoSlot.ActualWidth / OpeningFlower.ActualWidth : 0.17;
        ShellMove.Y = 34;
        UiSound.Play(UiSound.Cue.Startup);

        var sb = new Storyboard();
        EasingFunctionBase Out() => new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 };
        EasingFunctionBase Spring(double amplitude = 0.35) => new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = amplitude };
        EasingFunctionBase Soft() => new SineEase { EasingMode = EasingMode.EaseInOut };

        Keys(sb, OpeningBack, "Opacity", (0, 1, null), (1150, 1, null), (1750, 0, Soft()));
        // Petals unfold from the back to the front: the outer pair, then the inner pair open outward (with a little
        // spring), then the front petal grows up from its base; its inner light and the gold core come last.
        Keys(sb, PetalCenter, "Opacity", (0, 0, null), (340, 0, null), (560, 1, Soft()));
        Keys(sb, CenterT, "ScaleY", (0, 0.15, null), (340, 0.15, null), (960, 1, Spring()));
        Keys(sb, CenterT, "ScaleX", (0, 0.55, null), (340, 0.55, null), (960, 1, Spring()));
        Keys(sb, PetalLight, "Opacity", (0, 0, null), (700, 0, null), (980, 1, Soft()));
        Keys(sb, Sparks, "Opacity", (0, 0, null), (760, 0, null), (1000, 1, Soft()));
        // A light runs once along the gold rim.
        Keys(sb, Sheen, "Opacity", (0, 0, null), (900, 0, null), (960, 1, null), (1260, 1, null), (1320, 0, null));
        Keys(sb, SheenA, "Offset", (0, 0, null), (900, 0, null), (1260, 0.88, Soft()));
        Keys(sb, SheenB, "Offset", (0, 0.06, null), (900, 0.06, null), (1260, 0.94, Soft()));
        Keys(sb, SheenC, "Offset", (0, 0.12, null), (900, 0.12, null), (1260, 1, Soft()));
        foreach (var (petal, transform, angle, at) in new[] { (PetalOuterLeft, OuterLeftT, 46.0, 60.0), (PetalOuterRight, OuterRightT, -46.0, 60.0), (PetalInnerLeft, InnerLeftT, 28.0, 200.0), (PetalInnerRight, InnerRightT, -28.0, 200.0) })
        {
            Keys(sb, petal, "Opacity", (0, 0, null), (at, 0, null), (at + 220, 1, Soft()));
            Keys(sb, transform, "Rotation", (0, angle, null), (at, angle, null), (at + 680, 0, Spring(0.45)));
            Keys(sb, transform, "ScaleX", (0, 0.6, null), (at, 0.6, null), (at + 600, 1, Out()));
            Keys(sb, transform, "ScaleY", (0, 0.6, null), (at, 0.6, null), (at + 600, 1, Out()));
        }
        Keys(sb, PetalCore, "Opacity", (0, 0, null), (640, 0, null), (900, 1, Soft()));
        // Light: a thin ring expands once, a soft glow breathes behind the flower and fades as it leaves.
        Keys(sb, Ring, "Opacity", (0, 0, null), (380, 0, null), (480, 0.85, null), (1300, 0, Soft()));
        Keys(sb, RingScale, "ScaleX", (0, 0.55, null), (380, 0.55, null), (1300, 2.6, Out()));
        Keys(sb, RingScale, "ScaleY", (0, 0.55, null), (380, 0.55, null), (1300, 2.6, Out()));
        Keys(sb, Glow, "Opacity", (0, 0, null), (520, 0.95, Soft()), (1100, 0.7, null), (1550, 0, Soft()));
        Keys(sb, GlowScale, "ScaleX", (0, 0.35, null), (620, 1.05, Out()), (1550, 2.4, Out()));
        Keys(sb, GlowScale, "ScaleY", (0, 0.35, null), (620, 1.05, Out()), (1550, 2.4, Out()));
        // The word: rises in, a light passes over it, then it leaves before the flower flies.
        Keys(sb, OpeningWords, "Opacity", (0, 0, null), (440, 0, null), (760, 1, Soft()), (1100, 1, null), (1300, 0, Soft()));
        Keys(sb, WordsMove, "Y", (0, 16, null), (440, 16, null), (860, 0, Out()));
        Keys(sb, ShineA, "Offset", (0, 0, null), (640, 0, null), (1180, 0.88, Soft()));
        Keys(sb, ShineB, "Offset", (0, 0.06, null), (640, 0.06, null), (1180, 0.94, Soft()));
        Keys(sb, ShineC, "Offset", (0, 0.12, null), (640, 0.12, null), (1180, 1, Soft()));
        // Flight to the top bar: the flower shrinks into the logo's exact place; the logo takes over with a small pop.
        Keys(sb, Fly, "TranslateX", (0, 0, null), (1180, 0, null), (1720, logo.X - flower.X, Out()));
        Keys(sb, Fly, "TranslateY", (0, 0, null), (1180, 0, null), (1720, logo.Y - flower.Y, Out()));
        Keys(sb, Fly, "ScaleX", (0, 0.92, null), (900, 1, Soft()), (1180, 1, null), (1720, scale, Out()));
        Keys(sb, Fly, "ScaleY", (0, 0.92, null), (900, 1, Soft()), (1180, 1, null), (1720, scale, Out()));
        Keys(sb, OpeningFlower, "Opacity", (0, 1, null), (1700, 1, null), (1730, 0, null));
        Keys(sb, LogoSlot, "Opacity", (0, 0, null), (1700, 0, null), (1720, 1, null));
        Keys(sb, LogoPop, "ScaleX", (0, 1, null), (1710, 1.28, null), (2050, 1, Spring(0.6)));
        Keys(sb, LogoPop, "ScaleY", (0, 1, null), (1710, 1.28, null), (2050, 1, Spring(0.6)));
        // The screen rises behind.
        Keys(sb, Shell, "Opacity", (0, 0, null), (1250, 0, null), (1780, 1, Soft()));
        Keys(sb, ShellMove, "Y", (0, 34, null), (1250, 34, null), (1880, 0, Out()));

        sb.Completed += (_, _) =>
        {
            if (!ReferenceEquals(opening, sb)) return;
            // Hand the final values to the elements, then let go of the storyboard (it would otherwise hold them).
            Shell.Opacity = 1; ShellMove.Y = 0; LogoSlot.Opacity = 1; LogoPop.ScaleX = LogoPop.ScaleY = 1;
            Opening.Visibility = Visibility.Collapsed;
            sb.Stop(); opening = null;
            ResetOpening();
            FocusFirst();
        };
        opening = sb;
        sb.Begin();
    }

    private void ResetOpening()
    {
        Fly.TranslateX = Fly.TranslateY = 0; Fly.ScaleX = Fly.ScaleY = 1; OpeningFlower.Opacity = 1;
        foreach (var p in new UIElement[] { PetalCenter, PetalInnerLeft, PetalInnerRight, PetalOuterLeft, PetalOuterRight, PetalCore, PetalLight, Sparks, Sheen, OpeningWords, Glow, Ring }) p.Opacity = 0;
    }

    private static void Keys(Storyboard sb, DependencyObject target, string property, params (double Ms, double Value, EasingFunctionBase? Ease)[] keys)
    {
        var a = new DoubleAnimationUsingKeyFrames { EnableDependentAnimation = true };
        foreach (var (ms, value, ease) in keys)
            a.KeyFrames.Add(new EasingDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), Value = value, EasingFunction = ease });
        Storyboard.SetTarget(a, target);
        Storyboard.SetTargetProperty(a, property);
        sb.Children.Add(a);
    }
}
