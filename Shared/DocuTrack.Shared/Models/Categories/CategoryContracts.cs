using System.ComponentModel.DataAnnotations;

namespace DocuTrack.Shared.Models.Categories;

/// <summary>
/// Department category returned to the desktop application.
/// </summary>
public sealed class CategoryDto
{
    public int CategoryId { get; init; }
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int CreatedBy { get; init; }
    public string CreatedByName { get; init; } = string.Empty;
    public int DocumentCount { get; init; }

    public override string ToString() => CategoryName;
}

/// <summary>
/// Creates a category. Department Admins always create inside their own
/// department; the backend ignores or rejects any other department.
/// </summary>
public sealed class CreateCategoryRequest
{
    [Required]
    [MaxLength(70)]
    public string CategoryName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? Description { get; set; }

    /// <summary>
    /// Optional only for system-level callers. Department Admins are pinned to
    /// their own department by the backend.
    /// </summary>
    public int? DepartmentId { get; set; }
}

/// <summary>
/// Updates a category name and description. The department is immutable.
/// </summary>
public sealed class UpdateCategoryRequest
{
    [Required]
    [MaxLength(70)]
    public string CategoryName { get; set; } = string.Empty;

    [MaxLength(255)]
    public string? Description { get; set; }
}
