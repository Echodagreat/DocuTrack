using DocuTrack.Application.Services;
using DocuTrack.Application.Security;
using DocuTrack.Backend.Configuration;
using DocuTrack.Infrastructure;
using DocuTrack.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocuTrack.Security.Tests;

public sealed class DevelopmentEnvironmentSafetyTests
{
    [Theory]
    [InlineData("Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True")]
    [InlineData("Data Source=localhost;Initial Catalog=DocuTrack_Development;Integrated Security=True")]
    public void ApprovedDatabaseTargetIsAccepted(string connectionString)
    {
        Assert.True(
            DevelopmentDatabaseTargetValidator.TryValidate(connectionString, out var error),
            error);
    }

    [Theory]
    [InlineData("Server=localhost;Database=DocuTrack;Trusted_Connection=True")]
    [InlineData("Server=production-host;Database=DocuTrack_Development;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=UnknownCatalog;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True;Failover Partner=other-server")]
    [InlineData("Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True;AttachDbFilename=C:\\data\\other.mdf")]
    [InlineData("Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True;User Instance=True")]
    [InlineData("Server=evil-server;Data Source=localhost;Initial Catalog=DocuTrack_Development;Integrated Security=True")]
    [InlineData("Server=evil-server;Data Source=localhost;Database=DocuTrack_Development;Trusted_Connection=True")]
    [InlineData("Server=;Database=DocuTrack_Development;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=;Trusted_Connection=True")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a valid SQL Server connection string")]
    public void UnsafeOrMalformedDatabaseTargetsAreRejected(string connectionString)
    {
        Assert.False(
            DevelopmentDatabaseTargetValidator.TryValidate(connectionString, out _));
    }

    [Fact]
    public void DuplicateServerAliasesAreRejectedAsAmbiguous()
    {
        Assert.False(
            DevelopmentDatabaseTargetValidator.TryValidate(
                "Server=evil-server;Data Source=localhost;Initial Catalog=DocuTrack_Development;Integrated Security=True",
                out _));
    }

    [Fact]
    public void RuntimeInfrastructureRegistrationRejectsInvalidTargetBeforeDatabaseUse()
    {
        var configuration = CreateRuntimeConfiguration(
            "Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True;Failover Partner=other-server");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddInfrastructure(configuration));

        Assert.Contains("not allowed", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RuntimeInfrastructureRegistrationAcceptsApprovedTargetWithoutConnecting()
    {
        var configuration = CreateRuntimeConfiguration(
            "Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True");
        var services = new ServiceCollection();

        services.AddInfrastructure(configuration);

        Assert.Contains(
            services,
            descriptor => descriptor.ServiceType == typeof(DocuTrackDbContext));
    }

    [Fact]
    public void DesignTimeMissingEnvironmentVariableIsRejectedWithoutFallback()
    {
        var original = Environment.GetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION");
        try
        {
            Environment.SetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION", null);
            var factory = new DocuTrackDbContextFactory();
            Assert.Throws<InvalidOperationException>(() => factory.CreateDbContext([]));
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION", original);
        }
    }

    [Theory]
    [InlineData("Server=localhost;Database=DocuTrack;Trusted_Connection=True")]
    [InlineData("Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True;Failover Partner=other-server")]
    [InlineData("Server=localhost;Database=\"unterminated")]
    public void DesignTimeRejectsInvalidTargets(string connectionString)
    {
        WithDesignTimeConnection(connectionString, () =>
        {
            var factory = new DocuTrackDbContextFactory();
            Assert.Throws<InvalidOperationException>(() => factory.CreateDbContext([]));
        });
    }

    [Fact]
    public void DesignTimeFactoryCreatesContextForApprovedTargetWithoutConnecting()
    {
        const string connectionString =
            "Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True";

        WithDesignTimeConnection(connectionString, () =>
        {
            using var context = new DocuTrackDbContextFactory().CreateDbContext([]);

            Assert.IsType<DocuTrackDbContext>(context);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"D:\Codes\C#\DocuTrack\Storage")]
    [InlineData(@"D:\Codes\C#\DocuTrack_DevelopmentStorage\..")]
    [InlineData(@"C:\TemporaryStorage")]
    [InlineData(@"..\DocuTrack_DevelopmentStorage")]
    public void UnsafeStoragePathsAreRejected(string configuredPath)
    {
        Assert.False(
            DevelopmentStoragePathValidator.TryValidate(
                configuredPath,
                new FakeWindowsPathInspector(),
                out _,
                out _));
    }

    [Fact]
    public void ApprovedStoragePathIsAccepted()
    {
        Assert.True(
            DevelopmentStoragePathValidator.TryValidate(
                DevelopmentStoragePathValidator.ApprovedStorageRoot,
                new FakeWindowsPathInspector(),
                out var normalized,
                out var error),
            error);
        Assert.Equal(
            DevelopmentStoragePathValidator.ApprovedStorageRoot,
            normalized,
            StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProtectedWorkspaceContainmentIsRejected()
    {
        Assert.False(
            DevelopmentStoragePathValidator.TryValidate(
                @"D:\Codes\C#\DocuTrack\Storage",
                new FakeWindowsPathInspector(),
                out _,
                out _));
        Assert.True(
            DevelopmentStoragePathValidator.IsContainedBy(
                @"D:\Codes\C#\DocuTrack\Storage",
                @"D:\Codes\C#\DocuTrack"));
    }

    [Fact]
    public void JunctionOrReparsePointIsRejected()
    {
        var inspector = new FakeWindowsPathInspector
        {
            ReparsePointPath = @"D:\Codes"
        };

        Assert.False(
            DevelopmentStoragePathValidator.TryValidate(
                DevelopmentStoragePathValidator.ApprovedStorageRoot,
                inspector,
                out _,
                out var error));
        Assert.Contains("reparse", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(ReparsePointInspectionStatus.CannotInspect)]
    [InlineData(ReparsePointInspectionStatus.ReparsePoint)]
    public void UninspectableOrInaccessibleStorageSegmentsFailClosed(
        ReparsePointInspectionStatus status)
    {
        var inspector = new FakeWindowsPathInspector
        {
            ForcedStatusPath = @"D:\Codes",
            ForcedStatus = status
        };

        Assert.False(
            DevelopmentStoragePathValidator.TryValidate(
                DevelopmentStoragePathValidator.ApprovedStorageRoot,
                inspector,
                out _,
                out _));
    }

    [Fact]
    public void MissingStorageChildIsAcceptedOnlyAfterItsParentsAreInspected()
    {
        var inspector = new FakeWindowsPathInspector
        {
            ForcedStatusPath = DevelopmentStoragePathValidator.ApprovedStorageRoot,
            ForcedStatus = ReparsePointInspectionStatus.ConfirmedAbsent
        };

        Assert.True(
            DevelopmentStoragePathValidator.TryValidate(
                DevelopmentStoragePathValidator.ApprovedStorageRoot,
                inspector,
                out _,
                out _));
        Assert.Equal(@"D:\", inspector.InspectedPaths[0]);
        Assert.Equal(
            DevelopmentStoragePathValidator.ApprovedStorageRoot,
            inspector.InspectedPaths[^1],
            ignoreCase: true);
    }

    [Theory]
    [InlineData(ReparsePointInspectionStatus.ConfirmedAbsent)]
    [InlineData(ReparsePointInspectionStatus.CannotInspect)]
    public void MissingOrUnavailableDriveRootIsRejected(ReparsePointInspectionStatus status)
    {
        var inspector = new FakeWindowsPathInspector
        {
            ForcedStatusPath = @"D:\",
            ForcedStatus = status
        };

        Assert.False(
            DevelopmentStoragePathValidator.TryValidate(
                DevelopmentStoragePathValidator.ApprovedStorageRoot,
                inspector,
                out _,
                out _));
        Assert.Equal(@"D:\", inspector.InspectedPaths[0]);
    }

    [Fact]
    public void MissingAncestorIsRejectedEvenWhenDriveRootExists()
    {
        var inspector = new FakeWindowsPathInspector
        {
            ForcedStatusPath = @"D:\Codes",
            ForcedStatus = ReparsePointInspectionStatus.ConfirmedAbsent
        };

        Assert.False(
            DevelopmentStoragePathValidator.TryValidate(
                DevelopmentStoragePathValidator.ApprovedStorageRoot,
                inspector,
                out _,
                out _));
    }

    [Fact]
    public async Task BootstrapDoesNotQueryStoreWhenTargetValidationFails()
    {
        var store = new FakeUserAuthStore();
        using var provider = CreateInfrastructureProvider();
        var service = new SuperAdminBootstrapService(
            store,
            new RecordingPasswordHasher(),
            new FakeActivityAuditStore(),
            provider.GetRequiredService<IDevelopmentDatabaseTargetValidator>());

        var result = await service.BootstrapDevelopmentSuperAdminAsync(
            true,
            "System Administrator",
            "bootstrap@example.test",
            "Bootstrap!Password2026",
            "Server=localhost;Database=DocuTrack;Trusted_Connection=True");

        Assert.False(result.Created);
        Assert.Equal(0, store.AnySuperAdminCallCount);
        Assert.Equal(0, store.CreateSuperAdminCallCount);
    }

    [Fact]
    public async Task BootstrapDoesNotQueryStoreWhenCredentialsAreMissing()
    {
        var store = new FakeUserAuthStore();
        var service = new SuperAdminBootstrapService(
            store,
            new RecordingPasswordHasher(),
            new FakeActivityAuditStore(),
            new DevelopmentDatabaseTargetValidator());

        var result = await service.BootstrapDevelopmentSuperAdminAsync(
            true,
            null,
            null,
            null,
            "Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True");

        Assert.False(result.Created);
        Assert.Equal(0, store.AnySuperAdminCallCount);
        Assert.Equal(0, store.CreateSuperAdminCallCount);
    }

    [Fact]
    public async Task InvalidTargetCannotResetSuperAdminPassword()
    {
        var store = new FakeUserAuthStore();
        using var provider = CreateInfrastructureProvider();
        var service = new SuperAdminBootstrapService(
            store,
            new RecordingPasswordHasher(),
            new FakeActivityAuditStore(),
            provider.GetRequiredService<IDevelopmentDatabaseTargetValidator>());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ResetDevelopmentSuperAdminPasswordAsync(
                true,
                "Reset!Password2026",
                "Server=localhost;Database=DocuTrack;Trusted_Connection=True"));

        Assert.Equal(0, store.GetPrimarySuperAdminCallCount);
        Assert.Equal(0, store.UpdatePasswordHashCallCount);
    }

    private static IConfiguration CreateRuntimeConfiguration(string connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DocuTrackConnection"] = connectionString
            })
            .Build();

    private static ServiceProvider CreateInfrastructureProvider()
    {
        var services = new ServiceCollection();
        services.AddInfrastructure(CreateRuntimeConfiguration(
            "Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True"));
        return services.BuildServiceProvider();
    }

    private static void WithDesignTimeConnection(string? connectionString, Action action)
    {
        var original = Environment.GetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION");
        try
        {
            Environment.SetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION", connectionString);
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION", original);
        }
    }

    private sealed class FakeWindowsPathInspector : IWindowsPathInspector
    {
        public List<string> InspectedPaths { get; } = [];
        public string? ReparsePointPath { get; set; }
        public string? ForcedStatusPath { get; set; }
        public ReparsePointInspectionStatus ForcedStatus { get; set; } =
            ReparsePointInspectionStatus.PresentAndNotReparsePoint;

        public ReparsePointInspectionStatus Inspect(string path)
        {
            InspectedPaths.Add(path);
            if (ForcedStatusPath is not null &&
                string.Equals(path, ForcedStatusPath, StringComparison.OrdinalIgnoreCase))
            {
                return ForcedStatus;
            }

            if (!string.IsNullOrEmpty(ReparsePointPath) &&
                string.Equals(path, ReparsePointPath, StringComparison.OrdinalIgnoreCase))
            {
                return ReparsePointInspectionStatus.ReparsePoint;
            }

            return ReparsePointInspectionStatus.PresentAndNotReparsePoint;
        }
    }
}
