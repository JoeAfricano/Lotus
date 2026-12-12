namespace Lotus.Core.Games;

// Where Lotus is for the player.
//   Behind  = another window has the focus
//   Covered = Lotus has the focus, but another window is drawn over it. Happens when a game closes its first window (the
//             focus falls back to Lotus) and Windows shows the next one on top without giving it the focus.
public enum WindowPlace { Front, Behind, Covered }

// The controller belongs to what the player sees. Lotus listens only while in front and, after coming back, only once
// everything is released: a button still held from the game is never a press in Lotus.
public sealed class PadGate
{
    private bool released;
    public void Close() => released = false;
    public bool Open(WindowPlace place, PadState state)
    {
        if (place != WindowPlace.Front) { released = false; return false; }
        if (!released) released = state.Buttons == PadButtons.None && Math.Abs((int)state.LeftX) < PadNavigator.Dead && Math.Abs((int)state.LeftY) < PadNavigator.Dead;
        return released;
    }
}

// A game left without the focus over Lotus gets it: after a short wait (windows change while a game opens), a few tries.
public sealed class FocusHandover
{
    public static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(800);
    public const int Tries = 3;
    private TimeSpan? since;
    private int done;
    public bool Step(WindowPlace place, bool gameOpen, TimeSpan now)
    {
        if (place != WindowPlace.Covered || !gameOpen) { since = null; if (place == WindowPlace.Front) done = 0; return false; }
        since ??= now;
        if (done >= Tries || now - since.Value < Wait) return false;
        since = now; done++;
        return true;
    }
}
