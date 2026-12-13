using System.IO;
using System.Text.Json;

namespace GamerHub.UI.Services;

public sealed class TierList
{
    public override string ToString() => Name;
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public Dictionary<Guid, string> Ranks { get; set; } = [];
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
