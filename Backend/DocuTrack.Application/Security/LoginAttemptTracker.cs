using System.Collections.Concurrent;

namespace DocuTrack.Application.Security;

public interface ILoginAttemptTracker
{
    Task<LoginAttemptReservation> BeginAttemptAsync(
        string normalizedEmail,
        string? clientIp,
        CancellationToken cancellationToken = default);

    Task RecordFailureAsync(
        LoginAttemptReservation reservation,
        int? userId,
        CancellationToken cancellationToken = default);

    Task RecordSuccessAsync(
        LoginAttemptReservation reservation,
        int userId,
        CancellationToken cancellationToken = default);
}

/// <param name="RetryAfterSeconds">
/// For capacity rejections this is advisory only; it does not guarantee capacity will be available after that interval.
/// </param>
public sealed record LoginAttemptReservation(Guid? Id, bool IsBlocked, int RetryAfterSeconds);

/// <summary>
/// Development sliding-window brute-force protection with periodic expiration of stale keys.
/// </summary>
public sealed class LoginAttemptTracker : ILoginAttemptTracker
{
    private const int MaxEmailFailures = 5;
    private const int MaxIpFailures = 20;
    private static readonly TimeSpan EmailWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IpWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan KeyRetention = EmailWindow + LockoutDuration;
    private const int MaxTrackedKeys = 100_000;
    private const int MaxPendingReservations = 1_024;
    private const int CapacityRetryAfterAdvisorySeconds = 30;

    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, AttemptBucket> _emailAttempts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, AttemptBucket> _ipAttempts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, (AttemptBucket Email, AttemptBucket? Ip)> _pendingAttempts = [];
    private readonly object _reservationGate = new();
    private readonly object _maintenanceGate = new();
    private int _operations;

    public LoginAttemptTracker(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public Task<LoginAttemptReservation> BeginAttemptAsync(
        string normalizedEmail,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        lock (_reservationGate)
        {
            RunMaintenanceOccasionally(now);

            _emailAttempts.TryGetValue(normalizedEmail, out var emailBucket);
            AttemptBucket? ipBucket = null;
            if (!string.IsNullOrWhiteSpace(clientIp))
            {
                _ipAttempts.TryGetValue(clientIp, out ipBucket);
            }

            var retry = emailBucket?.GetRemainingLockoutSeconds(now) ?? 0;
            if (retry == 0 && ipBucket is not null)
            {
                retry = ipBucket.GetRemainingLockoutSeconds(now);
            }

            if (retry > 0)
            {
                return Task.FromResult(new LoginAttemptReservation(null, true, retry));
            }

            if (!HasCapacityForReservation(normalizedEmail, clientIp))
            {
                return Task.FromResult(new LoginAttemptReservation(
                    null,
                    true,
                    CapacityRetryAfterAdvisorySeconds));
            }

            emailBucket ??= _emailAttempts.GetOrAdd(normalizedEmail, _ => new AttemptBucket());
            if (ipBucket is null && !string.IsNullOrWhiteSpace(clientIp))
            {
                ipBucket = _ipAttempts.GetOrAdd(clientIp, _ => new AttemptBucket());
            }

            var id = Guid.NewGuid();
            emailBucket.Reserve(id, now, EmailWindow, MaxEmailFailures, LockoutDuration);
            ipBucket?.Reserve(id, now, IpWindow, MaxIpFailures, LockoutDuration);
            _pendingAttempts.Add(id, (emailBucket, ipBucket));
            return Task.FromResult(new LoginAttemptReservation(id, false, 0));
        }
    }

    public Task RecordFailureAsync(
        LoginAttemptReservation reservation,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        lock (_reservationGate)
        {
            RunMaintenanceOccasionally(now);
            var pending = TakeReservation(reservation);
            pending.Email.CompleteFailure(reservation.Id!.Value, now, EmailWindow, MaxEmailFailures, LockoutDuration);
            pending.Ip?.CompleteFailure(reservation.Id.Value, now, IpWindow, MaxIpFailures, LockoutDuration);
        }

        return Task.CompletedTask;
    }

    public Task RecordSuccessAsync(
        LoginAttemptReservation reservation,
        int userId,
        CancellationToken cancellationToken = default)
    {
        lock (_reservationGate)
        {
            var pending = TakeReservation(reservation);
            pending.Email.CompleteSuccess(
                reservation.Id!.Value,
                resetFailures: true,
                maxFailures: MaxEmailFailures);
            pending.Ip?.CompleteSuccess(
                reservation.Id.Value,
                resetFailures: false,
                maxFailures: MaxIpFailures);
        }

        return Task.CompletedTask;
    }

    private (AttemptBucket Email, AttemptBucket? Ip) TakeReservation(LoginAttemptReservation reservation)
    {
        if (reservation.IsBlocked ||
            reservation.Id is not Guid id ||
            !_pendingAttempts.Remove(id, out var pending))
        {
            throw new InvalidOperationException("The login attempt reservation is invalid or already completed.");
        }

        return pending;
    }

    private bool HasCapacityForReservation(string normalizedEmail, string? clientIp)
    {
        if (_pendingAttempts.Count >= MaxPendingReservations)
        {
            return false;
        }

        var additionalKeys = _emailAttempts.ContainsKey(normalizedEmail) ? 0 : 1;
        if (!string.IsNullOrWhiteSpace(clientIp) && !_ipAttempts.ContainsKey(clientIp))
        {
            additionalKeys++;
        }

        return _emailAttempts.Count + _ipAttempts.Count + additionalKeys <= MaxTrackedKeys;
    }

    private void RunMaintenanceOccasionally(DateTimeOffset now)
    {
        var operation = Interlocked.Increment(ref _operations);
        if ((operation & 255) != 0)
        {
            return;
        }

        lock (_maintenanceGate)
        {
            foreach (var pair in _emailAttempts)
            {
                if (pair.Value.IsExpired(now, KeyRetention))
                {
                    _emailAttempts.TryRemove(pair.Key, out _);
                }
            }

            foreach (var pair in _ipAttempts)
            {
                if (pair.Value.IsExpired(now, KeyRetention))
                {
                    _ipAttempts.TryRemove(pair.Key, out _);
                }
            }
        }
    }

    private sealed class AttemptBucket
    {
        private readonly object _gate = new();
        private readonly Queue<DateTimeOffset> _failures = new();
        private readonly Dictionary<Guid, DateTimeOffset> _pending = [];
        private DateTimeOffset? _lockedUntilUtc;
        private DateTimeOffset _lastFailureUtc;

        public DateTimeOffset LastFailureUtc
        {
            get
            {
                lock (_gate)
                {
                    return _lastFailureUtc;
                }
            }
        }

        public bool IsExpired(DateTimeOffset now, TimeSpan retention)
        {
            lock (_gate)
            {
                return _pending.Count == 0 &&
                    (_lastFailureUtc == default || now - _lastFailureUtc > retention);
            }
        }

        public int GetRemainingLockoutSeconds(DateTimeOffset now)
        {
            lock (_gate)
            {
                if (_lockedUntilUtc.HasValue && _lockedUntilUtc.Value > now)
                {
                    return (int)Math.Ceiling((_lockedUntilUtc.Value - now).TotalSeconds);
                }

                return 0;
            }
        }

        public void Reserve(
            Guid id,
            DateTimeOffset now,
            TimeSpan window,
            int maxFailures,
            TimeSpan lockoutDuration)
        {
            lock (_gate)
            {
                PruneFailures(now, window);
                _pending.Add(id, now);
                _lastFailureUtc = now;

                if (_failures.Count + _pending.Count >= maxFailures)
                {
                    _lockedUntilUtc = now.Add(lockoutDuration);
                }
            }
        }

        public void CompleteFailure(
            Guid id,
            DateTimeOffset now,
            TimeSpan window,
            int maxFailures,
            TimeSpan lockoutDuration)
        {
            lock (_gate)
            {
                _pending.Remove(id);
                PruneFailures(now, window);
                _failures.Enqueue(now);
                _lastFailureUtc = now;

                if (_failures.Count + _pending.Count >= maxFailures)
                {
                    _lockedUntilUtc = now.Add(lockoutDuration);
                }
            }
        }

        public void CompleteSuccess(Guid id, bool resetFailures, int maxFailures)
        {
            lock (_gate)
            {
                _pending.Remove(id);
                if (resetFailures)
                {
                    _failures.Clear();
                    _lockedUntilUtc = null;
                }
                else if (_failures.Count + _pending.Count < maxFailures)
                {
                    _lockedUntilUtc = null;
                }

                _lastFailureUtc = _pending.Count == 0
                    ? _failures.LastOrDefault()
                    : _pending.Values.Max();
            }
        }

        private void PruneFailures(DateTimeOffset now, TimeSpan window)
        {
            if (_lockedUntilUtc.HasValue && _lockedUntilUtc.Value <= now)
            {
                _lockedUntilUtc = null;
            }

            while (_failures.Count > 0 && now - _failures.Peek() > window)
            {
                _failures.Dequeue();
            }
        }
    }
}
