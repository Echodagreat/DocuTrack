using DocuTrack.Desktop.Infrastructure;
using DocuTrack.Desktop.Services;

namespace DocuTrack.Desktop.ViewModels;

public sealed class AccountRoleRow
{
    public AccountRoleRow(string roleName, string scope)
    {
        RoleName = roleName;
        Scope = scope;
    }

    public string RoleName { get; }

    public string Scope { get; }
}

/// <summary>
/// Signed-in user's own profile. Password changes use the same verified endpoint
/// as the shell; no credentials are cached on disk.
/// </summary>
public sealed class AccountViewModel : ObservableObject
{
    public AccountViewModel(SessionService session)
    {
        var user = session.CurrentUser;

        FullName = user?.FullName ?? "Unknown user";
        Email = user?.Email ?? string.Empty;
        DepartmentName = user?.DepartmentName ?? "System-wide (no department)";
        AccountStatus = user?.AccountStatus ?? "Unknown";
        MustChangePassword = user?.MustChangePassword == true;

        foreach (var role in user?.Roles ?? Array.Empty<DocuTrack.Shared.Models.Auth.UserRoleClaimDto>())
        {
            Roles.Add(new AccountRoleRow(
                role.RoleName,
                role.RoleScope == "System"
                    ? "System-wide"
                    : "Department"));
        }
    }

    public string FullName { get; }

    public string Email { get; }

    public string DepartmentName { get; }

    public string AccountStatus { get; }

    public bool MustChangePassword { get; }

    public System.Collections.ObjectModel.ObservableCollection<AccountRoleRow> Roles { get; } = new();

    public string RoleSummary => Roles.Count == 0
        ? "No roles assigned"
        : string.Join(", ", Roles.Select(role => role.RoleName).Distinct());

    public string SecurityNote =>
        "Sessions are invalidated whenever the password changes. Passwords are hashed with ASP.NET Core PasswordHasher and are never stored or displayed in plain text.";
}
