using System.Collections.ObjectModel;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Dashboard;

namespace DocuTrack.Desktop.ViewModels;

public sealed class MetricCard
{
    public MetricCard(string label, string value, string hint)
    {
        Label = label;
        Value = value;
        Hint = hint;
    }

    public string Label { get; }

    public string Value { get; }

    public string Hint { get; }
}

public sealed class StatusRow
{
    public StatusRow(string status, int count, int total)
    {
        Status = status;
        Count = count;
        Share = total <= 0 ? 0 : Math.Round(count * 100d / total, 0);
    }

    public string Status { get; }

    public int Count { get; }

    public double Share { get; }
}

public sealed class ChartRow
{
    public ChartRow(string label, int count, int maximum)
    {
        Label = label;
        Count = count;
        Share = maximum <= 0 ? 0 : Math.Round(count * 100d / maximum, 0);
    }

    public string Label { get; }

    public int Count { get; }

    public double Share { get; }
}

public sealed class DashboardViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private string _scopeLabel = "Loading overview…";
    private string _dashboardTitle = "Dashboard";
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    public DashboardViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
    }

    public ObservableCollection<MetricCard> Metrics { get; } = new();

    public ObservableCollection<StatusRow> Statuses { get; } = new();

    public ObservableCollection<ChartRow> CategoryRows { get; } = new();

    public ObservableCollection<ChartRow> MonthlyRows { get; } = new();

    public string ScopeLabel
    {
        get => _scopeLabel;
        private set => SetProperty(ref _scopeLabel, value);
    }

    public string DashboardTitle
    {
        get => _dashboardTitle;
        private set => SetProperty(ref _dashboardTitle, value);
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

    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    public bool HasNoStatuses => !IsBusy && Statuses.Count == 0;

    public AsyncRelayCommand RefreshCommand { get; }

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
            var summary = await _api.GetDashboardSummaryAsync();
            Apply(summary);
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.IsUnauthorized
                ? "Your session has expired. Sign out and sign in again."
                : exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load the dashboard: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasNoStatuses));
        }
    }

    private void Apply(DashboardSummaryDto summary)
    {
        var user = _session.CurrentUser;
        var isSuperAdmin = SessionRoleChecks.IsSuperAdmin(user);
        var isDepartmentAdmin = SessionRoleChecks.HasDepartmentRole(user, "Department Admin");
        var isApprover = SessionRoleChecks.HasDepartmentRole(user, "Approver");
        var isRecordsManager = SessionRoleChecks.HasDepartmentRole(user, "Records Manager");
        var department = summary.DepartmentName ?? "your department";

        DashboardTitle = isSuperAdmin ? "System dashboard" :
            isDepartmentAdmin ? "Department dashboard" :
            isApprover ? "Approver dashboard" :
            isRecordsManager ? "Records dashboard" : "My workspace";
        ScopeLabel = isSuperAdmin
            ? "System-wide overview"
            : $"{department} · figures include only records you are allowed to view";

        Metrics.Clear();
        if (isSuperAdmin)
        {
            Metrics.Add(new MetricCard("Departments", summary.TotalDepartments.ToString("N0"), $"{summary.ActiveDepartments:N0} active"));
            Metrics.Add(new MetricCard("Users", summary.TotalUsers.ToString("N0"), $"{summary.ActiveUsers:N0} active"));
            Metrics.Add(new MetricCard("Documents", summary.TotalDocuments.ToString("N0"), "System-wide"));
            Metrics.Add(new MetricCard("Pending approvals", summary.PendingApprovals.ToString("N0"), "Awaiting action"));
            Metrics.Add(new MetricCard("Archived records", summary.ArchivedRecords.ToString("N0"), "In the archive"));
        }
        else if (isDepartmentAdmin)
        {
            Metrics.Add(new MetricCard("Department users", summary.TotalUsers.ToString("N0"), $"{summary.ActiveUsers:N0} active"));
            Metrics.Add(new MetricCard("Department documents", summary.TotalDocuments.ToString("N0"), "All department records"));
            Metrics.Add(new MetricCard("Pending approvals", summary.PendingApprovals.ToString("N0"), "Department queue"));
            Metrics.Add(new MetricCard("Archived records", summary.ArchivedRecords.ToString("N0"), "In the archive"));
        }
        else if (isApprover)
        {
            Metrics.Add(new MetricCard("My pending approvals", summary.MyPendingApprovals.ToString("N0"), "Assigned to you"));
            Metrics.Add(new MetricCard("Visible documents", summary.TotalDocuments.ToString("N0"), "Available for review"));
            Metrics.Add(new MetricCard("Approval queue", summary.PendingApprovals.ToString("N0"), "Visible pending requests"));
        }
        else if (isRecordsManager)
        {
            Metrics.Add(new MetricCard("Document inventory", summary.TotalDocuments.ToString("N0"), "Department records"));
            Metrics.Add(new MetricCard("Archived records", summary.ArchivedRecords.ToString("N0"), "In the archive"));
            Metrics.Add(new MetricCard("Awaiting approval", summary.PendingApprovals.ToString("N0"), "Department records"));
        }
        else
        {
            Metrics.Add(new MetricCard("My documents", summary.MyDocuments.ToString("N0"), "Registered by you"));
            Metrics.Add(new MetricCard("Documents I can view", summary.TotalDocuments.ToString("N0"), "Visible in your department"));
        }

        Statuses.Clear();
        var total = summary.DocumentsByStatus.Values.Sum();
        foreach (var status in OrderedStatuses)
        {
            if (summary.DocumentsByStatus.TryGetValue(status, out var count) && count > 0)
            {
                Statuses.Add(new StatusRow(FormatStatus(status), count, total));
            }
        }

        foreach (var extra in summary.DocumentsByStatus
                     .Where(entry => !OrderedStatuses.Contains(entry.Key) && entry.Value > 0)
                     .OrderBy(entry => entry.Key))
        {
            Statuses.Add(new StatusRow(FormatStatus(extra.Key), extra.Value, total));
        }

        CategoryRows.Clear();
        var categoryMax = summary.DocumentsByCategory.Values.DefaultIfEmpty(0).Max();
        foreach (var entry in summary.DocumentsByCategory.OrderByDescending(entry => entry.Value))
        {
            CategoryRows.Add(new ChartRow(entry.Key, entry.Value, categoryMax));
        }

        MonthlyRows.Clear();
        var monthlyMax = summary.MonthlyDocuments.Values.DefaultIfEmpty(0).Max();
        foreach (var entry in summary.MonthlyDocuments)
        {
            MonthlyRows.Add(new ChartRow(entry.Key, entry.Value, monthlyMax));
        }

        OnPropertyChanged(nameof(HasNoStatuses));
        OnPropertyChanged(nameof(HasCategories));
        OnPropertyChanged(nameof(HasMonthly));
    }

    public bool HasCategories => CategoryRows.Count > 0;

    public bool HasMonthly => MonthlyRows.Count > 0;

    private static readonly string[] OrderedStatuses =
    {
        "Draft", "PendingApproval", "Approved", "Rejected", "Archived"
    };

    private static string FormatStatus(string status)
    {
        return status switch
        {
            "PendingApproval" => "Pending approval",
            "Draft" => "Draft",
            "Approved" => "Approved",
            "Rejected" => "Rejected",
            "Archived" => "Archived",
            _ => status
        };
    }
}
