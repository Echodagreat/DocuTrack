namespace DocuTrack.Backend.Security;

public static class AuthorizationPolicyNames
{
    public const string SuperAdmin = "SuperAdmin";
    public const string DepartmentAdmin = "DepartmentAdmin";
    public const string DepartmentUser = "DepartmentUser";
    public const string Approver = "Approver";
    public const string RecordsManager = "RecordsManager";
}
