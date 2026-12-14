using DocuTrack.Application.Security;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;
using DocuTrack.Shared.Models.Backup;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Super Admin-only development database backup and restore verification.
/// The backup service itself restricts operations to DocuTrack_Development.
/// </summary>
[ApiController]
[Authorize]
[Route("api/backup")]
public sealed class BackupController : ControllerBase
{
    private readonly IDatabaseBackupService _backupService;
    private readonly IActivityAuditStore _auditStore;

    public BackupController(
        IDatabaseBackupService backupService,
        IActivityAuditStore auditStore)
    {
        _backupService = backupService;
        _auditStore = auditStore;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BackupFileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<BackupFileDto>>> List(
        CancellationToken cancellationToken)
    {
        EnsureSuperAdmin();
        var backups = await _backupService.ListBackupsAsync(cancellationToken);
        return Ok(backups.Select(ToDto).ToArray());
    }

    [HttpPost]
    [ProducesResponseType(typeof(BackupResultDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<BackupResultDto>> Create(
        CancellationToken cancellationToken)
    {
        var actor = EnsureSuperAdmin();
        try
        {
            var backup = await _backupService.CreateBackupAsync(cancellationToken);
            await _auditStore.WriteAsync(
                actor.UserId,
                ActivityTypes.DatabaseBackupCreated,
                $"Created database backup '{backup.FileName}' ({backup.SizeBytes} bytes).",
                cancellationToken);

            return CreatedAtAction(nameof(List), null, new BackupResultDto
            {
                FileName = backup.FileName,
                SizeBytes = backup.SizeBytes,
                CreatedAtUtc = backup.CreatedAtUtc,
                Message = "Backup created and verified as a non-empty file."
            });
        }
        catch (Exception exception)
        {
            await _auditStore.WriteAsync(
                actor.UserId,
                ActivityTypes.DatabaseBackupFailed,
                "Database backup failed: " + exception.Message,
                CancellationToken.None);
            throw;
        }
    }

    [HttpPost("verify-restore")]
    [ProducesResponseType(typeof(RestoreVerificationResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<RestoreVerificationResultDto>> VerifyRestore(
        CancellationToken cancellationToken)
    {
        var actor = EnsureSuperAdmin();
        var result = await _backupService.VerifyLatestRestoreAsync(cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.DatabaseRestoreVerified,
            $"Verified restore of the latest backup into '{result.TargetDatabase}': {result.Message}",
            cancellationToken);

        return Ok(new RestoreVerificationResultDto
        {
            TargetDatabase = result.TargetDatabase,
            Succeeded = result.Succeeded,
            TableCount = result.TableCount,
            UserCount = result.UserCount,
            DocumentCount = result.DocumentCount,
            Message = result.Message
        });
    }

    private CurrentUserContext EnsureSuperAdmin()
    {
        var actor = HttpContext.Items.TryGetValue(CurrentUserContextMiddleware.ContextItemKey, out var value)
            ? value as CurrentUserContext
            : null;

        if (actor is null)
        {
            throw new AuthenticationFailedException();
        }

        if (!actor.IsSuperAdmin)
        {
            throw new ForbiddenAccessException("Only a Super Admin can manage database backups.");
        }

        return actor;
    }

    private static BackupFileDto ToDto(BackupInfo backup) => new()
    {
        FileName = backup.FileName,
        SizeBytes = backup.SizeBytes,
        CreatedAtUtc = backup.CreatedAtUtc
    };
}
