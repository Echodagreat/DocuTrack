using System.Data;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class ArchiveStore : IArchiveStore
{
    private readonly DocuTrackDbContext _dbContext;

    public ArchiveStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ArchiveListEntry>> ListAsync(
        string? search,
        int? departmentId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.ArchiveRecords
            .AsNoTracking()
            .Include(record => record.Document)
                .ThenInclude(document => document.Department)
            .Include(record => record.Document)
                .ThenInclude(document => document.Category)
            .Include(record => record.Version)
            .Include(record => record.ArchivedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(record =>
                record.Document.Title.ToLower().Contains(term) ||
                record.Document.ReferenceNo.ToLower().Contains(term) ||
                record.Document.Category.CategoryName.ToLower().Contains(term) ||
                record.ArchivedByUser.FullName.ToLower().Contains(term) ||
                record.ArchiveReason.ToLower().Contains(term));
        }

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(record => record.Document.DepartmentId == scopedDepartmentId);
        }

        if (fromDate is DateOnly from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(record => record.ArchiveDate >= fromUtc);
        }

        if (toDate is DateOnly to)
        {
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(record => record.ArchiveDate < toUtc);
        }

        var records = await query
            .OrderByDescending(record => record.ArchiveDate)
            .ToListAsync(cancellationToken);

        return records.Select(record => new ArchiveListEntry(
            record,
            record.Document,
            record.Version,
            record.Document?.Department?.DepartmentName ?? string.Empty,
            record.Document?.Category?.CategoryName ?? string.Empty,
            record.ArchivedByUser?.FullName ?? string.Empty)).ToArray();
    }

    public Task<Document?> GetDocumentForArchiveAsync(
        int documentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Documents
            .Include(document => document.Department)
            .Include(document => document.Category)
            .Include(document => document.CreatedByUser)
            .Include(document => document.Versions)
            .Include(document => document.ArchiveRecords)
            .SingleOrDefaultAsync(document => document.DocumentId == documentId, cancellationToken);
    }

    public async Task ArchiveAsync(
        Document document,
        int versionId,
        ArchiveRecord archiveRecord,
        int actorUserId,
        string auditDetails,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var trackedDocument = await _dbContext.Documents
                .Include(item => item.ArchiveRecords)
                .SingleOrDefaultAsync(item => item.DocumentId == document.DocumentId, cancellationToken)
                ?? throw new KeyNotFoundException("Document was not found.");

            if (trackedDocument.Status == DocumentStatuses.Archived)
            {
                throw new DomainValidationException("This document is already archived.");
            }

            if (trackedDocument.Status != DocumentStatuses.Approved)
            {
                throw new DomainValidationException("Only an approved document can be archived.");
            }

            var versionExists = await _dbContext.DocumentVersions
                .AsNoTracking()
                .AnyAsync(
                    version => version.VersionId == versionId && version.DocumentId == document.DocumentId,
                    cancellationToken);
            if (!versionExists)
            {
                throw new DomainValidationException("The selected document version was not found.");
            }

            trackedDocument.Status = DocumentStatuses.Archived;
            trackedDocument.UpdatedAt = DateTime.UtcNow;
            _dbContext.ArchiveRecords.Add(archiveRecord);

            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                UserId = actorUserId,
                ActivityType = ActivityTypes.DocumentArchived,
                ActivityDetails = auditDetails.Length <= 500 ? auditDetails : auditDetails[..500],
                ActivityDate = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
