using System.ComponentModel.DataAnnotations;

namespace DocuTrack.Shared.Models.Users;

/// <summary>
/// One active role assignment held by a user account.
/// </summary>
public sealed class UserRoleDto
{
    public int RoleId { get; init; }
    public string RoleName { get; init; } = string.Empty;
    public string RoleScope { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }
}

/// <summary>
/// User directory row returned to administrators. Never includes password data.
/// </summary>
public sealed class UserDto
{
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }
    public string? DepartmentName { get; init; }
    public string AccountStatus { get; init; } = string.Empty;
    public bool MustChangePassword { get; init; }
    public IReadOnlyList<UserRoleDto> Roles { get; init; } = Array.Empty<UserRoleDto>();

    /// <summary>
    /// Roles shown in the list column. Joined with a comma so the row stays
    /// readable while the full assignment data remains available separately.
    /// </summary>
    public string RolesDisplay => string.Join(", ", Roles.Select(role => role.RoleName));

    public string DepartmentDisplay => DepartmentName ?? "System-wide";

    public string Initials
    {
        get
        {
            var parts = FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                return "?";
            }

            var initials = parts.Length == 1
                ? parts[0][..1]
                : string.Concat(parts[0][..1], parts[^1][..1]);

            return initials.ToUpperInvariant();
        }
    }

    public override string ToString() => FullName;
}

/// <summary>
/// A role the signed-in administrator is allowed to select.
/// </summary>
public sealed class AssignableRoleDto
{
    public int RoleId { get; init; }
    public string RoleName { get; init; } = string.Empty;
    public string RoleScope { get; init; } = string.Empty;
    public string? Description { get; init; }

    public override string ToString() => RoleName;
}

/// <summary>
/// A department the signed-in administrator is allowed to assign.
/// </summary>
public sealed class AssignableDepartmentDto
{
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string DepartmentStatus { get; init; } = string.Empty;

    public override string ToString() => DepartmentName;
}

/// <summary>
/// Creates a user account and its initial role assignments.
/// </summary>
public sealed class CreateUserRequest
{
    [Required]
    [MaxLength(70)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Null creates a system-scoped account (Super Admin only).
    /// </summary>
    public int? DepartmentId { get; set; }

    [Required]
    [MinLength(1)]
    public List<int> RoleIds { get; set; } = new();

    [Required]
    [MinLength(12)]
    [MaxLength(255)]
    public string InitialPassword { get; set; } = string.Empty;
}

/// <summary>
/// Replaces the editable profile, department, and role assignments of a user.
/// </summary>
public sealed class UpdateUserRequest
{
    [Required]
    [MaxLength(70)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    [Required]
    [MinLength(1)]
    public List<int> RoleIds { get; set; } = new();
}

/// <summary>
/// Activates or deactivates an account.
/// </summary>
public sealed class ChangeUserStatusRequest
{
    [Required]
    [MaxLength(20)]
    public string AccountStatus { get; set; } = string.Empty;
}

/// <summary>
/// Administratively resets another account's password.
/// </summary>
public sealed class ResetUserPasswordRequest
{
    [Required]
    [MinLength(12)]
    [MaxLength(255)]
    public string NewPassword { get; set; } = string.Empty;
}
