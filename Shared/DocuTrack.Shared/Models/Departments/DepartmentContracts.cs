using System.ComponentModel.DataAnnotations;

namespace DocuTrack.Shared.Models.Departments;

/// <summary>
/// Department information returned to the desktop application.
/// </summary>
public sealed class DepartmentDto
{
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string DepartmentStatus { get; init; } = string.Empty;
    public int UserCount { get; init; }

    /// <summary>
    /// Makes list rows and accessibility clients read the department name
    /// instead of the type name.
    /// </summary>
    public override string ToString() => DepartmentName;
}

/// <summary>
/// Creates a new department. Only a system-scoped Super Admin may call this endpoint.
/// </summary>
public sealed class CreateDepartmentRequest
{
    [Required]
    [MaxLength(70)]
    public string DepartmentName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? Description { get; set; }
}

/// <summary>
/// Updates the editable details of an existing department.
/// </summary>
public sealed class UpdateDepartmentRequest
{
    [Required]
    [MaxLength(70)]
    public string DepartmentName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? Description { get; set; }
}

/// <summary>
/// Activates or deactivates a department.
/// </summary>
public sealed class ChangeDepartmentStatusRequest
{
    [Required]
    [MaxLength(20)]
    public string DepartmentStatus { get; set; } = string.Empty;
}
