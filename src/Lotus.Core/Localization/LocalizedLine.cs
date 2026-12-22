namespace Lotus.Core.Localization;

/// <summary>A sentence built from the text catalog that can be built again in the new language.
/// Tool tiles keep their last result as text ("304 MB can be freed"); without this, switching language
/// left those sentences in the old one until the tool ran again.</summary>
public sealed class LocalizedLine
{
    private Func<string>? make;
    public string Set(Func<string> build) { make = build; return build(); }
    public string? Again() => make?.Invoke();
}

/// <summary>A view model that has sentences to rebuild when the player changes the language.</summary>
public interface IRefreshesLanguage { void RefreshLanguage(); }
