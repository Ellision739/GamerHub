using System.IO;
using System.Text.Json;

namespace GamerHub.UI.Services;

public record TierBand(string Key, string Name, string Color);
public record ExtraGame(Guid Id, string Title, string? CoverPath);

public sealed record TierList
{
    public override string ToString() => Name;
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public Dictionary<Guid, string> Ranks { get; set; } = [];
    // The original letters are also the stable IDs in pre-editor lists.
    public List<TierBand> Bands { get; set; } =
    [
        new("S", "S", "#FF868E"), new("A", "A", "#FFB576"), new("B", "B", "#F8D56A"),
        new("C", "C", "#84DAB4"), new("D", "D", "#85BDF9"), new("F", "F", "#BD9AF8")
    ];
    public List<ExtraGame> Extras { get; set; } = [];

    public TierList WithoutBand(string key) => this with
    {
        Bands = Bands.Where(b => b.Key != key).ToList(),
        Ranks = Ranks.Where(r => r.Value != key).ToDictionary()
    };
}

public sealed class TierStore(string root)
{
    private readonly string _file = Path.Combine(root, "tiers.json");

    public List<TierList> Read() => File.Exists(_file)
        ? JsonSerializer.Deserialize<List<TierList>>(File.ReadAllText(_file)) ?? [] : [];

    public void Save(List<TierList> lists)
    {
        File.WriteAllText(_file + ".tmp", JsonSerializer.Serialize(lists));
        File.Move(_file + ".tmp", _file, true);
    }
}
