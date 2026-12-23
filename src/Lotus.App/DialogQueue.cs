using Microsoft.UI.Xaml.Controls;

namespace Lotus.App;

// WinUI allows one ContentDialog at a time: opening a second one throws, and the question the player should have seen is
// lost. Every dialog goes through here, so a second one waits until the first is closed.
public static class DialogQueue
{
    private static readonly SemaphoreSlim Turn = new(1, 1);

    public static async Task<ContentDialogResult> ShowQueuedAsync(this ContentDialog dialog)
    {
        await Turn.WaitAsync();
        try { return await dialog.ShowAsync(); }
        finally { Turn.Release(); }
    }
}
