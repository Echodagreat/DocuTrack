using System.Collections.ObjectModel;
using System.Windows;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Departments;

namespace DocuTrack.Desktop.ViewModels;

public sealed class DepartmentsViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private string _searchText = string.Empty;
    private string _selectedStatus = "All";
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private string _editorErrorMessage = string.Empty;
    private bool _isBusy;
    private bool _isEditorOpen;
    private bool _isSaving;
    private string _editorTitle = "New department";
    private string _editorName = string.Empty;
    private string _editorDescription = string.Empty;
    private int? _editingDepartmentId;

    public DepartmentsViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;

        StatusOptions.Add("All");
        StatusOptions.Add("Active");
        StatusOptions.Add("Inactive");

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        NewDepartmentCommand = new RelayCommand(OpenCreateEditor);
        CancelEditorCommand = new RelayCommand(CloseEditor);
        EditCommand = new AsyncRelayCommand<DepartmentDto>(OpenEditEditorAsync);
        ToggleStatusCommand = new AsyncRelayCommand<DepartmentDto>(ToggleStatusAsync);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsSaving);
    }

    public ObservableCollection<DepartmentDto> Departments { get; } = new();

    public ObservableCollection<string> StatusOptions { get; } = new();

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string SelectedStatus
    {
        get => _selectedStatus;
        set
        {
            if (SetProperty(ref _selectedStatus, value))
            {
                _ = LoadAsync();
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public bool IsEmpty => !IsBusy && Departments.Count == 0;

    public string ResultSummary =>
        Departments.Count == 1 ? "1 department" : $"{Departments.Count} departments";

    public bool IsEditorOpen
    {
        get => _isEditorOpen;
        private set => SetProperty(ref _isEditorOpen, value);
    }

    public bool IsSaving
    {
        get => _isSaving;
        private set => SetProperty(ref _isSaving, value);
    }

    public string EditorTitle
    {
        get => _editorTitle;
        private set => SetProperty(ref _editorTitle, value);
    }

    public string EditorName
    {
        get => _editorName;
        set => SetProperty(ref _editorName, value);
    }

    public string EditorDescription
    {
        get => _editorDescription;
        set => SetProperty(ref _editorDescription, value);
    }

    public string EditorErrorMessage
    {
        get => _editorErrorMessage;
        private set
        {
            if (SetProperty(ref _editorErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasEditorError));
            }
        }
    }

    public bool HasEditorError => !string.IsNullOrWhiteSpace(EditorErrorMessage);

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand NewDepartmentCommand { get; }

    public RelayCommand CancelEditorCommand { get; }

    public AsyncRelayCommand<DepartmentDto> EditCommand { get; }

    public AsyncRelayCommand<DepartmentDto> ToggleStatusCommand { get; }

    public AsyncRelayCommand SaveCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var status = SelectedStatus == "All" ? null : SelectedStatus;
            var departments = await _api.GetDepartmentsAsync(SearchText, status);

            Departments.Clear();
            foreach (var department in departments)
            {
                Departments.Add(department);
            }
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load departments: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(ResultSummary));
        }
    }

    private void OpenCreateEditor()
    {
        _editingDepartmentId = null;
        StatusMessage = string.Empty;
        EditorTitle = "New department";
        EditorName = string.Empty;
        EditorDescription = string.Empty;
        EditorErrorMessage = string.Empty;
        IsEditorOpen = true;
    }

    private Task OpenEditEditorAsync(DepartmentDto department)
    {
        _editingDepartmentId = department.DepartmentId;
        StatusMessage = string.Empty;
        EditorTitle = "Edit department";
        EditorName = department.DepartmentName;
        EditorDescription = department.Description ?? string.Empty;
        EditorErrorMessage = string.Empty;
        IsEditorOpen = true;
        return Task.CompletedTask;
    }

    private void CloseEditor()
    {
        IsEditorOpen = false;
        EditorErrorMessage = string.Empty;
    }

    private async Task SaveAsync()
    {
        EditorErrorMessage = string.Empty;

        var name = EditorName.Trim();
        if (name.Length == 0)
        {
            EditorErrorMessage = "Enter a department name.";
            return;
        }

        if (name.Length > 70)
        {
            EditorErrorMessage = "Department name cannot exceed 70 characters.";
            return;
        }

        var description = string.IsNullOrWhiteSpace(EditorDescription)
            ? null
            : EditorDescription.Trim();

        if (description is { Length: > 255 })
        {
            EditorErrorMessage = "Description cannot exceed 255 characters.";
            return;
        }

        IsSaving = true;

        try
        {
            if (_editingDepartmentId is int departmentId)
            {
                await _api.UpdateDepartmentAsync(departmentId, name, description);
                StatusMessage = $"Department \"{name}\" was updated.";
            }
            else
            {
                await _api.CreateDepartmentAsync(name, description);
                StatusMessage = $"Department \"{name}\" was created and saved.";
            }

            CloseEditor();
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            EditorErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            EditorErrorMessage = "Could not save the department: " + exception.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task ToggleStatusAsync(DepartmentDto department)
    {
        var newStatus = department.DepartmentStatus == "Active" ? "Inactive" : "Active";
        var action = newStatus == "Active" ? "activate" : "deactivate";

        var confirmation = MessageBox.Show(
            $"Are you sure you want to {action} \"{department.DepartmentName}\"?",
            "Change department status",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        ErrorMessage = string.Empty;

        try
        {
            await _api.ChangeDepartmentStatusAsync(department.DepartmentId, newStatus);
            StatusMessage = $"Department \"{department.DepartmentName}\" was set to {newStatus}.";
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not change the department status: " + exception.Message;
        }
    }
}
