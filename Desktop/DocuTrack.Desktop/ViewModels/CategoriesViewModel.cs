using System.Collections.ObjectModel;
using System.Windows;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Categories;

namespace DocuTrack.Desktop.ViewModels;

public sealed class CategoriesViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private readonly bool _isSuperAdmin;
    private bool _loaded;
    private string _searchText = string.Empty;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _isBusy;

    private bool _isEditorOpen;
    private bool _isSaving;
    private string _editorTitle = "Add category";
    private string _editorName = string.Empty;
    private string _editorDescription = string.Empty;
    private string _editorErrorMessage = string.Empty;
    private int? _editingCategoryId;

    public CategoriesViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;
        _isSuperAdmin = IsSuperAdminUser(session);
        CanManage = !_isSuperAdmin && IsDepartmentAdmin(session);

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        NewCategoryCommand = new RelayCommand(OpenCreateEditor);
        CancelEditorCommand = new RelayCommand(CloseEditor);
        EditCommand = new AsyncRelayCommand<CategoryDto>(OpenEditEditorAsync);
        DeleteCommand = new AsyncRelayCommand<CategoryDto>(DeleteAsync);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsSaving);
    }

    public ObservableCollection<CategoryDto> Categories { get; } = new();

    public bool CanManage { get; }

    public bool IsReadOnly => !CanManage;

    public bool IsSuperAdmin => _isSuperAdmin;

    public string PermissionNote => _isSuperAdmin
        ? "System-wide read-only view. Category changes belong to Department Admins."
        : CanManage
            ? $"You can manage categories in {DepartmentName}."
            : $"Read-only view of {DepartmentName} categories.";

    public string DepartmentName =>
        _session.CurrentUser?.DepartmentName ?? "your department";

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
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

    public bool IsEmpty => !IsBusy && Categories.Count == 0;

    public string ResultSummary =>
        Categories.Count == 1 ? "1 category" : $"{Categories.Count} categories";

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

    public RelayCommand NewCategoryCommand { get; }

    public RelayCommand CancelEditorCommand { get; }

    public AsyncRelayCommand<CategoryDto> EditCommand { get; }

    public AsyncRelayCommand<CategoryDto> DeleteCommand { get; }

    public AsyncRelayCommand SaveCommand { get; }

    public async Task LoadAsync()
    {
        if (IsBusy)
        {
            return;
        }

        _loaded = true;
        IsBusy = true;
        ErrorMessage = string.Empty;

        try
        {
            var categories = await _api.GetCategoriesAsync(SearchText);

            Categories.Clear();
            foreach (var category in categories)
            {
                Categories.Add(category);
            }
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load categories: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(ResultSummary));
        }
    }

    public bool HasLoaded => _loaded;

    private void OpenCreateEditor()
    {
        if (!CanManage)
        {
            return;
        }

        _editingCategoryId = null;
        StatusMessage = string.Empty;
        EditorTitle = "Add category";
        EditorName = string.Empty;
        EditorDescription = string.Empty;
        EditorErrorMessage = string.Empty;
        IsEditorOpen = true;
    }

    private Task OpenEditEditorAsync(CategoryDto category)
    {
        if (!CanManage)
        {
            return Task.CompletedTask;
        }

        _editingCategoryId = category.CategoryId;
        StatusMessage = string.Empty;
        EditorTitle = "Edit category";
        EditorName = category.CategoryName;
        EditorDescription = category.Description ?? string.Empty;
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
            EditorErrorMessage = "Enter a category name.";
            return;
        }

        if (name.Length > 70)
        {
            EditorErrorMessage = "Category name cannot exceed 70 characters.";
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
            if (_editingCategoryId is int categoryId)
            {
                await _api.UpdateCategoryAsync(categoryId, new UpdateCategoryRequest
                {
                    CategoryName = name,
                    Description = description
                });

                StatusMessage = $"Category \"{name}\" was updated.";
            }
            else
            {
                await _api.CreateCategoryAsync(new CreateCategoryRequest
                {
                    CategoryName = name,
                    Description = description,
                    DepartmentId = _session.CurrentUser?.DepartmentId
                });

                StatusMessage = $"Category \"{name}\" was created and saved.";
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
            EditorErrorMessage = "Could not save the category: " + exception.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task DeleteAsync(CategoryDto category)
    {
        var confirmation = MessageBox.Show(
            $"Delete the category \"{category.CategoryName}\"? This cannot be undone.",
            "Delete category",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        ErrorMessage = string.Empty;

        try
        {
            await _api.DeleteCategoryAsync(category.CategoryId);
            StatusMessage = $"Category \"{category.CategoryName}\" was deleted.";
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not delete the category: " + exception.Message;
        }
    }

    private static bool IsSuperAdminUser(SessionService session) =>
        session.CurrentUser?.Roles.Any(role =>
            string.Equals(role.RoleName, "Super Admin", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(role.RoleScope, "System", StringComparison.OrdinalIgnoreCase)) == true;

    private static bool IsDepartmentAdmin(SessionService session) =>
        session.CurrentUser?.DepartmentId is int departmentId &&
        session.CurrentUser.Roles.Any(role =>
            string.Equals(role.RoleName, "Department Admin", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(role.RoleScope, "Department", StringComparison.OrdinalIgnoreCase) &&
            role.DepartmentId == departmentId);
}
