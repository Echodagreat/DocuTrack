using System.ComponentModel.DataAnnotations;

namespace DocuTrack.Shared.Models.Auth;

/// <summary>
/// Credentials payload submitted to POST /api/auth/login.
/// </summary>
public sealed class LoginRequest
{
    [Required]
    [EmailAddress]
    [MaxLength(100)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    [MaxLength(255)]
    public string Password { get; set; } = string.Empty;
}

/// <summary>
/// Password update payload submitted to POST /api/auth/change-password.
/// </summary>
public sealed class ChangePasswordRequest
{
    [Required]
    [MinLength(1)]
    [MaxLength(255)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MinLength(12)]
    [MaxLength(255)]
    public string NewPassword { get; set; } = string.Empty;
}

/// <summary>
/// Authenticated session payload returned after successful login.
/// </summary>
public sealed class LoginResponse
{
    public string AccessToken { get; init; } = string.Empty;
    public string TokenType { get; init; } = "Bearer";
    public DateTime ExpiresAtUtc { get; init; }
    public AuthenticatedUserDto User { get; init; } = new();

    /// <summary>
    /// True when an administrator created or reset the account and the user must
    /// choose a new password before using the application.
    /// </summary>
    public bool MustChangePassword => User.MustChangePassword;
}

/// <summary>
/// Sanitized user profile and active role/department scope (never includes password hashes).
/// </summary>
public sealed class AuthenticatedUserDto
{
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }
    public string? DepartmentName { get; init; }
    public string AccountStatus { get; init; } = string.Empty;
    public bool MustChangePassword { get; init; }
    public IReadOnlyList<UserRoleClaimDto> Roles { get; init; } = Array.Empty<UserRoleClaimDto>();
}

/// <summary>
/// Role assignment summary included in authenticated user responses.
/// </summary>
public sealed class UserRoleClaimDto
{
    public int RoleId { get; init; }
    public string RoleName { get; init; } = string.Empty;
    public string RoleScope { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }
}
