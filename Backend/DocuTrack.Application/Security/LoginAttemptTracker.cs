using System.Collections.Concurrent;

namespace DocuTrack.Application.Security;

public interface ILoginAttemptTracker
{
    (bool IsBlocked, int RetryAfterSeconds) CheckBlocked(string normalizedEmail, string? clientIp);
    void RecordFailure(string normalizedEmail, string? clientIp);
    void RecordSuccess(string normalizedEmail);
}

/// <summary>
/// Sliding-window in-memory brute-force protection for authentication attempts.
/// </summary>
public sealed class LoginAttemptTracker : ILoginAttemptTracker
{
    private const int MaxEmailFailures = 5;
    private const int MaxIpFailures = 20;
    private static readonly TimeSpan EmailWindow = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan IpWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly TimeProvider _timeProvider;
    private readonly ConcurrentDictionary<string, AttemptBucket> _emailAttempts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, AttemptBucket> _ipAttempts = new(StringComparer.OrdinalIgnoreCase);

    public LoginAttemptTracker(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public (bool IsBlocked, int RetryAfterSeconds) CheckBlocked(string normalizedEmail, string? clientIp)
    {
        var now = _timeProvider.GetUtcNow();

        if (_emailAttempts.TryGetValue(normalizedEmail, out var emailBucket))
        {
            var retry = emailBucket.GetRemainingLockoutSeconds(now);
            if (retry > 0)
            {
                return (true, retry);
            }
        }

        if (!string.IsNullOrWhiteSpace(clientIp) &&
            _ipAttempts.TryGetValue(clientIp, out var ipBucket))
        {
            var retry = ipBucket.GetRemainingLockoutSeconds(now);
            if (retry > 0)
            {
                return (true, retry);
            }
        }

        return (false, 0);
    }

    public void RecordFailure(string normalizedEmail, string? clientIp)
    {
        var now = _timeProvider.GetUtcNow();

        var emailBucket = _emailAttempts.GetOrAdd(normalizedEmail, _ => new AttemptBucket());
        emailBucket.RegisterFailure(now, EmailWindow, MaxEmailFailures, LockoutDuration);

        if (!string.IsNullOrWhiteSpace(clientIp))
        {
            var ipBucket = _ipAttempts.GetOrAdd(clientIp, _ => new AttemptBucket());
            ipBucket.RegisterFailure(now, IpWindow, MaxIpFailures, LockoutDuration);
        }
    }

    public void RecordSuccess(string normalizedEmail)
    {
        _emailAttempts.TryRemove(normalizedEmail, out _);
    }

    private sealed class AttemptBucket
    {
        private readonly object _gate = new();
        private readonly Queue<DateTimeOffset> _failures = new();
        private DateTimeOffset? _lockedUntilUtc;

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

        public void RegisterFailure(
            DateTimeOffset now,
            TimeSpan window,
            int maxFailures,
            TimeSpan lockoutDuration)
        {
            lock (_gate)
            {
                if (_lockedUntilUtc.HasValue && _lockedUntilUtc.Value <= now)
                {
                    _lockedUntilUtc = null;
                    _failures.Clear();
                }

                while (_failures.Count > 0 && now - _failures.Peek() > window)
                {
                    _failures.Dequeue();
                }

                _failures.Enqueue(now);

                if (_failures.Count >= maxFailures)
                {
                    _lockedUntilUtc = now.Add(lockoutDuration);
                }
            }
        }
    }
}
