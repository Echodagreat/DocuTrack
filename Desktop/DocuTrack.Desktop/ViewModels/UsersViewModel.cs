using System.Collections.ObjectModel;
using System.Windows;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Users;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// A department option shown in the user editor. The null id represents a
/// system-scoped account and is offered only to a Super Admin.
/// </summary>
public sealed class DepartmentChoice
{
    public DepartmentChoice(int? departmentId, string displayName)
    {
        DepartmentId = departmentId;
        DisplayName = displayName;
    }

    public int? DepartmentId { get; }

    public string DisplayName { get; }

    public override string ToString() => DisplayName;
}

/// <summary>
/// One role checkbox in the user editor.
/// </summary>
public sealed class SelectableRole : ObservableObject
{
    private bool _isSelected;

    public SelectableRole(AssignableRoleDto role, bool isSelected = false)
    {
        RoleId = role.RoleId;
        RoleName = role.RoleName;
        RoleScope = role.RoleScope;
        Description = role.Description;
        _isSelected = isSelected;
    }

    public int RoleId { get; }

    public string RoleName { get; }

    public string RoleScope { get; }

    public string? Description { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public sealed class UsersViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private readonly bool _isSuperAdmin;
    private bool _initialized;
    private string _searchText = string.Empty;
    private string _selectedRoleFilter = "All roles";
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private bool _isBusy;

    private bool _isEditorOpen;
    private bool _isSaving;
    private bool _isEditing;
    private bool _suppressRoleRebuild;
    private string _editorTitle = "Add user";
    private string _editorName = string.Empty;
    private string _editorEmail = string.Empty;
    private string _editorPassword = string.Empty;
    private string _editorErrorMessage = string.Empty;
    private DepartmentChoice? _selectedDepartment;
    private int? _editingUserId;

    private bool _isResetOpen;
    private bool _isResetting;
    private string _resetUserName = string.Empty;
    private string _resetPasswordValue = string.Empty;
    private string _resetErrorMessage = string.Empty;
    private int? _resetUserId;

    public UsersViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;
        _isSuperAdmin = IsSuperAdminUser(session);

        RoleFilterOptions.Add("All roles");

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        NewUserCommand = new RelayCommand(OpenCreateEditor);
        CancelEditorCommand = new RelayCommand(CloseEditor);
        EditCommand = new AsyncRelayCommand<UserDto>(OpenEditEditorAsync);
        ToggleStatusCommand = new AsyncRelayCommand<UserDto>(ToggleStatusAsync);
        SaveCommand = new AsyncRelayCommand(SaveAsync, () => !IsSaving);
        OpenResetCommand = new RelayCommand<UserDto>(OpenReset);
        CancelResetCommand = new RelayCommand(CloseReset);
        ResetPasswordCommand = new AsyncRelayCommand(ResetPasswordAsync, () => !IsResetting);
    }

    public ObservableCollection<UserDto> Users { get; } = new();

    public ObservableCollection<AssignableRoleDto> AssignableRoles { get; } = new();

    public ObservableCollection<string> RoleFilterOptions { get; } = new();

    public ObservableCollection<DepartmentChoice> DepartmentChoices { get; } = new();

    public ObservableCollection<SelectableRole> EditorRoles { get; } = new();

    public bool IsSuperAdmin => _isSuperAdmin;

    public string ScopeNote => _isSuperAdmin
        ? "System-wide accounts. Department roles are scoped to the selected department."
        : "Accounts in your department only.";

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string SelectedRoleFilter
    {
        get => _selectedRoleFilter;
        set
        {
            if (SetProperty(ref _selectedRoleFilter, value))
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

    public bool IsEmpty => !IsBusy && Users.Count == 0;

    public string ResultSummary =>
        Users.Count == 1 ? "1 account" : $"{Users.Count} accounts";

    public bool IsEditorOpen
    {
        get => _isEditorOpen;
        private set => SetProperty(ref _isEditorOpen, value);
    }

    public bool IsEditing
    {
        get => _isEditing;
        private set
        {
            if (SetProperty(ref _isEditing, value))
            {
                OnPropertyChanged(nameof(IsPasswordFieldVisible));
                OnPropertyChanged(nameof(EditorSubtitle));
                OnPropertyChanged(nameof(SaveButtonText));
            }
        }
    }

    public bool IsPasswordFieldVisible => !IsEditing;

    public string SaveButtonText => IsEditing ? "Save changes" : "Add user";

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

    public string EditorSubtitle => IsEditing
        ? "Update the account details and department roles. Changes are audited."
        : "Create an office account, choose its department and roles. Changes are audited.";

    public string EditorName
    {
        get => _editorName;
        set => SetProperty(ref _editorName, value);
    }

    public string EditorEmail
    {
        get => _editorEmail;
        set => SetProperty(ref _editorEmail, value);
    }

    public string EditorPassword
    {
        get => _editorPassword;
        set => SetProperty(ref _editorPassword, value);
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

    public DepartmentChoice? SelectedDepartment
    {
        get => _selectedDepartment;
        set
        {
            if (SetProperty(ref _selectedDepartment, value) && !_suppressRoleRebuild)
            {
                RebuildEditorRoles();
            }
        }
    }

    public bool IsResetOpen
    {
        get => _isResetOpen;
        private set => SetProperty(ref _isResetOpen, value);
    }

    public bool IsResetting
    {
        get => _isResetting;
        private set => SetProperty(ref _isResetting, value);
    }

    public string ResetUserName
    {
        get => _resetUserName;
        private set => SetProperty(ref _resetUserName, value);
    }

    public string ResetPasswordValue
    {
        get => _resetPasswordValue;
        set => SetProperty(ref _resetPasswordValue, value);
    }

    public string ResetErrorMessage
    {
        get => _resetErrorMessage;
        private set
        {
            if (SetProperty(ref _resetErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasResetError));
            }
        }
    }

    public bool HasResetError => !string.IsNullOrWhiteSpace(ResetErrorMessage);

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand NewUserCommand { get; }

    public RelayCommand CancelEditorCommand { get; }

    public AsyncRelayCommand<UserDto> EditCommand { get; }

    public AsyncRelayCommand<UserDto> ToggleStatusCommand { get; }

    public AsyncRelayCommand SaveCommand { get; }

    public RelayCommand<UserDto> OpenResetCommand { get; }

    public RelayCommand CancelResetCommand { get; }

    public AsyncRelayCommand ResetPasswordCommand { get; }

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ErrorMessage = string.Empty;

        try
        {
            var roles = await _api.GetAssignableRolesAsync();
            var departments = await _api.GetAssignableDepartmentsAsync();

            AssignableRoles.Clear();
            RoleFilterOptions.Clear();
            RoleFilterOptions.Add("All roles");
            foreach (var role in roles)
            {
                AssignableRoles.Add(role);
                RoleFilterOptions.Add(role.RoleName);
            }

            DepartmentChoices.Clear();
            if (_isSuperAdmin)
            {
                DepartmentChoices.Add(new DepartmentChoice(null, "No department (system governance)"));
            }

            foreach (var department in departments)
            {
                DepartmentChoices.Add(new DepartmentChoice(
                    department.DepartmentId,
                    department.DepartmentName));
            }

            SelectedRoleFilter = "All roles";
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
            return;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load user options: " + exception.Message;
            return;
        }

        await LoadAsync();
    }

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
            var role = SelectedRoleFilter == "All roles" ? null : SelectedRoleFilter;
            var users = await _api.GetUsersAsync(SearchText, role);

            Users.Clear();
            foreach (var user in users)
            {
                Users.Add(user);
            }
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load user accounts: " + exception.Message;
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
        _editingUserId = null;
        StatusMessage = string.Empty;
        EditorTitle = "Add user";
        IsEditing = false;
        EditorName = string.Empty;
        EditorEmail = string.Empty;
        EditorPassword = string.Empty;
        EditorErrorMessage = string.Empty;

        _suppressRoleRebuild = true;
        SelectedDepartment = DepartmentChoices.FirstOrDefault(choice => choice.DepartmentId is not null)
            ?? DepartmentChoices.FirstOrDefault();
        _suppressRoleRebuild = false;

        // A new account must start with no roles selected. Reusing the current
        // editor selection could silently copy another account's permissions.
        RebuildEditorRoles(Array.Empty<int>());
        IsEditorOpen = true;
    }

    private Task OpenEditEditorAsync(UserDto user)
    {
        _editingUserId = user.UserId;
        StatusMessage = string.Empty;
        EditorTitle = "Edit user";
        IsEditing = true;
        EditorName = user.FullName;
        EditorEmail = user.Email;
        EditorPassword = string.Empty;
        EditorErrorMessage = string.Empty;

        _suppressRoleRebuild = true;
        SelectedDepartment = DepartmentChoices.FirstOrDefault(choice =>
            choice.DepartmentId == user.DepartmentId);
        _suppressRoleRebuild = false;

        RebuildEditorRoles(user.Roles.Select(role => role.RoleId));
        IsEditorOpen = true;
        return Task.CompletedTask;
    }

    private void CloseEditor()
    {
        IsEditorOpen = false;
        EditorErrorMessage = string.Empty;
        EditorPassword = string.Empty;
    }

    private void RebuildEditorRoles(IEnumerable<int>? selectedRoleIds = null)
    {
        var selected = selectedRoleIds?.ToHashSet()
            ?? EditorRoles.Where(role => role.IsSelected).Select(role => role.RoleId).ToHashSet();

        var scope = SelectedDepartment?.DepartmentId is null ? "System" : "Department";

        EditorRoles.Clear();
        foreach (var role in AssignableRoles
                     .Where(role => string.Equals(role.RoleScope, scope, StringComparison.Ordinal))
                     .OrderBy(role => role.RoleName))
        {
            EditorRoles.Add(new SelectableRole(role, selected.Contains(role.RoleId)));
        }
    }

    private async Task SaveAsync()
    {
        EditorErrorMessage = string.Empty;

        var name = EditorName.Trim();
        if (name.Length == 0)
        {
            EditorErrorMessage = "Enter the account's full name.";
            return;
        }

        var email = EditorEmail.Trim();
        if (email.Length == 0 || !email.Contains('@'))
        {
            EditorErrorMessage = "Enter a valid email address.";
            return;
        }

        var roleIds = EditorRoles.Where(role => role.IsSelected).Select(role => role.RoleId).ToList();
        if (roleIds.Count == 0)
        {
            EditorErrorMessage = "Select at least one role.";
            return;
        }

        var departmentId = SelectedDepartment?.DepartmentId;

        IsSaving = true;

        try
        {
            if (_editingUserId is int userId)
            {
                await _api.UpdateUserAsync(userId, new UpdateUserRequest
                {
                    FullName = name,
                    Email = email,
                    DepartmentId = departmentId,
                    RoleIds = roleIds
                });

                StatusMessage = $"Account \"{name}\" was updated.";
            }
            else
            {
                if (EditorPassword.Length < 12)
                {
                    EditorErrorMessage =
                        "The initial password must be at least 12 characters with uppercase, lowercase, numeric, and special characters.";
                    return;
                }

                await _api.CreateUserAsync(new CreateUserRequest
                {
                    FullName = name,
                    Email = email,
                    DepartmentId = departmentId,
                    RoleIds = roleIds,
                    InitialPassword = EditorPassword
                });

                StatusMessage = $"Account \"{name}\" was created and saved.";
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
            EditorErrorMessage = "Could not save the account: " + exception.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    private async Task ToggleStatusAsync(UserDto user)
    {
        var newStatus = string.Equals(user.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase)
            ? "Inactive"
            : "Active";
        var action = newStatus == "Active" ? "reactivate" : "deactivate";

        var confirmation = MessageBox.Show(
            $"Are you sure you want to {action} \"{user.FullName}\"?",
            "Change account status",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        ErrorMessage = string.Empty;

        try
        {
            await _api.ChangeUserStatusAsync(user.UserId, newStatus);
            StatusMessage = $"Account \"{user.FullName}\" was set to {newStatus}.";
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not change the account status: " + exception.Message;
        }
    }

    private void OpenReset(UserDto user)
    {
        _resetUserId = user.UserId;
        ResetUserName = user.FullName;
        ResetPasswordValue = string.Empty;
        ResetErrorMessage = string.Empty;
        IsResetOpen = true;
    }

    private void CloseReset()
    {
        IsResetOpen = false;
        ResetPasswordValue = string.Empty;
        ResetErrorMessage = string.Empty;
    }

    private async Task ResetPasswordAsync()
    {
        ResetErrorMessage = string.Empty;

        if (_resetUserId is not int userId)
        {
            return;
        }

        if (ResetPasswordValue.Length < 12)
        {
            ResetErrorMessage =
                "The new password must be at least 12 characters with uppercase, lowercase, numeric, and special characters.";
            return;
        }

        IsResetting = true;

        try
        {
            await _api.ResetUserPasswordAsync(userId, ResetPasswordValue);
            StatusMessage = $"The password for \"{ResetUserName}\" was reset. Existing sessions were invalidated.";
            CloseReset();
        }
        catch (ApiException exception)
        {
            ResetErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ResetErrorMessage = "Could not reset the password: " + exception.Message;
        }
        finally
        {
            IsResetting = false;
        }
    }

    private static bool IsSuperAdminUser(SessionService session) =>
        session.CurrentUser?.Roles.Any(role =>
            string.Equals(role.RoleName, "Super Admin", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(role.RoleScope, "System", StringComparison.OrdinalIgnoreCase)) == true;
}
