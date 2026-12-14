using System.Collections.ObjectModel;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Auth;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// One sidebar destination. Navigation is built from the signed-in user's
/// server-validated roles, so unauthorized destinations are never displayed.
/// </summary>
public sealed class NavItem
{
    public NavItem(string title, string subtitle, Func<object> createViewModel)
    {
        Title = title;
        Subtitle = subtitle;
        CreateViewModel = createViewModel;
    }

    public string Title { get; }

    public string Subtitle { get; }

    public Func<object> CreateViewModel { get; }
}

public sealed class MainViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private NavItem? _selectedNav;
    private object? _currentViewModel;

    public MainViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;

        var user = session.CurrentUser;

        var isSuperAdmin = SessionRoleChecks.IsSuperAdmin(user);
        var isDepartmentAdmin = SessionRoleChecks.HasDepartmentRole(user, "Department Admin");

        var isDepartmentMember = user?.DepartmentId is not null &&
            user.Roles.Any(role =>
                string.Equals(role.RoleScope, "Department", StringComparison.OrdinalIgnoreCase) &&
                role.DepartmentId == user.DepartmentId);

        var isApprover = SessionRoleChecks.HasDepartmentRole(user, "Approver");
        var isRecordsManager = SessionRoleChecks.HasDepartmentRole(user, "Records Manager");

        IsSuperAdmin = isSuperAdmin;
        IsDepartmentAdmin = isDepartmentAdmin;
        IsApprover = isApprover;
        IsRecordsManager = isRecordsManager;

        NavItems.Add(new NavItem(
            "Dashboard",
            "Overview",
            () => new DashboardViewModel(_api, _session)));

        if (isSuperAdmin)
        {
            NavItems.Add(new NavItem(
                "Departments",
                "Administration",
                () => new DepartmentsViewModel(_api, _session)));
        }

        if (isSuperAdmin || isDepartmentAdmin)
        {
            NavItems.Add(new NavItem(
                "User management",
                isSuperAdmin ? "Administration" : "Department administration",
                () => new UsersViewModel(_api, _session)));
        }

        if (isSuperAdmin || isDepartmentAdmin)
        {
            NavItems.Add(new NavItem(
                "Categories",
                isSuperAdmin ? "Administration" : "Department administration",
                () => new CategoriesViewModel(_api, _session)));
        }

        var documentsTitle = isRecordsManager
            ? "Document inventory"
            : isApprover
                ? "Documents"
                : isDepartmentAdmin
                    ? "Department documents"
                    : isSuperAdmin
                        ? "System documents"
                        : "My documents";

        NavItems.Add(new NavItem(
            documentsTitle,
            isSuperAdmin ? "Governance overview" : "Document workspace",
            () => new DocumentsViewModel(_api, _session)));

        if (isApprover || isDepartmentAdmin || isSuperAdmin)
        {
            NavItems.Add(new NavItem(
                isApprover ? "My approvals" : "Approvals",
                isSuperAdmin ? "Oversight" : isDepartmentAdmin ? "Department queue" : "Review queue",
                () => new ApprovalsViewModel(_api, _session)));
        }

        if (isRecordsManager || isDepartmentAdmin || isSuperAdmin)
        {
            NavItems.Add(new NavItem(
                "Archive",
                isRecordsManager ? "Records management" : "Archived records",
                () => new ArchiveViewModel(_api, _session)));
        }

        if (isSuperAdmin || isDepartmentAdmin || isRecordsManager)
        {
            NavItems.Add(new NavItem(
                "Reports",
                "Analytics",
                () => new ReportsViewModel(_api, _session)));
        }

        if (isSuperAdmin || isDepartmentAdmin)
        {
            NavItems.Add(new NavItem(
                "Activity log",
                "Audit",
                () => new ActivityViewModel(_api, _session)));
        }

        if (isSuperAdmin)
        {
            NavItems.Add(new NavItem(
                "Backup",
                "System",
                () => new BackupViewModel(_api)));
        }

        NavItems.Add(new NavItem(
            "My account",
            "Profile and security",
            () => new AccountViewModel(_session)));

        LogoutCommand = new AsyncRelayCommand(LogoutAsync);
        ChangePasswordCommand = new RelayCommand(() => ChangePasswordRequested?.Invoke());
        SelectedNav = NavItems.FirstOrDefault();
    }

    public bool IsSuperAdmin { get; }

    public bool IsDepartmentAdmin { get; }

    public bool IsApprover { get; }

    public bool IsRecordsManager { get; }

    public event Action? LoggedOut;

    public event Action? ChangePasswordRequested;

    public ObservableCollection<NavItem> NavItems { get; } = new();

    public NavItem? SelectedNav
    {
        get => _selectedNav;
        set
        {
            if (SetProperty(ref _selectedNav, value))
            {
                CurrentViewModel = value?.CreateViewModel();
            }
        }
    }

    public object? CurrentViewModel
    {
        get => _currentViewModel;
        private set => SetProperty(ref _currentViewModel, value);
    }

    public string DisplayName => _session.CurrentUser?.FullName ?? "Signed in";

    public string Email => _session.CurrentUser?.Email ?? string.Empty;

    public string Initials
    {
        get
        {
            var name = _session.CurrentUser?.FullName;
            if (string.IsNullOrWhiteSpace(name))
            {
                return "DT";
            }

            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var initials = parts.Length == 1
                ? parts[0][..1]
                : string.Concat(parts[0][..1], parts[^1][..1]);

            return initials.ToUpperInvariant();
        }
    }

    public string RoleSummary
    {
        get
        {
            var roles = _session.CurrentUser?.Roles;
            if (roles is null || roles.Count == 0)
            {
                return "No roles assigned";
            }

            return string.Join(" / ", roles.Select(role => role.RoleName).Distinct());
        }
    }

    public string ScopeSummary
    {
        get
        {
            var user = _session.CurrentUser;
            if (user is null)
            {
                return string.Empty;
            }

            return user.DepartmentId is null
                ? "System-wide access"
                : user.DepartmentName ?? "Department assigned";
        }
    }

    public AsyncRelayCommand LogoutCommand { get; }

    public RelayCommand ChangePasswordCommand { get; }

    /// <summary>
    /// Ends the local session without calling the server. Used after a password
    /// change, because the backend intentionally invalidates the old token.
    /// </summary>
    public void EndSessionLocally()
    {
        _session.Clear();
        _api.SetToken(null);
        LoggedOut?.Invoke();
    }

    private async Task LogoutAsync()
    {
        try
        {
            await _api.LogoutAsync();
        }
        catch
        {
            // Signing out locally must always succeed, even if the server is unreachable.
        }
        finally
        {
            _session.Clear();
            _api.SetToken(null);
            LoggedOut?.Invoke();
        }
    }
}
