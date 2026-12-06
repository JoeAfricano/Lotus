using Microsoft.UI.Dispatching;
using Serilog;

namespace Lotus.App;

// Work queued on the UI thread with DispatcherQueue.TryEnqueue does not go through Application.UnhandledException:
// an exception there becomes a "stowed exception" and Windows ends Lotus at once (combase.dll fail-fast, nothing in
// the Lotus log). Every queued callback goes through here instead, so a glitch is logged with its stack and the app
// keeps running, the same rule App.UnhandledException already applies (José, 06/12/2026: crash after Início/Ferramentas).
public static class SafeDispatch
{
    public static bool TryEnqueueSafe(this DispatcherQueue queue, Action action, [System.Runtime.CompilerServices.CallerFilePath] string file = "",
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) =>
        queue.TryEnqueue(() => Run(action, file, line));

    public static bool TryEnqueueSafe(this DispatcherQueue queue, DispatcherQueuePriority priority, Action action,
        [System.Runtime.CompilerServices.CallerFilePath] string file = "", [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) =>
        queue.TryEnqueue(priority, () => Run(action, file, line));

    // async lambdas: the part after an await runs later, also on the UI thread, and is guarded too.
    public static bool TryEnqueueSafe(this DispatcherQueue queue, Func<Task> action, [System.Runtime.CompilerServices.CallerFilePath] string file = "",
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) =>
        queue.TryEnqueue(async () =>
        {
            try { await action(); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { Report(ex, file, line); }
        });

    public static void Run(Action action, string file, int line)
    {
        try { action(); }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Report(ex, file, line); }
    }

    private static void Report(Exception ex, string file, int line) =>
        Log.Error(ex, "UI callback failed at {Where}; Lotus keeps running", $"{Path.GetFileName(file)}:{line}");
}
