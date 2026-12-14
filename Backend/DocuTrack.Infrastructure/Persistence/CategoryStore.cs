using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class CategoryStore : ICategoryStore
{
    private readonly DocuTrackDbContext _dbContext;

    public CategoryStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CategoryListEntry>> ListAsync(
        string? search,
        int? departmentId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Categories
            .AsNoTracking()
            .Include(category => category.Department)
            .Include(category => category.CreatedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(category =>
                category.CategoryName.ToLower().Contains(term) ||
                (category.Description != null &&
                 category.Description.ToLower().Contains(term)) ||
                category.Department.DepartmentName.ToLower().Contains(term));
        }

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(category => category.DepartmentId == scopedDepartmentId);
        }

        var categories = await query
            .OrderBy(category => category.Department.DepartmentName)
            .ThenBy(category => category.CategoryName)
            .ToListAsync(cancellationToken);

        return await BuildEntriesAsync(categories, cancellationToken);
    }

    public async Task<CategoryListEntry?> GetAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var category = await _dbContext.Categories
            .AsNoTracking()
            .Include(item => item.Department)
            .Include(item => item.CreatedByUser)
            .SingleOrDefaultAsync(item => item.CategoryId == categoryId, cancellationToken);

        if (category is null)
        {
            return null;
        }

        var entries = await BuildEntriesAsync(new[] { category }, cancellationToken);
        return entries[0];
    }

    public Task<Category?> GetForUpdateAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Categories
            .Include(category => category.Department)
            .Include(category => category.CreatedByUser)
            .SingleOrDefaultAsync(category => category.CategoryId == categoryId, cancellationToken);
    }

    public Task<Department?> GetDepartmentAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Departments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                department => department.DepartmentId == departmentId,
                cancellationToken);
    }

    public Task<bool> NameExistsAsync(
        int departmentId,
        string categoryName,
        int? excludeCategoryId,
        CancellationToken cancellationToken = default)    {
        var normalized = categoryName.Trim().ToLowerInvariant();
        var query = _dbContext.Categories
            .AsNoTracking()
            .Where(category =>
                category.DepartmentId == departmentId &&
                category.CategoryName.ToLower() == normalized);

        if (excludeCategoryId is int excludedCategoryId)
        {
            query = query.Where(category => category.CategoryId != excludedCategoryId);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task<int> CountDependenciesAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        var documents = await _dbContext.Documents
            .AsNoTracking()
            .CountAsync(document => document.CategoryId == categoryId, cancellationToken);

        var routingRules = await _dbContext.ApprovalRoutingRules
            .AsNoTracking()
            .CountAsync(rule => rule.CategoryId == categoryId, cancellationToken);

        return documents + routingRules;
    }

    public async Task AddAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Categories.Add(category);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException(
                "The category could not be saved. A category with this name may already exist in the department.");
        }
    }

    public async Task DeleteAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Categories.Remove(category);
        await SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<CategoryListEntry>> BuildEntriesAsync(
        IReadOnlyCollection<Category> categories,
        CancellationToken cancellationToken)
    {
        if (categories.Count == 0)
        {
            return Array.Empty<CategoryListEntry>();
        }

        var categoryIds = categories.Select(category => category.CategoryId).ToArray();

        var documentCounts = await _dbContext.Documents
            .AsNoTracking()
            .Where(document => categoryIds.Contains(document.CategoryId))
            .GroupBy(document => document.CategoryId)
            .Select(group => new { CategoryId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(
                item => item.CategoryId,
                item => item.Count,
                cancellationToken);

        return categories
            .Select(category => new CategoryListEntry(
                category,
                category.Department?.DepartmentName ?? string.Empty,
                category.CreatedByUser?.FullName ?? string.Empty,
                documentCounts.GetValueOrDefault(category.CategoryId)))
            .ToArray();
    }
}
