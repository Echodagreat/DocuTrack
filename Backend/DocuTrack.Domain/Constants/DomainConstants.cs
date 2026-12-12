namespace DocuTrack.Domain.Constants;

/// <summary>
/// Allowed status values for departments.
/// </summary>
public static class DepartmentStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
}

/// <summary>
/// Allowed account status values for users.
/// </summary>
public static class AccountStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string Locked = "Locked";
}

/// <summary>
/// Canonical seeded role names.
/// </summary>
public static class RoleNames
{
    public const string SuperAdmin = "Super Admin";
    public const string DepartmentAdmin = "Department Admin";
    public const string DepartmentUser = "Department User";
    public const string Approver = "Approver";
    public const string RecordsManager = "Records Manager";
}

/// <summary>
/// Allowed role scope values distinguishing system-wide vs department-scoped permissions.
/// </summary>
public static class RoleScopes
{
    public const string System = "System";
    public const string Department = "Department";
}

/// <summary>
/// Reserved scope-key values used to represent accounts without a department.
/// </summary>
public static class DepartmentScopeKeys
{
    public const int System = 0;
}

/// <summary>
/// Allowed approval routing rule types.
/// </summary>
public static class RoutingRuleTypes
{
    public const string Primary = "Primary";
    public const string Backup = "Backup";
    public const string Sequential = "Sequential";
    public const string ParallelAll = "ParallelAll";
    public const string ParallelAny = "ParallelAny";
}

/// <summary>
/// Allowed lifecycle status values for documents.
/// </summary>
public static class DocumentStatuses
{
    public const string Draft = "Draft";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Archived = "Archived";
}

/// <summary>
/// Allowed status values for approval requests.
/// </summary>
public static class ApprovalRequestStatuses
{
    public const string Pending = "Pending";
    public const string Queued = "Queued";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
}

/// <summary>
/// Snapshotted workflow mode values stored on approval requests at submission time.
/// </summary>
public static class ApprovalWorkflowModes
{
    public const string PrimaryBackup = "PrimaryBackup";
    public const string ParallelAny = "ParallelAny";
    public const string ParallelAll = "ParallelAll";
    public const string Sequential = "Sequential";
}

/// <summary>
/// Allowed action types recorded in approval action history.
/// </summary>
public static class ApprovalActionTypes
{
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string AutoCancelled = "AutoCancelled";
}

/// <summary>
/// Canonical activity log event types recorded in ACTIVITY_LOGS.
/// </summary>
public static class ActivityTypes
{
    public const string LoginSucceeded = "LoginSucceeded";
    public const string LoginFailed = "LoginFailed";
    public const string LoginRateLimited = "LoginRateLimited";
    public const string LoginAttemptTracked = "LoginAttemptTracked";
    public const string UserLogout = "UserLogout";
    public const string TokenRevoked = "TokenRevoked";
    public const string PasswordChanged = "PasswordChanged";
    public const string SuperAdminBootstrapped = "SuperAdminBootstrapped";
    public const string SuperAdminPasswordReset = "SuperAdminPasswordReset";
    public const string AccessDenied = "AccessDenied";
}
