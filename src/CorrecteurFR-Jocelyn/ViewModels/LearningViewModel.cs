using System.Collections.ObjectModel;
using CorrecteurFRJocelyn.Models;
using CorrecteurFRJocelyn.Services;

namespace CorrecteurFRJocelyn.ViewModels;

public sealed record ModeFilterOption(CorrectionMode? Mode, string Label)
{
    public override string ToString() => Label;
}

public sealed class LearningViewModel : ViewModelBase
{
    private readonly LearningDatabaseService _learningService;
    private readonly Func<string, bool> _confirmDelete;

    private ModeFilterOption _selectedFilter;
    private string _searchText = string.Empty;
    private LearningExample? _selectedExample;
    private CorrectionMode _editMode;
    private string _editOriginalText = string.Empty;
    private string _editValidatedText = string.Empty;
    private string _statusMessage = string.Empty;

    public LearningViewModel(
        LearningDatabaseService learningService,
        Func<string, bool> confirmDelete)
    {
        _learningService = learningService;
        _confirmDelete = confirmDelete;

        FilterOptions =
        [
            new ModeFilterOption(null, "Tous les modes"),
            new ModeFilterOption(CorrectionMode.Corriger, "Corriger"),
            new ModeFilterOption(CorrectionMode.Reformuler, "Reformuler"),
            new ModeFilterOption(CorrectionMode.Professionnel, "Professionnel")
        ];
        _selectedFilter = FilterOptions[0];

        EditModes = Enum.GetValues<CorrectionMode>();
        Examples = new ObservableCollection<LearningExample>();

        SaveEditCommand = new RelayCommand(SaveEdit, CanSaveEdit);
        DeleteCommand = new RelayCommand(DeleteSelected, () => SelectedExample is not null);
        RefreshCommand = new RelayCommand(RefreshList);

        RefreshList();
    }

    public IReadOnlyList<ModeFilterOption> FilterOptions { get; }
    public Array EditModes { get; }
    public ObservableCollection<LearningExample> Examples { get; }

    public ModeFilterOption SelectedFilter
    {
        get => _selectedFilter;
        set
        {
            if (SetProperty(ref _selectedFilter, value))
            {
                RefreshList();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                RefreshList();
            }
        }
    }

    public LearningExample? SelectedExample
    {
        get => _selectedExample;
        set
        {
            if (SetProperty(ref _selectedExample, value))
            {
                if (value is not null)
                {
                    _editMode = value.Mode;
                    _editOriginalText = value.OriginalText;
                    _editValidatedText = value.ValidatedText;
                }
                else
                {
                    _editMode = CorrectionMode.Corriger;
                    _editOriginalText = string.Empty;
                    _editValidatedText = string.Empty;
                }

                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(EditMode));
                OnPropertyChanged(nameof(EditOriginalText));
                OnPropertyChanged(nameof(EditValidatedText));
                SaveEditCommand.RaiseCanExecuteChanged();
                DeleteCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelection => SelectedExample is not null;

    public bool IsEmpty => Examples.Count == 0;

    public string CountSummary
    {
        get
        {
            int total = _learningService.GetCount();
            string label = total <= 1 ? "exemple mémorisé" : "exemples mémorisés";
            return $"{total} {label} (SQLite local)";
        }
    }

    public CorrectionMode EditMode
    {
        get => _editMode;
        set
        {
            if (SetProperty(ref _editMode, value))
            {
                SaveEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EditOriginalText
    {
        get => _editOriginalText;
        set
        {
            if (SetProperty(ref _editOriginalText, value))
            {
                SaveEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string EditValidatedText
    {
        get => _editValidatedText;
        set
        {
            if (SetProperty(ref _editValidatedText, value))
            {
                SaveEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public RelayCommand SaveEditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand RefreshCommand { get; }

    public void RefreshList()
    {
        long? previousId = SelectedExample?.Id;
        var items = _learningService.GetAll(SelectedFilter?.Mode, SearchText);

        Examples.Clear();
        foreach (var item in items)
        {
            Examples.Add(item);
        }

        SelectedExample = previousId.HasValue
            ? Examples.FirstOrDefault(e => e.Id == previousId.Value)
            : Examples.FirstOrDefault();

        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CountSummary));
    }

    private bool CanSaveEdit() =>
        SelectedExample is not null &&
        !string.IsNullOrWhiteSpace(EditOriginalText) &&
        !string.IsNullOrWhiteSpace(EditValidatedText);

    private void SaveEdit()
    {
        if (SelectedExample is null)
        {
            return;
        }

        bool updated = _learningService.Update(SelectedExample.Id, EditMode, EditOriginalText, EditValidatedText);
        if (updated)
        {
            StatusMessage = "Exemple mis à jour avec succès.";
            RefreshList();
        }
    }

    private void DeleteSelected()
    {
        if (SelectedExample is null)
        {
            return;
        }

        bool confirmed = _confirmDelete("Voulez-vous vraiment supprimer cet exemple mémorisé ?");
        if (!confirmed)
        {
            return;
        }

        bool deleted = _learningService.Delete(SelectedExample.Id);
        if (deleted)
        {
            StatusMessage = "Exemple supprimé.";
            SelectedExample = null;
            RefreshList();
        }
    }
}
