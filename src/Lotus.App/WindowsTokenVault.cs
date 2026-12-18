namespace Lotus.App;

// Sign-ins kept in the Windows Credential Locker (per user, encrypted by Windows): Google Drive, and the login Lotus
// created for Sunshine ("Jogar na TV").
public sealed class WindowsTokenVault(string resource = "Lotus.GoogleDrive") : Lotus.Infrastructure.Backup.ITokenVault
{
    private readonly string Resource = resource;
    private static readonly Windows.Security.Credentials.PasswordVault Vault = new();
    public string? Read()
    {
        try { var c = Vault.FindAllByResource(Resource).FirstOrDefault(); if (c is null) return null; c.RetrievePassword(); return c.UserName + "\n" + c.Password; }
        catch (Exception) { return null; } // nothing stored yet throws
    }
    public void Write(string value)
    {
        Clear();
        var parts = value.Split('\n', 2);
        Vault.Add(new Windows.Security.Credentials.PasswordCredential(Resource, parts[0], parts.Length > 1 ? parts[1] : ""));
    }
    public void Clear()
    {
        try { foreach (var c in Vault.FindAllByResource(Resource)) Vault.Remove(c); } catch (Exception) { }
    }
}
