using System.Text.Json;
using System.Text.Json.Serialization;
using Lotus.Core.Games;

namespace Lotus.Infrastructure.Games;

// %LOCALAPPDATA%\Lotus\player.json — favorites and notes. Written atomically (temp file + replace); the previous
// version stays as player.json.bak and answers when the file is damaged.
public sealed class JsonPlayerJournalStore(string? path = null) : IPlayerJournalStore
{
    private readonly string file = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "player.json");

    public PlayerJournalData Load()
    {
        try { if (Read(file) is { } data) return data; }
        catch (JsonException) { SetAside.Damaged(file); }
        try { return Read(file + ".bak") ?? PlayerJournalData.Empty; }
        catch (JsonException) { return PlayerJournalData.Empty; }
    }
    private static PlayerJournalData? Read(string path)
    {
        if (!File.Exists(path)) return null;
        var dto = JsonSerializer.Deserialize(File.ReadAllText(path), PlayerJson.Default.PlayerDto);
        return dto is null ? null : new([.. dto.Favorites ?? []], new(dto.Notes ?? []));
    }

    public void Save(PlayerJournalData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(new PlayerDto([.. data.Favorites.Order()], data.Notes), PlayerJson.Default.PlayerDto));
        if (File.Exists(file)) File.Replace(tmp, file, file + ".bak");
        else File.Move(tmp, file);
    }
}

public sealed record PlayerDto(List<string>? Favorites, Dictionary<string, string>? Notes);
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(PlayerDto))]
internal sealed partial class PlayerJson : JsonSerializerContext { }
