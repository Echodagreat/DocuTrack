using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// A category plus the related values needed by administrative list screens.
/// </summary>
public sealed record CategoryListEntry(
    Category Category,
    string DepartmentName,
    string CreatedByName,
    int DocumentCount);

/// <summary>
/// Persistence boundary for department category administration.
/// </summary>
public interface ICategoryStore
{
    Task<IReadOnlyList<CategoryListEntry>> ListAsync(
        string? search,
        int? departmentId,
        CancellationToken cancellationToken = default);

    Task<CategoryListEntry?> GetAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<Category?> GetForUpdateAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<Department?> GetDepartmentAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<bool> NameExistsAsync(
        int departmentId,
        string categoryName,
        int? excludeCategoryId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the number of documents and routing rules that still reference
    /// the category. A category with dependants cannot be hard-deleted.
    /// </summary>
    Task<int> CountDependenciesAsync(
        int categoryId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Category category,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Category category,
        CancellationToken cancellationToken = default);
}
