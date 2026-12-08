namespace Lotus.Core.Games;

// Controller input for the big-screen mode, independent of Windows: the app reads the pad (XInput) and this turns raw
// states into navigation commands (edge triggered, with hold-to-repeat on directions) and detects the View + Menu hold
// that opens Lotus during a game.
[Flags]
public enum PadButtons : ushort
{
    None = 0, DPadUp = 0x0001, DPadDown = 0x0002, DPadLeft = 0x0004, DPadRight = 0x0008, Menu = 0x0010, View = 0x0020,
    LeftThumb = 0x0040, RightThumb = 0x0080, LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000,
}
public readonly record struct PadState(bool Connected, PadButtons Buttons, short LeftX = 0, short LeftY = 0)
{
    public static readonly PadState None = new(false, PadButtons.None);
    public bool Has(PadButtons b) => (Buttons & b) == b;
}
public enum PadCommand { Up, Down, Left, Right, Accept, Back, Option, Secondary, Menu, TabLeft, TabRight }

public sealed class PadNavigator
{
    public const int Dead = 16000;                 // about half of the stick's travel
    public static readonly TimeSpan FirstRepeat = TimeSpan.FromMilliseconds(420), NextRepeat = TimeSpan.FromMilliseconds(130);
    private PadButtons previous;
    private PadCommand? held;
    private TimeSpan heldSince, lastRepeat;

    private static readonly (PadButtons Button, PadCommand Command)[] Presses =
    [
        (PadButtons.A, PadCommand.Accept), (PadButtons.B, PadCommand.Back), (PadButtons.Y, PadCommand.Option), (PadButtons.X, PadCommand.Secondary),
        (PadButtons.Menu, PadCommand.Menu), (PadButtons.LB, PadCommand.TabLeft), (PadButtons.RB, PadCommand.TabRight),
    ];

    public IReadOnlyList<PadCommand> Step(PadState state, TimeSpan now)
    {
        var list = new List<PadCommand>();
        if (!state.Connected) { previous = PadButtons.None; held = null; return list; }
        // View + Menu together is the "open Lotus" combo: never also a Menu press.
        var combo = state.Has(PadButtons.View) && state.Has(PadButtons.Menu);
        foreach (var (button, command) in Presses)
            if (state.Has(button) && (previous & button) == 0 && !(combo && button == PadButtons.Menu)) list.Add(command);
        previous = state.Buttons;

        var direction = Direction(state);
        if (direction is null) held = null;
        else if (held != direction) { held = direction; heldSince = lastRepeat = now; list.Add(direction.Value); }
        else if (now - heldSince >= FirstRepeat && now - lastRepeat >= NextRepeat) { lastRepeat = now; list.Add(direction.Value); }
        return list;
    }

    private static PadCommand? Direction(PadState s)
    {
        if (s.Has(PadButtons.DPadUp)) return PadCommand.Up;
        if (s.Has(PadButtons.DPadDown)) return PadCommand.Down;
        if (s.Has(PadButtons.DPadLeft)) return PadCommand.Left;
        if (s.Has(PadButtons.DPadRight)) return PadCommand.Right;
        int x = s.LeftX, y = s.LeftY;
        if (Math.Abs(x) < Dead && Math.Abs(y) < Dead) return null;
        if (Math.Abs(x) >= Math.Abs(y)) return x > 0 ? PadCommand.Right : PadCommand.Left;
        return y > 0 ? PadCommand.Up : PadCommand.Down; // XInput: up is positive
    }
}

// True once when View + Menu stay pressed together for `hold`; fires again only after they are released.
public sealed class ComboHold(TimeSpan hold)
{
    private TimeSpan? since;
    private bool fired;
    public bool Step(PadState state, TimeSpan now)
    {
        var down = state.Connected && state.Has(PadButtons.View) && state.Has(PadButtons.Menu);
        if (!down) { since = null; fired = false; return false; }
        since ??= now;
        if (fired || now - since.Value < hold) return false;
        fired = true;
        return true;
    }
}
