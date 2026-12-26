using System.Collections.ObjectModel;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed class HistoryViewModel : ViewModelBase
{
    private readonly HistoryService _historyService;
    private readonly List<HistoryEntry> _allEntries;
    private HistoryEntry? _selectedEntry;
    private string _searchQuery = string.Empty;
    private string _selectedModeFilter = "Tous les modes";
    private string _copyButtonLabel = "Copier";

    public HistoryViewModel(HistoryService historyService, bool isHistoryEnabled)
    {
        _historyService = historyService;
        IsHistoryEnabled = isHistoryEnabled;
        _allEntries = _historyService.Load();
        Entries = new ObservableCollection<HistoryEntry>(_allEntries);

        ModeFilterOptions = ["Tous les modes", "Corriger", "Reformuler", "Professionnel"];

        ClearHistoryCommand = new RelayCommand(ClearHistory, () => _allEntries.Count > 0);
        DeleteSelectedCommand = new RelayCommand(DeleteSelected, () => SelectedEntry is not null);

        if (Entries.Count > 0)
        {
            _selectedEntry = Entries[0];
        }
    }

    public bool IsHistoryEnabled { get; }

    public IReadOnlyList<string> ModeFilterOptions { get; }

    public ObservableCollection<HistoryEntry> Entries { get; }

    public HistoryEntry? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value))
            {
                CopyButtonLabel = "Copier";
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(DetailTitle));
                OnPropertyChanged(nameof(DetailMeta));
                OnPropertyChanged(nameof(DetailCounts));
                DeleteSelectedCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                ApplyFilter();
            }
        }
    }

    public string SelectedModeFilter
    {
        get => _selectedModeFilter;
        set
        {
            if (SetProperty(ref _selectedModeFilter, value))
            {
                ApplyFilter();
            }
        }
    }

    public string CopyButtonLabel
    {
        get => _copyButtonLabel;
        set => SetProperty(ref _copyButtonLabel, value);
    }

    public bool HasSelection => SelectedEntry is not null;

    public bool IsEmpty => Entries.Count == 0;

    public string DetailTitle => SelectedEntry is null
        ? "Détail de la correction"
        : $"Détail de la correction — {SelectedEntry.Mode.ToDisplayName()}";

    public string DetailMeta => SelectedEntry is null
        ? string.Empty
        : $"{SelectedEntry.Timestamp:dd/MM/yyyy HH:mm} • Durée : {SelectedEntry.DurationSeconds:F2} s";

    public string DetailCounts
    {
        get
        {
            if (SelectedEntry is null)
            {
                return string.Empty;
            }

            int origWords = CountWords(SelectedEntry.OriginalText);
            int corrWords = CountWords(SelectedEntry.CorrectedText);
            int corrChars = SelectedEntry.CorrectedText.Length;
            return $"{origWords} mots → {corrWords} mots • {corrChars} caractères";
        }
    }

    public RelayCommand ClearHistoryCommand { get; }
    public RelayCommand DeleteSelectedCommand { get; }

    private void ApplyFilter()
    {
        string query = _searchQuery.Trim();
        var previousId = _selectedEntry?.Id;

        Entries.Clear();
        foreach (var entry in _allEntries)
        {
            bool matchesMode = _selectedModeFilter == "Tous les modes" ||
                               string.Equals(entry.Mode.ToDisplayName(), _selectedModeFilter, StringComparison.OrdinalIgnoreCase);

            bool matchesQuery = string.IsNullOrEmpty(query) ||
                                entry.OriginalText.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                                entry.CorrectedText.Contains(query, StringComparison.OrdinalIgnoreCase);

            if (matchesMode && matchesQuery)
            {
                Entries.Add(entry);
            }
        }

        SelectedEntry = previousId.HasValue
            ? Entries.FirstOrDefault(e => e.Id == previousId.Value) ?? Entries.FirstOrDefault()
            : Entries.FirstOrDefault();

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void DeleteSelected()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        var toDelete = SelectedEntry;
        _historyService.Delete(toDelete.Id);
        _allEntries.RemoveAll(e => e.Id == toDelete.Id);
        ApplyFilter();
        ClearHistoryCommand.RaiseCanExecuteChanged();
    }

    private void ClearHistory()
    {
        _historyService.Clear();
        _allEntries.Clear();
        Entries.Clear();
        SelectedEntry = null;
        OnPropertyChanged(nameof(IsEmpty));
        ClearHistoryCommand.RaiseCanExecuteChanged();
    }

    private static int CountWords(string text) =>
        string.IsNullOrWhiteSpace(text)
            ? 0
            : text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Length;
}
