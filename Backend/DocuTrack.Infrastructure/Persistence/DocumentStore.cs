using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class DocumentStore : IDocumentStore
{
    private readonly DocuTrackDbContext _dbContext;

    public DocumentStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DocumentListEntry>> ListAsync(
        string? search,
        int? departmentId,
        int? categoryId,
        string? status,
        bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Documents
            .AsNoTracking()
            .Include(document => document.Department)
            .Include(document => document.Category)
            .Include(document => document.CreatedByUser)
            .Include(document => document.Versions)
            .Include(document => document.ApprovalRequests)
            .AsQueryable();

        if (!includeArchived)
        {
            query = query.Where(document => document.Status != "Archived");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(document =>
                document.Title.ToLower().Contains(term) ||
                document.ReferenceNo.ToLower().Contains(term) ||
                (document.Description != null && document.Description.ToLower().Contains(term)) ||
                document.Category.CategoryName.ToLower().Contains(term) ||
                document.CreatedByUser.FullName.ToLower().Contains(term));
        }

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(document => document.DepartmentId == scopedDepartmentId);
        }

        if (categoryId is int scopedCategoryId)
        {
            query = query.Where(document => document.CategoryId == scopedCategoryId);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(document => document.Status == status);
        }

        var documents = await query
            .OrderByDescending(document => document.UpdatedAt)
            .ThenBy(document => document.Title)
            .ToListAsync(cancellationToken);

        return documents.Select(document =>
        {
            var latest = document.Versions
                .OrderByDescending(version => version.VersionNumber)
                .FirstOrDefault();

            return new DocumentListEntry(
                document,
                document.Department?.DepartmentName ?? string.Empty,
                document.Category?.CategoryName ?? string.Empty,
                document.CreatedByUser?.FullName ?? string.Empty,
                document.Versions.Count,
                latest);
        }).ToArray();
    }

    public async Task<DocumentDetailEntry?> GetDetailAsync(
        int documentId,
        CancellationToken cancellationToken = default)
    {
        var document = await _dbContext.Documents
            .AsNoTracking()
            .Include(item => item.Department)
            .Include(item => item.Category)
            .Include(item => item.CreatedByUser)
            .Include(item => item.Versions)
                .ThenInclude(version => version.UploadedByUser)
            .Include(item => item.ApprovalRequests)
                .ThenInclude(request => request.AssignedApproverUser)
            .Include(item => item.ApprovalRequests)
                .ThenInclude(request => request.SubmittedByUser)
            .Include(item => item.ApprovalRequests)
                .ThenInclude(request => request.ApprovalActions)
                    .ThenInclude(action => action.ActedByUser)
            .Include(item => item.ArchiveRecords)
                .ThenInclude(record => record.ArchivedByUser)
            .Include(item => item.ArchiveRecords)
                .ThenInclude(record => record.Version)
            .SingleOrDefaultAsync(item => item.DocumentId == documentId, cancellationToken);

        if (document is null)
        {
            return null;
        }

        return new DocumentDetailEntry(
            document,
            document.Department?.DepartmentName ?? string.Empty,
            document.Category?.CategoryName ?? string.Empty,
            document.CreatedByUser?.FullName ?? string.Empty,
            document.Versions.OrderByDescending(version => version.VersionNumber).ToArray(),
            document.ApprovalRequests.OrderByDescending(request => request.SubmissionDate).ToArray(),
            document.ArchiveRecords.OrderByDescending(record => record.ArchiveDate).ToArray());
    }

    public Task<Document?> GetForUpdateAsync(
        int documentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Documents
            .Include(document => document.Department)
            .Include(document => document.Category)
            .Include(document => document.CreatedByUser)
            .Include(document => document.Versions)
            .SingleOrDefaultAsync(document => document.DocumentId == documentId, cancellationToken);
    }

    public Task<Category?> GetCategoryAsync(
        int categoryId,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Categories
            .AsNoTracking()
            .SingleOrDefaultAsync(
                category => category.CategoryId == categoryId &&
                    category.DepartmentId == departmentId,
                cancellationToken);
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

    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories
            .AsNoTracking()
            .Where(category => category.DepartmentId == departmentId)
            .OrderBy(category => category.CategoryName)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ReferenceExistsAsync(
        int departmentId,
        string referenceNo,
        int? excludeDocumentId,
        CancellationToken cancellationToken = default)
    {
        var normalized = referenceNo.Trim().ToLowerInvariant();
        var query = _dbContext.Documents
            .AsNoTracking()
            .Where(document =>
                document.DepartmentId == departmentId &&
                document.ReferenceNo.ToLower() == normalized);

        if (excludeDocumentId is int excluded)
        {
            query = query.Where(document => document.DocumentId != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public Task<DocumentVersion?> GetVersionAsync(
        int versionId,
        int documentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DocumentVersions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                version => version.VersionId == versionId && version.DocumentId == documentId,
                cancellationToken);
    }

    public async Task AddAsync(
        Document document,
        DocumentVersion firstVersion,
        CancellationToken cancellationToken = default)
    {
        document.Versions.Add(firstVersion);
        _dbContext.Documents.Add(document);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task AddVersionAsync(
        DocumentVersion version,
        CancellationToken cancellationToken = default)
    {
        var document = await _dbContext.Documents
            .SingleAsync(item => item.DocumentId == version.DocumentId, cancellationToken);

        _dbContext.DocumentVersions.Add(version);
        document.UpdatedAt = DateTime.UtcNow;
        await SaveChangesAsync(cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            throw new InvalidOperationException(
                "The document could not be saved. Its reference number may already exist in the department.",
                exception);
        }
    }
}
