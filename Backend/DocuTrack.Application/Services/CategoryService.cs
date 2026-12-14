using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record CategorySummary(
    int CategoryId,
    int DepartmentId,
    string DepartmentName,
    string CategoryName,
    string? Description,
    int CreatedBy,
    string CreatedByName,
    int DocumentCount);

public interface ICategoryService
{
    Task<IReadOnlyList<CategorySummary>> ListAsync(
        CurrentUserContext actor,
        string? search,
        int? departmentId,
        CancellationToken cancellationToken = default);

    Task<CategorySummary> GetAsync(
        CurrentUserContext actor,
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<CategorySummary> CreateAsync(
        CurrentUserContext actor,
        string categoryName,
        int? departmentId,
        string? description,
        CancellationToken cancellationToken = default);

    Task<CategorySummary> UpdateAsync(
        CurrentUserContext actor,
        int categoryId,
        string categoryName,
        string? description,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        CurrentUserContext actor,
        int categoryId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Department category rules. Reads are department-scoped; mutations are
/// restricted to Department Admins inside their own department and audited.
/// </summary>
public sealed class CategoryService : ICategoryService
{
    private readonly ICategoryStore _store;
    private readonly IActivityAuditStore _auditStore;
    private readonly ICategoryAccessGuard _guard;

    public CategoryService(
        ICategoryStore store,
        IActivityAuditStore auditStore,
        ICategoryAccessGuard guard)
    {
        _store = store;
        _auditStore = auditStore;
        _guard = guard;
    }

    public async Task<IReadOnlyList<CategorySummary>> ListAsync(
        CurrentUserContext actor,
        string? search,
        int? departmentId,
        CancellationToken cancellationToken = default)
    {
        int? scopedDepartmentId;

        if (actor.IsSuperAdmin)
        {
            scopedDepartmentId = departmentId;
        }
        else
        {
            if (actor.DepartmentId is not int actorDepartmentId)
            {
                throw new ForbiddenAccessException("Your account has no department scope.");
            }

            if (departmentId is int requestedDepartmentId && requestedDepartmentId != actorDepartmentId)
            {
                throw new ForbiddenAccessException("Access to another department's categories is forbidden.");
            }

            await _guard.EnsureCanReadCategoryAsync(actor, actorDepartmentId, cancellationToken);
            scopedDepartmentId = actorDepartmentId;
        }

        var entries = await _store.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            scopedDepartmentId,
            cancellationToken);

        return entries.Select(ToSummary).ToArray();
    }

    public async Task<CategorySummary> GetAsync(
        CurrentUserContext actor,
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var entry = await _store.GetAsync(categoryId, cancellationToken)
            ?? throw new KeyNotFoundException("Category was not found.");

        await _guard.EnsureCanReadCategoryAsync(actor, entry.Category.DepartmentId, cancellationToken);
        return ToSummary(entry);
    }

    public async Task<CategorySummary> CreateAsync(
        CurrentUserContext actor,
        string categoryName,
        int? departmentId,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(categoryName);
        var cleanDescription = NormalizeDescription(description);
        var targetDepartmentId = departmentId
            ?? actor.DepartmentId
            ?? throw new DomainValidationException("A department is required.");

        await _guard.EnsureCanManageCategoryAsync(actor, targetDepartmentId, cancellationToken);

        var department = await _store.GetDepartmentAsync(targetDepartmentId, cancellationToken)
            ?? throw new DomainValidationException("The selected department was not found.");

        if (!string.Equals(department.DepartmentStatus, DepartmentStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException("The selected department is inactive. Activate it before adding categories.");
        }

        if (await _store.NameExistsAsync(targetDepartmentId, name, null, cancellationToken))
        {
            throw new DomainValidationException("A category with this name already exists in the department.");
        }

        var category = new Category
        {
            DepartmentId = targetDepartmentId,
            CategoryName = name,
            Description = cleanDescription,
            CreatedBy = actor.UserId
        };

        await _store.AddAsync(category, cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.CategoryCreated,
            $"Created category {category.CategoryId} '{name}' in department {targetDepartmentId}.",
            cancellationToken);

        var created = await _store.GetAsync(category.CategoryId, cancellationToken)
            ?? throw new InvalidOperationException("The created category could not be reloaded.");

        return ToSummary(created);
    }

    public async Task<CategorySummary> UpdateAsync(
        CurrentUserContext actor,
        int categoryId,
        string categoryName,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(categoryName);
        var cleanDescription = NormalizeDescription(description);

        var category = await _store.GetForUpdateAsync(categoryId, cancellationToken)
            ?? throw new KeyNotFoundException("Category was not found.");

        await _guard.EnsureCanManageCategoryAsync(actor, category.DepartmentId, cancellationToken);

        if (await _store.NameExistsAsync(
                category.DepartmentId,
                name,
                categoryId,
                cancellationToken))
        {
            throw new DomainValidationException("A category with this name already exists in the department.");
        }

        var oldName = category.CategoryName;
        category.CategoryName = name;
        category.Description = cleanDescription;
        await _store.SaveChangesAsync(cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.CategoryUpdated,
            $"Updated category {categoryId} in department {category.DepartmentId} ('{oldName}' -> '{name}').",
            cancellationToken);

        var updated = await _store.GetAsync(categoryId, cancellationToken)
            ?? throw new InvalidOperationException("The updated category could not be reloaded.");

        return ToSummary(updated);
    }

    public async Task DeleteAsync(
        CurrentUserContext actor,
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = await _store.GetForUpdateAsync(categoryId, cancellationToken)
            ?? throw new KeyNotFoundException("Category was not found.");

        await _guard.EnsureCanManageCategoryAsync(actor, category.DepartmentId, cancellationToken);

        var dependencies = await _store.CountDependenciesAsync(categoryId, cancellationToken);
        if (dependencies > 0)
        {
            throw new DomainValidationException(
                "This category is still used by documents or approval routing rules and cannot be deleted.");
        }

        var name = category.CategoryName;
        var departmentId = category.DepartmentId;
        await _store.DeleteAsync(category, cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.CategoryDeleted,
            $"Deleted category {categoryId} '{name}' from department {departmentId}.",
            cancellationToken);
    }

    private static CategorySummary ToSummary(CategoryListEntry entry) => new(
        entry.Category.CategoryId,
        entry.Category.DepartmentId,
        entry.DepartmentName,
        entry.Category.CategoryName,
        entry.Category.Description,
        entry.Category.CreatedBy,
        entry.CreatedByName,
        entry.DocumentCount);

    private static string NormalizeName(string categoryName)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            throw new DomainValidationException("Category name is required.");
        }

        var name = categoryName.Trim();
        if (name.Length > 70)
        {
            throw new DomainValidationException("Category name cannot exceed 70 characters.");
        }

        return name;
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var clean = description.Trim();
        if (clean.Length > 255)
        {
            throw new DomainValidationException("Category description cannot exceed 255 characters.");
        }

        return clean;
    }
}
