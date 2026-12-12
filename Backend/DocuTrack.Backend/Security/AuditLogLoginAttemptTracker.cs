using System.Security.Cryptography;
using System.Data;
using System.Text;
using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Infrastructure.Persistence;
using DocuTrack.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace DocuTrack.Backend.Security;

public sealed class AuditLogLoginAttemptTracker : ILoginAttemptTracker
{
    private const int MaxEmailFailures = 5;
    private const int MaxIpFailures = 20;
    private static readonly TimeSpan EmailWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IpWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private readonly DocuTrackDbContext _dbContext;
    private readonly TimeProvider _timeProvider;
    private readonly byte[] _fingerprintKey;

    public AuditLogLoginAttemptTracker(
        DocuTrackDbContext dbContext,
        IOptions<JwtOptions> jwtOptions,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
        _fingerprintKey = HMACSHA256.HashData(
            jwtOptions.Value.GetSigningKeyBytes(),
            Encoding.UTF8.GetBytes("DocuTrack login attempt fingerprint v1"));
    }

    public async Task<LoginAttemptReservation> BeginAttemptAsync(
        string normalizedEmail,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var emailFingerprint = Fingerprint("email", normalizedEmail);
        var ipFingerprint = string.IsNullOrWhiteSpace(clientIp)
            ? null
            : Fingerprint("ip", clientIp.Trim());
        IDbContextTransaction? transaction = null;
        try
        {
            if (_dbContext.Database.ProviderName == "Microsoft.EntityFrameworkCore.SqlServer")
            {
                transaction = await _dbContext.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);
                await AcquireSqlApplicationLockAsync(
                    $"DocuTrack.LoginThrottle.v1.email.{emailFingerprint}",
                    transaction,
                    cancellationToken);
                if (ipFingerprint is not null)
                {
                    await AcquireSqlApplicationLockAsync(
                        $"DocuTrack.LoginThrottle.v1.ip.{ipFingerprint}",
                        transaction,
                        cancellationToken);
                }
            }
            else if (_dbContext.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory")
            {
                throw new InvalidOperationException(
                    "Shared login throttling requires SQL Server application locks.");
            }

            var emailMarker = $"throttle:v1:e={emailFingerprint};";
            var emailEvents = await _dbContext.ActivityLogs
                .AsNoTracking()
                .Where(entry =>
                    entry.ActivityDate >= now - EmailWindow &&
                    entry.ActivityType == ActivityTypes.LoginAttemptTracked &&
                    entry.ActivityDetails != null &&
                    entry.ActivityDetails.StartsWith(emailMarker))
                .OrderByDescending(entry => entry.ActivityDate)
                .Select(entry => new AttemptEvent(entry.ActivityDetails!, entry.ActivityDate))
                .ToListAsync(cancellationToken);

            var emailFailureCount = 0;
            DateTime? latestEmailFailure = null;
            foreach (var entry in emailEvents)
            {
                if (entry.Details.EndsWith(";result=success", StringComparison.Ordinal))
                {
                    break;
                }

                if (entry.Details.EndsWith(";result=failure", StringComparison.Ordinal) ||
                    entry.Details.EndsWith(";result=started", StringComparison.Ordinal))
                {
                    emailFailureCount++;
                    latestEmailFailure ??= entry.ActivityDate;
                }
            }

            var retrySeconds = GetRetryAfterSeconds(emailFailureCount, MaxEmailFailures, latestEmailFailure, now);
            if (ipFingerprint is not null)
            {
                var ipFailureMarker = $";ip={ipFingerprint};result=failure";
                var ipStartedMarker = $";ip={ipFingerprint};result=started";
                var ipEvents = await _dbContext.ActivityLogs
                    .AsNoTracking()
                    .Where(entry =>
                        entry.ActivityType == ActivityTypes.LoginAttemptTracked &&
                        entry.ActivityDate >= now - IpWindow &&
                        entry.ActivityDetails != null &&
                        (entry.ActivityDetails.EndsWith(ipFailureMarker) ||
                         entry.ActivityDetails.EndsWith(ipStartedMarker)))
                    .Select(entry => entry.ActivityDate)
                    .ToListAsync(cancellationToken);

                if (ipEvents.Count > 0)
                {
                    retrySeconds = Math.Max(
                        retrySeconds,
                        GetRetryAfterSeconds(ipEvents.Count, MaxIpFailures, ipEvents.Max(), now));
                }
            }

            if (retrySeconds > 0)
            {
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return new LoginAttemptReservation(null, true, retrySeconds);
            }

            var reservationId = Guid.NewGuid();
            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                ActivityType = ActivityTypes.LoginAttemptTracked,
                ActivityDetails = CreateFingerprintDetails(
                    emailFingerprint,
                    ipFingerprint,
                    reservationId,
                    "started"),
                ActivityDate = now
            });
            await _dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return new LoginAttemptReservation(reservationId, false, 0);
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public Task RecordFailureAsync(
        LoginAttemptReservation reservation,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        return CompleteAttemptAsync(reservation, userId, "failure", cancellationToken);
    }

    public Task RecordSuccessAsync(
        LoginAttemptReservation reservation,
        int userId,
        CancellationToken cancellationToken = default)
    {
        return CompleteAttemptAsync(reservation, userId, "success", cancellationToken);
    }

    private async Task CompleteAttemptAsync(
        LoginAttemptReservation reservation,
        int? userId,
        string result,
        CancellationToken cancellationToken)
    {
        if (reservation.IsBlocked || reservation.Id is not Guid reservationId)
        {
            throw new InvalidOperationException("A blocked login attempt cannot be completed.");
        }

        var startedMarker = $";attempt={reservationId:N};result=started";
        var attempt = await _dbContext.ActivityLogs
            .SingleOrDefaultAsync(entry =>
                entry.ActivityType == ActivityTypes.LoginAttemptTracked &&
                entry.ActivityDetails != null &&
                entry.ActivityDetails.Contains(startedMarker),
                cancellationToken);
        if (attempt?.ActivityDetails is null)
        {
            throw new InvalidOperationException("The login attempt reservation was not found.");
        }

        attempt.ActivityDetails = attempt.ActivityDetails.Replace(
            ";result=started",
            $";result={result}",
            StringComparison.Ordinal);
        attempt.ActivityDate = _timeProvider.GetUtcNow().UtcDateTime;
        attempt.UserId = userId;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task AcquireSqlApplicationLockAsync(
        string resource,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        var connection = _dbContext.Database.GetDbConnection();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock
                @Resource = @resource,
                @LockMode = N'Exclusive',
                @LockOwner = N'Transaction',
                @LockTimeout = 10000;
            SELECT @lockResult;
            """;
        var resourceParameter = command.CreateParameter();
        resourceParameter.ParameterName = "@resource";
        resourceParameter.DbType = DbType.String;
        resourceParameter.Value = resource;
        command.Parameters.Add(resourceParameter);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null || Convert.ToInt32(result) < 0)
        {
            throw new InvalidOperationException("Could not acquire the shared login-throttle lock.");
        }
    }

    private static string CreateFingerprintDetails(
        string emailFingerprint,
        string? ipFingerprint,
        Guid reservationId,
        string result)
    {
        return $"throttle:v1:e={emailFingerprint};ip={ipFingerprint ?? "-"};attempt={reservationId:N};result={result}";
    }

    private string Fingerprint(string purpose, string value)
    {
        var bytes = HMACSHA256.HashData(
            _fingerprintKey,
            Encoding.UTF8.GetBytes($"{purpose}\0{value}"));
        return Convert.ToHexString(bytes);
    }

    private static int GetRetryAfterSeconds(
        int failureCount,
        int maxFailures,
        DateTime? latestFailure,
        DateTime now)
    {
        if (failureCount < maxFailures || latestFailure is null)
        {
            return 0;
        }

        var remaining = latestFailure.Value.Add(LockoutDuration) - now;
        return remaining > TimeSpan.Zero ? (int)Math.Ceiling(remaining.TotalSeconds) : 0;
    }

    private sealed record AttemptEvent(string Details, DateTime ActivityDate);
}
