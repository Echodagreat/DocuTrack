using DocuTrack.Application.Security;
using DocuTrack.Backend.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Infrastructure.Persistence;
using DocuTrack.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace DocuTrack.Security.Tests;

public sealed class PersistenceAndThrottleTests
{
    [Fact]
    public async Task UserAuthStoreLoadsDepartmentAndPersistedRoleAssignments()
    {
        var options = CreateDatabaseOptions(Guid.NewGuid().ToString(), new InMemoryDatabaseRoot());
        await using var dbContext = new DocuTrackDbContext(options);
        var department = new Department
        {
            DepartmentId = 8,
            DepartmentName = "Operations",
            DepartmentStatus = DepartmentStatuses.Active
        };
        var role = new Role
        {
            RoleId = 3,
            RoleName = RoleNames.DepartmentUser,
            RoleScope = RoleScopes.Department
        };
        var user = new User
        {
            UserId = 17,
            DepartmentId = department.DepartmentId,
            ScopeDepartmentKey = department.DepartmentId,
            FullName = "Staff Member",
            Email = "staff@example.test",
            PasswordHash = "stored-hash",
            AccountStatus = AccountStatuses.Active,
            Department = department
        };
        dbContext.Departments.Add(department);
        dbContext.Roles.Add(role);
        dbContext.Users.Add(user);
        dbContext.UserRoleAssignments.Add(new UserRoleAssignment
        {
            AssignmentId = 1,
            UserId = user.UserId,
            RoleId = role.RoleId,
            DepartmentId = department.DepartmentId,
            ScopeDepartmentKey = department.DepartmentId,
            AssignmentScope = RoleScopes.Department,
            AssignedAt = DateTime.UtcNow,
            User = user,
            Role = role,
            Department = department
        });
        await dbContext.SaveChangesAsync();

        var loadedUser = await new UserAuthStore(dbContext)
            .GetByEmailWithAccessAsync("staff@example.test");

        Assert.NotNull(loadedUser);
        Assert.Equal("Operations", loadedUser.Department?.DepartmentName);
        Assert.Equal(DepartmentStatuses.Active, loadedUser.Department?.DepartmentStatus);
        var assignment = Assert.Single(loadedUser.RoleAssignments);
        Assert.Equal(RoleNames.DepartmentUser, assignment.Role.RoleName);
        Assert.Equal(8, assignment.DepartmentId);
    }

    [Fact]
    public async Task UserAuthStorePreventsDuplicateBootstrapEmailAndSuperAdminAssignment()
    {
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var dbContext = new DocuTrackDbContext(options);
        var role = new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.System
        };
        var existingAdmin = new User
        {
            UserId = 1,
            DepartmentId = null,
            ScopeDepartmentKey = DepartmentScopeKeys.System,
            FullName = "Existing Admin",
            Email = "existing@example.test",
            PasswordHash = "stored-hash",
            AccountStatus = AccountStatuses.Active
        };
        dbContext.Roles.Add(role);
        dbContext.Users.Add(existingAdmin);
        await dbContext.SaveChangesAsync();
        var store = new UserAuthStore(dbContext);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateSuperAdminAsync(
                "Another Admin",
                "existing@example.test",
                "new-hash",
                role.RoleId));
        Assert.Single(dbContext.Users);

        dbContext.UserRoleAssignments.Add(new UserRoleAssignment
        {
            AssignmentId = 1,
            UserId = existingAdmin.UserId,
            RoleId = role.RoleId,
            DepartmentId = null,
            ScopeDepartmentKey = DepartmentScopeKeys.System,
            AssignmentScope = RoleScopes.System,
            AssignedBy = null
        });
        await dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.CreateSuperAdminAsync(
                "Another Admin",
                "another@example.test",
                "new-hash",
                role.RoleId));
        Assert.Single(dbContext.Users);
    }

    [Fact]
    public async Task UserAuthStoreCreatesSuperAdminWithSystemScope()
    {
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var dbContext = new DocuTrackDbContext(options);
        var role = new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.System
        };
        dbContext.Roles.Add(role);
        await dbContext.SaveChangesAsync();

        var created = await new UserAuthStore(dbContext).CreateSuperAdminAsync(
            "System Administrator",
            "system@example.test",
            "stored-hash",
            role.RoleId);

        Assert.Null(created.DepartmentId);
        Assert.Equal(DepartmentScopeKeys.System, created.ScopeDepartmentKey);
        var assignment = Assert.Single(await dbContext.UserRoleAssignments.ToListAsync());
        Assert.Equal(created.UserId, assignment.UserId);
        Assert.Null(assignment.DepartmentId);
        Assert.Equal(DepartmentScopeKeys.System, assignment.ScopeDepartmentKey);
        Assert.Equal(RoleScopes.System, assignment.AssignmentScope);
    }

    [Fact]
    public async Task UserAuthStoreDoesNotPersistUserWhenAssignmentSaveFails()
    {
        var interceptor = new FailRoleAssignmentSaveInterceptor();
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .AddInterceptors(interceptor)
            .Options;
        await using var dbContext = new DocuTrackDbContext(options);
        dbContext.Roles.Add(new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.System
        });
        await dbContext.SaveChangesAsync();

        interceptor.FailRoleAssignmentSave = true;
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            new UserAuthStore(dbContext).CreateSuperAdminAsync(
                "System Administrator",
                "system@example.test",
                "stored-hash",
                1));

        dbContext.ChangeTracker.Clear();
        Assert.Empty(await dbContext.Users.AsNoTracking().ToListAsync());
        Assert.Empty(await dbContext.UserRoleAssignments.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task UserAuthStoreRejectsSuperAdminRoleWithDepartmentScope()
    {
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        await using var dbContext = new DocuTrackDbContext(options);
        var role = new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.Department
        };
        dbContext.Roles.Add(role);
        await dbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new UserAuthStore(dbContext).CreateSuperAdminAsync(
                "System Administrator",
                "system@example.test",
                "stored-hash",
                role.RoleId));

        Assert.Empty(await dbContext.Users.ToListAsync());
        Assert.Empty(await dbContext.UserRoleAssignments.ToListAsync());
    }

    [Fact]
    public async Task ActivityAuditStorePersistsTokenRevocationAndCredentialChangeMarkers()
    {
        var options = CreateDatabaseOptions(Guid.NewGuid().ToString(), new InMemoryDatabaseRoot());
        await using var dbContext = new DocuTrackDbContext(options);
        dbContext.Users.Add(new User
        {
            UserId = 12,
            DepartmentId = null,
            ScopeDepartmentKey = DepartmentScopeKeys.System,
            FullName = "Test User",
            Email = "test@example.test",
            PasswordHash = "stored-hash",
            AccountStatus = AccountStatuses.Active
        });
        await dbContext.SaveChangesAsync();
        var auditStore = new ActivityAuditStore(dbContext);

        await auditStore.RevokeTokenAsync(12, "token-id");
        Assert.True(await auditStore.IsTokenRevokedAsync(12, "token-id"));
        Assert.False(await auditStore.IsTokenRevokedAsync(12, "another-token-id"));
        var revokedEntry = await dbContext.ActivityLogs.SingleAsync(
            entry => entry.ActivityType == ActivityTypes.TokenRevoked);
        Assert.StartsWith("jti-sha256:", revokedEntry.ActivityDetails);
        Assert.DoesNotContain("token-id", revokedEntry.ActivityDetails);

        await auditStore.WriteAsync(12, ActivityTypes.PasswordChanged, "Password changed.");
        Assert.True(await dbContext.ActivityLogs.AnyAsync(entry =>
            entry.UserId == 12 && entry.ActivityType == ActivityTypes.PasswordChanged));
    }

    [Fact]
    public async Task LoginAttemptStateIsSharedAcrossTrackerInstancesAndSuccessResetsEmailBucket()
    {
        var timeProvider = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var databaseRoot = new InMemoryDatabaseRoot();
        var options = CreateDatabaseOptions(Guid.NewGuid().ToString(), databaseRoot);
        await using var firstContext = new DocuTrackDbContext(options);
        await using var secondContext = new DocuTrackDbContext(options);
        var jwtOptions = CreateJwtOptions();
        var firstTracker = CreateAuditTracker(firstContext, timeProvider, jwtOptions);
        var secondTracker = CreateAuditTracker(secondContext, timeProvider, jwtOptions);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var reservation = await firstTracker.BeginAttemptAsync("staff@example.test", "192.0.2.20");
            Assert.False(reservation.IsBlocked);
            await firstTracker.RecordFailureAsync(reservation, null);
            timeProvider.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Equal(5, await secondContext.ActivityLogs.CountAsync());
        var blocked = await secondTracker.BeginAttemptAsync("staff@example.test", "192.0.2.20");
        Assert.True(blocked.IsBlocked);
        Assert.InRange(blocked.RetryAfterSeconds, 1, 900);

    }

    [Fact]
    public async Task SuccessfulAttemptResetsSharedEmailFailureSequence()
    {
        var timeProvider = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var databaseRoot = new InMemoryDatabaseRoot();
        var options = CreateDatabaseOptions(Guid.NewGuid().ToString(), databaseRoot);
        await using var firstContext = new DocuTrackDbContext(options);
        await using var secondContext = new DocuTrackDbContext(options);
        var jwtOptions = CreateJwtOptions();
        var firstTracker = CreateAuditTracker(firstContext, timeProvider, jwtOptions);
        var secondTracker = CreateAuditTracker(secondContext, timeProvider, jwtOptions);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            var reservation = await firstTracker.BeginAttemptAsync("staff@example.test", "192.0.2.21");
            await firstTracker.RecordFailureAsync(reservation, null);
            timeProvider.Advance(TimeSpan.FromSeconds(1));
        }

        var successfulAttempt = await secondTracker.BeginAttemptAsync("staff@example.test", "192.0.2.21");
        await secondTracker.RecordSuccessAsync(successfulAttempt, 17);
        var nextAttempt = await firstTracker.BeginAttemptAsync("staff@example.test", "192.0.2.21");

        Assert.False(nextAttempt.IsBlocked);
        await firstTracker.RecordSuccessAsync(nextAttempt, 17);
    }

    [Fact]
    public async Task LoginAttemptTrackerLimitsIpAndEvictsExpiredLocalKeys()
    {
        var timeProvider = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var tracker = new LoginAttemptTracker(timeProvider);

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var reservation = await tracker.BeginAttemptAsync($"user{attempt}@example.test", "192.0.2.30");
            Assert.False(reservation.IsBlocked);
            await tracker.RecordFailureAsync(reservation, null);
        }

        var blocked = await tracker.BeginAttemptAsync("other@example.test", "192.0.2.30");
        Assert.True(blocked.IsBlocked);

        timeProvider.Advance(TimeSpan.FromMinutes(31));
        for (var operation = 0; operation < 256; operation++)
        {
            var reservation = await tracker.BeginAttemptAsync($"cleanup{operation}@example.test", null);
            await tracker.RecordSuccessAsync(reservation, operation + 1);
        }

        var afterExpiration = await tracker.BeginAttemptAsync("other@example.test", "192.0.2.30");
        Assert.False(afterExpiration.IsBlocked);
        await tracker.RecordSuccessAsync(afterExpiration, 99);
    }

    [Fact]
    public async Task ConcurrentDevelopmentReservationsCannotExceedEmailLimit()
    {
        var tracker = new LoginAttemptTracker(new ManualTimeProvider(DateTimeOffset.UtcNow));
        var reservations = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => tracker.BeginAttemptAsync("same@example.test", null)));

        Assert.Equal(5, reservations.Count(reservation => !reservation.IsBlocked));
        Assert.Equal(7, reservations.Count(reservation => reservation.IsBlocked));
        foreach (var reservation in reservations.Where(reservation => !reservation.IsBlocked))
        {
            await tracker.RecordFailureAsync(reservation, null);
        }
    }

    [Fact]
    public async Task PendingReservationCapacityRejectsSafelyAndSuccessReleasesCapacity()
    {
        const int pendingReservationLimit = 1_024;
        var tracker = new LoginAttemptTracker(new ManualTimeProvider(DateTimeOffset.UtcNow));
        var reservations = new List<LoginAttemptReservation>(pendingReservationLimit);

        for (var index = 0; index < pendingReservationLimit; index++)
        {
            var reservation = await tracker.BeginAttemptAsync($"pending{index}@example.test", null);
            Assert.False(reservation.IsBlocked);
            reservations.Add(reservation);
        }

        var rejected = await tracker.BeginAttemptAsync("at-capacity@example.test", null);
        Assert.True(rejected.IsBlocked);
        Assert.Null(rejected.Id);
        Assert.Equal(30, rejected.RetryAfterSeconds);

        await tracker.RecordSuccessAsync(reservations[0], 1);
        var afterSuccess = await tracker.BeginAttemptAsync("after-success@example.test", null);
        Assert.False(afterSuccess.IsBlocked);
        await tracker.RecordSuccessAsync(afterSuccess, 2);

        foreach (var reservation in reservations.Skip(1))
        {
            await tracker.RecordSuccessAsync(reservation, 3);
        }
    }

    [Fact]
    public async Task FailedReservationReleasesCapacityAndCannotBeCompletedTwice()
    {
        const int pendingReservationLimit = 1_024;
        var tracker = new LoginAttemptTracker(new ManualTimeProvider(DateTimeOffset.UtcNow));
        var reservations = new List<LoginAttemptReservation>(pendingReservationLimit);

        for (var index = 0; index < pendingReservationLimit; index++)
        {
            reservations.Add(await tracker.BeginAttemptAsync($"failed-pending{index}@example.test", null));
        }

        await tracker.RecordFailureAsync(reservations[0], null);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            tracker.RecordFailureAsync(reservations[0], null));

        var afterFailure = await tracker.BeginAttemptAsync("after-failure@example.test", null);
        Assert.False(afterFailure.IsBlocked);
        await tracker.RecordSuccessAsync(afterFailure, 1);

        foreach (var reservation in reservations.Skip(1))
        {
            await tracker.RecordSuccessAsync(reservation, 2);
        }
    }

    [Fact]
    public async Task ConcurrentReservationsCannotExceedPendingCapacity()
    {
        const int pendingReservationLimit = 1_024;
        var tracker = new LoginAttemptTracker(new ManualTimeProvider(DateTimeOffset.UtcNow));
        using var startGate = new ManualResetEventSlim(false);
        var requests = Enumerable.Range(0, pendingReservationLimit + 32)
            .Select(index => Task.Run(async () =>
            {
                startGate.Wait();
                return await tracker.BeginAttemptAsync($"concurrent{index}@example.test", null);
            }))
            .ToArray();

        startGate.Set();
        var reservations = await Task.WhenAll(requests);

        Assert.Equal(
            pendingReservationLimit,
            reservations.Count(reservation => !reservation.IsBlocked));
        foreach (var reservation in reservations.Where(reservation => !reservation.IsBlocked))
        {
            await tracker.RecordSuccessAsync(reservation, 1);
        }
    }

    [Fact]
    public async Task CleanupPreservesLongLivedActiveReservationAndItsFailureSequence()
    {
        var timeProvider = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var tracker = new LoginAttemptTracker(timeProvider);
        var activeReservation = await tracker.BeginAttemptAsync("long-lived@example.test", null);

        timeProvider.Advance(TimeSpan.FromMinutes(31));
        for (var operation = 0; operation < 255; operation++)
        {
            var reservation = await tracker.BeginAttemptAsync($"cleanup-active{operation}@example.test", null);
            await tracker.RecordSuccessAsync(reservation, operation + 1);
        }

        await tracker.RecordFailureAsync(activeReservation, null);
        for (var failure = 0; failure < 4; failure++)
        {
            var reservation = await tracker.BeginAttemptAsync("long-lived@example.test", null);
            Assert.False(reservation.IsBlocked);
            await tracker.RecordFailureAsync(reservation, null);
        }

        var blocked = await tracker.BeginAttemptAsync("long-lived@example.test", null);
        Assert.True(blocked.IsBlocked);
    }

    [Fact]
    public async Task BucketCapacityPressurePreservesPendingEmailAndIpFailureSequences()
    {
        const int trackedKeyLimit = 100_000;
        const string protectedEmail = "protected@example.test";
        const string protectedIp = "192.0.2.40";
        var timeProvider = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var tracker = new LoginAttemptTracker(timeProvider);

        for (var failure = 0; failure < 4; failure++)
        {
            var reservation = await tracker.BeginAttemptAsync(protectedEmail, protectedIp);
            await tracker.RecordFailureAsync(reservation, null);
        }

        for (var failure = 0; failure < 15; failure++)
        {
            var reservation = await tracker.BeginAttemptAsync(
                $"ip-sequence{failure}@example.test",
                protectedIp);
            await tracker.RecordFailureAsync(reservation, null);
        }

        var activeReservation = await tracker.BeginAttemptAsync(protectedEmail, protectedIp);
        Assert.False(activeReservation.IsBlocked);
        timeProvider.Advance(TimeSpan.FromSeconds(1));

        var existingKeys = 17;
        for (var index = 0; index < trackedKeyLimit - existingKeys; index++)
        {
            var reservation = await tracker.BeginAttemptAsync($"capacity-filler{index}@example.test", null);
            Assert.False(reservation.IsBlocked);
            await tracker.RecordFailureAsync(reservation, null);
        }

        var newEmailAndIp = await tracker.BeginAttemptAsync(
            "new-at-capacity@example.test",
            "192.0.2.41");
        Assert.True(newEmailAndIp.IsBlocked);
        Assert.Null(newEmailAndIp.Id);

        await tracker.RecordFailureAsync(activeReservation, null);

        var protectedEmailRetry = await tracker.BeginAttemptAsync(protectedEmail, protectedIp);
        Assert.True(protectedEmailRetry.IsBlocked);
        var protectedIpRetry = await tracker.BeginAttemptAsync("capacity-filler0@example.test", protectedIp);
        Assert.True(protectedIpRetry.IsBlocked);

        timeProvider.Advance(TimeSpan.FromMinutes(31));
        var firstCapacityRetry = await tracker.BeginAttemptAsync("capacity-retry1@example.test", null);
        var secondCapacityRetry = await tracker.BeginAttemptAsync("capacity-retry2@example.test", null);
        Assert.True(firstCapacityRetry.IsBlocked);
        Assert.True(secondCapacityRetry.IsBlocked);
        Assert.Equal(30, firstCapacityRetry.RetryAfterSeconds);
        Assert.Equal(30, secondCapacityRetry.RetryAfterSeconds);
    }

    [Fact]
    public async Task LockoutRejectionsDoNotAllocateMissingEmailOrIpBuckets()
    {
        const int trackedKeyLimit = 100_000;
        const string lockedEmail = "locked-email@example.test";
        const string lockedIp = "192.0.2.50";
        var tracker = new LoginAttemptTracker(new ManualTimeProvider(DateTimeOffset.UtcNow));

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var reservation = await tracker.BeginAttemptAsync(
                lockedEmail,
                $"192.0.2.{attempt + 1}");
            await tracker.RecordFailureAsync(reservation, null);
        }

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var reservation = await tracker.BeginAttemptAsync(
                $"locked-ip-user{attempt}@example.test",
                lockedIp);
            await tracker.RecordFailureAsync(reservation, null);
        }

        const int keysBeforeProbes = 27;
        for (var attempt = 0; attempt < trackedKeyLimit - keysBeforeProbes; attempt++)
        {
            var rejected = await tracker.BeginAttemptAsync(
                lockedEmail,
                $"198.51.100.{attempt}");
            Assert.True(rejected.IsBlocked);
        }

        var validRequestAfterEmailProbes = await tracker.BeginAttemptAsync(
            "email-probe-capacity@example.test",
            "203.0.113.50");
        Assert.False(validRequestAfterEmailProbes.IsBlocked);
        await tracker.RecordSuccessAsync(validRequestAfterEmailProbes, 1);

        const int keysAfterEmailProbe = keysBeforeProbes + 2;
        for (var attempt = 0; attempt < trackedKeyLimit - keysAfterEmailProbe; attempt++)
        {
            var rejected = await tracker.BeginAttemptAsync(
                $"blocked-ip-probe{attempt}@example.test",
                lockedIp);
            Assert.True(rejected.IsBlocked);
        }

        var validRequestAfterIpProbes = await tracker.BeginAttemptAsync(
            "ip-probe-capacity@example.test",
            null);
        Assert.False(validRequestAfterIpProbes.IsBlocked);
        await tracker.RecordSuccessAsync(validRequestAfterIpProbes, 2);
    }

    private static AuditLogLoginAttemptTracker CreateAuditTracker(
        DocuTrackDbContext dbContext,
        TimeProvider timeProvider,
        JwtOptions jwtOptions)
    {
        return new AuditLogLoginAttemptTracker(
            dbContext,
            Options.Create(jwtOptions),
            timeProvider);
    }

    private static JwtOptions CreateJwtOptions()
    {
        return new JwtOptions
        {
            Issuer = "DocuTrack.Tests",
            Audience = "DocuTrack.TestClient",
            SigningKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            AccessTokenLifetimeMinutes = 1
        };
    }

    private static DbContextOptions<DocuTrackDbContext> CreateDatabaseOptions(
        string name,
        InMemoryDatabaseRoot root)
    {
        return new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(name, root)
            .Options;
    }

    private sealed class FailRoleAssignmentSaveInterceptor : SaveChangesInterceptor
    {
        public bool FailRoleAssignmentSave { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (FailRoleAssignmentSave &&
                eventData.Context?.ChangeTracker.Entries<UserRoleAssignment>()
                    .Any(entry => entry.State == EntityState.Added) == true)
            {
                throw new DbUpdateException("Injected role-assignment persistence failure.");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
