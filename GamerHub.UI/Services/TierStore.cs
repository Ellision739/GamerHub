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
    public string? CoverPath { get; set; }
    // Null keeps older lists linked to the entire library.
    public HashSet<Guid>? LibraryIds { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TierSheet? Sheet { get; set; }
    public bool ShowTitles { get; set; } = true;
    public string Shape { get; set; } = "2:3";
    [System.Text.Json.Serialization.JsonIgnore]
    public int CardHeight => Shape switch { "1:1" => 76, "16:9" => 43, _ => 114 };
    public Dictionary<Guid, string> Ranks { get; set; } = [];
    // The original letters are also the stable IDs in pre-editor lists.
    public List<TierBand> Bands { get; set; } =
    [
        new("S", "S", "#FF868E"), new("A", "A", "#FFB576"), new("B", "B", "#F8D56A"),
        new("C", "C", "#84DAB4"), new("D", "D", "#85BDF9"), new("F", "F", "#BD9AF8")
    ];
    public List<ExtraGame> Extras { get; set; } = [];
    public List<Guid> Order { get; set; } = [];

    public TierList Place(Guid id, string key, IReadOnlyList<Guid> row, int slot)
    {
        if (key != "-" && !Bands.Any(b => b.Key == key)) return this;
        var ranks = new Dictionary<Guid, string>(Ranks);
        if (key == "-") ranks.Remove(id);
        else ranks[id] = key;

        var target = row.ToList();
        var index = target.IndexOf(id);
        if (index >= 0)
        {
            target.RemoveAt(index);
            if (index < slot) slot--;
        }
        target.Insert(Math.Clamp(slot, 0, target.Count), id);
        var moved = target.ToHashSet();
        return this with { Ranks = ranks, Order = [.. Order.Where(g => !moved.Contains(g)), .. target] };
    }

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
