using System.Collections.ObjectModel;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed class HistoryViewModel : ViewModelBase
{
    private readonly HistoryService _historyService;
    private HistoryEntry? _selectedEntry;

    public HistoryViewModel(HistoryService historyService, bool isHistoryEnabled)
    {
        _historyService = historyService;
        IsHistoryEnabled = isHistoryEnabled;
        Entries = new ObservableCollection<HistoryEntry>(_historyService.Load());

        ClearHistoryCommand = new RelayCommand(ClearHistory, () => Entries.Count > 0);
    }

    public bool IsHistoryEnabled { get; }

    public ObservableCollection<HistoryEntry> Entries { get; }

    public HistoryEntry? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value))
            {
                OnPropertyChanged(nameof(HasSelection));
            }
        }
    }

    public bool HasSelection => SelectedEntry is not null;

    public bool IsEmpty => Entries.Count == 0;

    public RelayCommand ClearHistoryCommand { get; }

    private void ClearHistory()
    {
        _historyService.Clear();
        Entries.Clear();
        SelectedEntry = null;
        OnPropertyChanged(nameof(IsEmpty));
        ClearHistoryCommand.RaiseCanExecuteChanged();
    }
}
