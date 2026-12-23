namespace Lotus.Infrastructure;

// A data file that cannot be read any more is moved to "<file>.damaged" instead of being overwritten, so what was in it
// can still be looked at. Only the newest damaged copy is kept.
internal static class SetAside
{
    public static void Damaged(string path)
    {
        try { File.Move(path, path + ".damaged", overwrite: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
