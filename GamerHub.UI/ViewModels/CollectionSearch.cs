using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

// Allow "Baldurs Gate", "Half Life" and a query typed with the wrong keyboard layout.
internal sealed class CollectionSearch
{
    private readonly string _query;
    private readonly string[] _terms;
    private readonly string[] _alternate;

    public CollectionSearch(string query)
    {
        _query = query.Trim().ToLowerInvariant();
        _terms = Terms(_query);
        const string en = "qwertyuiop[]asdfghjkl;'zxcvbnm,.";
        const string ru = "йцукенгшщзхъфывапролджэячсмитьбю";
        var (from, to) = _query.Any(ru.Contains) ? (ru, en) : (en, ru);
        var swapped = new string(_query.Select(c =>
        {
            var index = from.IndexOf(c);
            return index < 0 ? c : to[index];
        }).ToArray());
        _alternate = swapped == _query ? [] : Terms(swapped);
    }

    private static string[] Terms(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
        .Select(Fold).Where(t => t.Length != 0).ToArray();

    private static string Fold(string text) =>
        new string(text.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant().Replace('ё', 'е');

    public bool Matches(string text)
    {
        if (text.Contains(_query, StringComparison.OrdinalIgnoreCase)) return true;
        var folded = Fold(text);
        return (_terms.Length > 0 && _terms.All(folded.Contains)) ||
               (_alternate.Length > 0 && _alternate.All(folded.Contains));
    }
}

public partial class MainViewModel
{
    public bool HasLibraryFilters => !string.IsNullOrWhiteSpace(Query) || Filter != T("Все игры", "All games")
        || _selectedStatuses.Count != 0 || GenreFilter != T("Все жанры", "All genres");

    public string LibrarySummary => HasLibraryFilters
        ? T("Найдено", "Matches") + $"  {Library.Count()} / {Games.Length}" : CollectionLabel;

    [RelayCommand]
    private void ClearLibraryFilters()
    {
        if (_selectedStatuses.Count != 0) ToggleStatus(null);
        Query = "";
        Filter = T("Все игры", "All games");
        GenreFilter = T("Все жанры", "All genres");
    }

    private void RefreshFilters()
    {
        OnPropertyChanged(nameof(Library));
        OnPropertyChanged(nameof(LibrarySummary));
        OnPropertyChanged(nameof(HasLibraryFilters));
    }
}
