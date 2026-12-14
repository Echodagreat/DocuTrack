using System.Collections.ObjectModel;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Activity;

namespace DocuTrack.Desktop.ViewModels;

public sealed class ActivityRow
{
    public ActivityRow(ActivityLogDto log)
    {
        LogId = log.LogId;
        UserName = log.UserName ?? "System";
        ActivityType = log.ActivityType;
        ActivityDetails = log.ActivityDetails ?? string.Empty;
        WhenLocal = log.ActivityDate.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    }

    public int LogId { get; }

    public string UserName { get; }

    public string ActivityType { get; }

    public string ActivityDetails { get; }

    public string WhenLocal { get; }
}

/// <summary>
/// Read-only audit trail. Super Admin sees system-wide events; Department Admins
/// see only their own department.
/// </summary>
public sealed class ActivityViewModel : ObservableObject
{
    private readonly ApiClient _api;
    private readonly SessionService _session;
    private string _searchText = string.Empty;
    private string _activityType = string.Empty;
    private int _take = 250;
    private bool _isBusy;
    private string _errorMessage = string.Empty;

    public ActivityViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
    }

    public ObservableCollection<ActivityRow> Logs { get; } = new();

    public string ScopeLabel => SessionRoleChecks.IsSuperAdmin(_session.CurrentUser)
        ? "System-wide audit trail"
        : "Audit events for " + (_session.CurrentUser?.DepartmentName ?? "your department");

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string ActivityType
    {
        get => _activityType;
        set => SetProperty(ref _activityType, value);
    }

    public int Take
    {
        get => _take;
        set => SetProperty(ref _take, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(ShowEmptyState));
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

    public bool ShowEmptyState => !IsBusy && Logs.Count == 0;

    public string ResultSummary => Logs.Count == 0
        ? "No audit events"
        : Logs.Count.ToString("N0") + " event(s)";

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
            var logs = await _api.GetActivityAsync(
                string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
                string.IsNullOrWhiteSpace(ActivityType) ? null : ActivityType.Trim(),
                Take <= 0 ? 250 : Take);

            Logs.Clear();
            foreach (var log in logs)
            {
                Logs.Add(new ActivityRow(log));
            }

            OnPropertyChanged(nameof(ResultSummary));
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.IsUnauthorized
                ? "Your session has expired. Sign out and sign in again."
                : exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load the audit trail: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(ShowEmptyState));
            OnPropertyChanged(nameof(ResultSummary));
        }
    }
}
