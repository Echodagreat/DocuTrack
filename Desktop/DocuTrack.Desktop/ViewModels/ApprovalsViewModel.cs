using System.Collections.ObjectModel;
using System.Windows;
using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;
using DocuTrack.Shared.Models.Approvals;
using DocuTrack.Shared.Models.Categories;
using DocuTrack.Shared.Models.Documents;
using Microsoft.Win32;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// Approver inbox plus approval routing administration. An Approver sees the
/// requests assigned to them; a Department Admin sees their department queue and
/// configures routing rules; a Super Admin has read-only system oversight.
/// </summary>
public sealed class ApprovalsViewModel : ObservableObject
{
    private static readonly string[] RuleTypes =
    {
        "Primary", "Backup", "Sequential", "ParallelAll", "ParallelAny"
    };

    private readonly ApiClient _api;
    private readonly SessionService _session;
    private bool _loaded;

    private bool _includeCompleted;
    private bool _isBusy;
    private string _errorMessage = string.Empty;
    private string _statusMessage = string.Empty;
    private ApprovalInboxItemDto? _selectedRequest;
    private string _decisionComments = string.Empty;

    private bool _isRuleEditorOpen;
    private string _ruleEditorHeading = "Add routing rule";
    private CategoryDto? _ruleCategory;
    private EligibleApproverDto? _ruleApprover;
    private string _ruleType = "Primary";
    private bool _ruleIsActive = true;
    private string _ruleErrorMessage = string.Empty;
    private int? _editingRuleId;

    public ApprovalsViewModel(ApiClient api, SessionService session)
    {
        _api = api;
        _session = session;

        var user = session.CurrentUser;
        IsSuperAdmin = SessionRoleChecks.IsSuperAdmin(user);
        IsDepartmentAdmin = SessionRoleChecks.HasDepartmentRole(user, "Department Admin");
        IsApprover = SessionRoleChecks.HasDepartmentRole(user, "Approver");

        CanManageRules = IsDepartmentAdmin && !IsSuperAdmin;
        CanViewRules = IsDepartmentAdmin || IsSuperAdmin;

        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsBusy);
        ApproveCommand = new AsyncRelayCommand(() => DecideAsync("Approved"), () => SelectedRequest?.CanDecide == true);
        RejectCommand = new AsyncRelayCommand(() => DecideAsync("Rejected"), () => SelectedRequest?.CanDecide == true);
        DownloadCommand = new AsyncRelayCommand<ApprovalInboxItemDto>(DownloadAsync);
        NewRuleCommand = new RelayCommand(BeginCreateRule, () => CanManageRules);
        EditRuleCommand = new RelayCommand<ApprovalRoutingRuleDto>(BeginEditRule, _ => CanManageRules);
        DeleteRuleCommand = new AsyncRelayCommand<ApprovalRoutingRuleDto>(DeleteRuleAsync, _ => CanManageRules);
        SaveRuleCommand = new AsyncRelayCommand(SaveRuleAsync, () => !IsBusy && IsRuleEditorOpen);
        CancelRuleCommand = new RelayCommand(() => IsRuleEditorOpen = false);

        RuleTypeOptions = new ObservableCollection<string>(RuleTypes);
    }

    public bool IsSuperAdmin { get; }

    public bool IsDepartmentAdmin { get; }

    public bool IsApprover { get; }

    public bool CanManageRules { get; }

    public bool CanViewRules { get; }

    public string PageSubtitle => IsSuperAdmin
        ? "System-wide approval oversight. Super Admin is read-only and cannot decide requests."
        : IsDepartmentAdmin
            ? "Your department's approval queue and routing configuration. Only the assigned Approver may decide."
            : "Requests assigned to you. Approve or reject with a recorded decision and comment.";

    public string InboxHeading => IsApprover ? "My approval inbox" : "Department approval queue";

    public ObservableCollection<ApprovalInboxItemDto> Inbox { get; } = new();

    public ObservableCollection<ApprovalActionDto> Actions { get; } = new();

    public ObservableCollection<ApprovalRoutingRuleDto> Rules { get; } = new();

    public ObservableCollection<CategoryDto> Categories { get; } = new();

    public ObservableCollection<EligibleApproverDto> EligibleApprovers { get; } = new();

    public ObservableCollection<string> RuleTypeOptions { get; }

    public bool IncludeCompleted
    {
        get => _includeCompleted;
        set
        {
            if (SetProperty(ref _includeCompleted, value))
            {
                _ = LoadAsync();
            }
        }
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

    public ApprovalInboxItemDto? SelectedRequest
    {
        get => _selectedRequest;
        set
        {
            if (SetProperty(ref _selectedRequest, value))
            {
                ApproveCommand.RaiseCanExecuteChanged();
                RejectCommand.RaiseCanExecuteChanged();
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(CanDecide));
                OnPropertyChanged(nameof(DecisionHint));
                OnPropertyChanged(nameof(HasSelectedVersion));

                if (value is not null)
                {
                    _ = LoadDetailAsync(value.RequestId);
                }
                else
                {
                    Actions.Clear();
                }
            }
        }
    }

    public bool HasSelection => SelectedRequest is not null;

    public bool HasSelectedVersion => SelectedRequest is not null && SelectedRequest.VersionId > 0;

    public bool CanDecide => SelectedRequest?.CanDecide == true;

    public string DecisionHint => IsSuperAdmin
        ? "Super Admin has read-only oversight and cannot approve or reject."
        : IsDepartmentAdmin && !IsApprover
            ? "You can monitor this queue. Only the assigned Approver may record a decision."
            : "A decision is recorded with your identity and timestamp.";

    public bool ShowEmptyState => !IsBusy && Inbox.Count == 0;

    public bool HasRules => Rules.Count > 0;

    public bool CanEditRules => CanManageRules;

    public string DecisionComments
    {
        get => _decisionComments;
        set => SetProperty(ref _decisionComments, value);
    }

    public bool IsRuleEditorOpen
    {
        get => _isRuleEditorOpen;
        private set
        {
            if (SetProperty(ref _isRuleEditorOpen, value))
            {
                SaveRuleCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string RuleEditorHeading
    {
        get => _ruleEditorHeading;
        private set => SetProperty(ref _ruleEditorHeading, value);
    }

    public CategoryDto? RuleCategory
    {
        get => _ruleCategory;
        set => SetProperty(ref _ruleCategory, value);
    }

    public EligibleApproverDto? RuleApprover
    {
        get => _ruleApprover;
        set => SetProperty(ref _ruleApprover, value);
    }

    public string RuleType
    {
        get => _ruleType;
        set => SetProperty(ref _ruleType, value);
    }

    public bool RuleIsActive
    {
        get => _ruleIsActive;
        set => SetProperty(ref _ruleIsActive, value);
    }

    public string RuleErrorMessage
    {
        get => _ruleErrorMessage;
        private set
        {
            if (SetProperty(ref _ruleErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasRuleError));
            }
        }
    }

    public bool HasRuleError => !string.IsNullOrWhiteSpace(RuleErrorMessage);

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand ApproveCommand { get; }

    public AsyncRelayCommand RejectCommand { get; }

    public AsyncRelayCommand<ApprovalInboxItemDto> DownloadCommand { get; }

    public RelayCommand NewRuleCommand { get; }

    public RelayCommand<ApprovalRoutingRuleDto> EditRuleCommand { get; }

    public AsyncRelayCommand<ApprovalRoutingRuleDto> DeleteRuleCommand { get; }

    public AsyncRelayCommand SaveRuleCommand { get; }

    public RelayCommand CancelRuleCommand { get; }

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
            var previousId = SelectedRequest?.RequestId;
            var inbox = await _api.GetApprovalInboxAsync(IncludeCompleted);
            Inbox.Clear();
            foreach (var item in inbox)
            {
                Inbox.Add(item);
            }

            SelectedRequest = previousId is int requestId
                ? Inbox.FirstOrDefault(item => item.RequestId == requestId)
                : Inbox.FirstOrDefault();

            if (CanViewRules && !_loaded)
            {
                await LoadRuleDataAsync();
            }

            _loaded = true;
            OnPropertyChanged(nameof(ShowEmptyState));
            OnPropertyChanged(nameof(HasRules));
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.IsUnauthorized
                ? "Your session has expired. Sign out and sign in again."
                : exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load approvals: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    private async Task LoadRuleDataAsync()
    {
        try
        {
            var departmentId = IsSuperAdmin ? (int?)null : _session.CurrentUser?.DepartmentId;
            var categories = await _api.GetCategoriesAsync(departmentId: departmentId);
            Categories.Clear();
            foreach (var category in categories)
            {
                Categories.Add(category);
            }

            if (CanManageRules)
            {
                var approvers = await _api.GetEligibleApproversAsync();
                EligibleApprovers.Clear();
                foreach (var approver in approvers)
                {
                    EligibleApprovers.Add(approver);
                }
            }

            var rules = await _api.GetRoutingRulesAsync(null);
            Rules.Clear();
            foreach (var rule in rules)
            {
                Rules.Add(rule);
            }

            OnPropertyChanged(nameof(HasRules));
        }
        catch (ApiException exception)
        {
            RuleErrorMessage = exception.Message;
        }
        catch
        {
            // Routing visibility is optional for roles that cannot administer it.
        }
    }

    private async Task LoadDetailAsync(int requestId)
    {
        try
        {
            var detail = await _api.GetApprovalAsync(requestId);
            if (SelectedRequest?.RequestId != requestId)
            {
                return;
            }

            Actions.Clear();
            foreach (var action in detail.Actions)
            {
                Actions.Add(action);
            }

            OnPropertyChanged(nameof(Actions));
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not load the approval detail: " + exception.Message;
        }
    }

    private async Task DecideAsync(string decision)
    {
        var request = SelectedRequest;
        if (request is null || !request.CanDecide)
        {
            return;
        }

        if (decision == "Rejected" && string.IsNullOrWhiteSpace(DecisionComments))
        {
            ErrorMessage = "A rejection comment is required so the submitter understands what to correct.";
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            await _api.DecideApprovalAsync(request.RequestId, decision, NullIfBlank(DecisionComments));
            StatusMessage = $"{decision} recorded for '{request.DocumentTitle}'.";
            DecisionComments = string.Empty;
            await LoadAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not record the decision: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DownloadAsync(ApprovalInboxItemDto request)
    {
        if (request.VersionId <= 0)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Save approval attachment",
            FileName = string.IsNullOrWhiteSpace(request.FileName)
                ? $"document-{request.DocumentId}-v{request.VersionNumber}"
                : request.FileName,
            Filter = "All files|*.*"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            await _api.DownloadDocumentVersionAsync(request.DocumentId, request.VersionId, dialog.FileName);
            StatusMessage = "Saved the document version for review.";
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not download the file: " + exception.Message;
        }
    }

    private void BeginCreateRule()
    {
        _editingRuleId = null;
        RuleEditorHeading = "Add approval routing rule";
        RuleCategory = Categories.FirstOrDefault();
        RuleApprover = EligibleApprovers.FirstOrDefault();
        RuleType = "Primary";
        RuleIsActive = true;
        RuleErrorMessage = string.Empty;
        IsRuleEditorOpen = true;
    }

    private void BeginEditRule(ApprovalRoutingRuleDto rule)
    {
        _editingRuleId = rule.RuleId;
        RuleEditorHeading = "Edit approval routing rule";
        RuleCategory = Categories.FirstOrDefault(category => category.CategoryId == rule.CategoryId);
        RuleApprover = EligibleApprovers.FirstOrDefault(approver => approver.UserId == rule.ApproverUserId);
        RuleType = rule.RuleType;
        RuleIsActive = rule.IsActive;
        RuleErrorMessage = string.Empty;
        IsRuleEditorOpen = true;
    }

    private async Task SaveRuleAsync()
    {
        RuleErrorMessage = string.Empty;

        if (RuleCategory is null || RuleCategory.CategoryId <= 0)
        {
            RuleErrorMessage = "Choose a category.";
            return;
        }

        if (RuleApprover is null || RuleApprover.UserId <= 0)
        {
            RuleErrorMessage = "Choose an active Approver in this department.";
            return;
        }

        IsBusy = true;
        try
        {
            if (_editingRuleId is int ruleId)
            {
                await _api.UpdateRoutingRuleAsync(
                    ruleId,
                    new UpdateRoutingRuleRequest
                    {
                        CategoryId = RuleCategory.CategoryId,
                        ApproverUserId = RuleApprover.UserId,
                        RuleType = RuleType,
                        IsActive = RuleIsActive
                    });
                StatusMessage = "Routing rule updated.";
            }
            else
            {
                await _api.CreateRoutingRuleAsync(
                    new CreateRoutingRuleRequest
                    {
                        CategoryId = RuleCategory.CategoryId,
                        ApproverUserId = RuleApprover.UserId,
                        RuleType = RuleType,
                        IsActive = RuleIsActive
                    });
                StatusMessage = "Routing rule created.";
            }

            IsRuleEditorOpen = false;
            await LoadRuleDataAsync();
        }
        catch (ApiException exception)
        {
            RuleErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            RuleErrorMessage = "Could not save the routing rule: " + exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DeleteRuleAsync(ApprovalRoutingRuleDto rule)
    {
        if (MessageBox.Show(
                $"Delete the {rule.RuleType} rule for '{rule.CategoryName}' assigned to {rule.ApproverName}?",
                "Delete routing rule",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await _api.DeleteRoutingRuleAsync(rule.RuleId);
            StatusMessage = "Routing rule deleted.";
            await LoadRuleDataAsync();
        }
        catch (ApiException exception)
        {
            ErrorMessage = exception.Message;
        }
        catch (Exception exception)
        {
            ErrorMessage = "Could not delete the routing rule: " + exception.Message;
        }
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
