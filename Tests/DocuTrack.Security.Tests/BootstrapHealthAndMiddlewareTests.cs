using System.Text.Json;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Controllers;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Infrastructure.Persistence;
using DocuTrack.Shared.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace DocuTrack.Security.Tests;

public sealed class BootstrapHealthAndMiddlewareTests
{
    [Fact]
    public async Task DevelopmentBootstrapCreatesOnlyANullScopedSystemSuperAdmin()
    {
        var store = new FakeUserAuthStore();
        store.Roles.Add(new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.System
        });
        var audit = new FakeActivityAuditStore();
        var service = CreateBootstrapService(store, audit);

        var result = await service.BootstrapDevelopmentSuperAdminAsync(
            true,
            "System Administrator",
            "bootstrap@example.test",
            "Bootstrap!Password2026",
            ApprovedConnectionString);

        Assert.True(result.Created);
        var user = Assert.Single(store.Users);
        Assert.Null(user.DepartmentId);
        Assert.Equal(0, user.ScopeDepartmentKey);
        var assignment = Assert.Single(user.RoleAssignments);
        Assert.Null(assignment.DepartmentId);
        Assert.Equal(0, assignment.ScopeDepartmentKey);
        Assert.Equal(RoleScopes.System, assignment.AssignmentScope);
        Assert.Null(assignment.AssignedBy);
        Assert.DoesNotContain("Bootstrap!Password2026", string.Join(" ", audit.Entries.Select(item => item.Details)));
        Assert.DoesNotContain("bootstrap@example.test", string.Join(" ", audit.Entries.Select(item => item.Details)));
    }

    [Fact]
    public async Task BootstrapSkipsDuplicatesAndIsUnavailableOutsideDevelopment()
    {
        var store = new FakeUserAuthStore { HasSuperAdmin = true };
        var service = CreateBootstrapService(store, new FakeActivityAuditStore());

        var duplicate = await service.BootstrapDevelopmentSuperAdminAsync(
            true,
            "System Administrator",
            "bootstrap@example.test",
            "Bootstrap!Password2026",
            ApprovedConnectionString);
        var outsideDevelopment = await service.BootstrapDevelopmentSuperAdminAsync(
            false,
            "System Administrator",
            "bootstrap@example.test",
            "Bootstrap!Password2026",
            ApprovedConnectionString);

        Assert.False(duplicate.Created);
        Assert.False(outsideDevelopment.Created);
        Assert.Equal(1, store.AnySuperAdminCallCount);
        Assert.Equal(0, store.CreateSuperAdminCallCount);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ResetDevelopmentSuperAdminPasswordAsync(
                false,
                "Reset!Password2026",
                ApprovedConnectionString));
    }

    [Fact]
    public async Task MissingBootstrapCredentialsDoNotQueryOrCreateAccounts()
    {
        var store = new FakeUserAuthStore();
        var service = CreateBootstrapService(store, new FakeActivityAuditStore());

        var result = await service.BootstrapDevelopmentSuperAdminAsync(
            true,
            null,
            null,
            null,
            ApprovedConnectionString);

        Assert.False(result.Created);
        Assert.Equal(0, store.AnySuperAdminCallCount);
        Assert.Equal(0, store.CreateSuperAdminCallCount);
    }

    [Theory]
    [InlineData("bad credentials", 401)]
    [InlineData("blocked account", 401)]
    public async Task LoginFailuresDoNotRevealWhetherAnAccountExists(string failureType, int expectedStatusCode)
    {
        Exception exception = failureType == "blocked account"
            ? new AccountAccessBlockedException("AccountLocked", "Specific internal account state.")
            : new AuthenticationFailedException();
        var response = await InvokeExceptionMiddlewareAsync(exception);

        Assert.Equal(expectedStatusCode, response.StatusCode);
        Assert.Equal("AuthenticationFailed", response.ErrorCode);
        Assert.Equal("Invalid email or password.", response.Message);
    }

    [Fact]
    public async Task ProductionHealthResponseOmitsInfrastructureDiagnostics()
    {
        var controller = new HealthController(
            new FakeDatabaseConnectivityChecker(
                new DatabaseConnectivityStatus(true, 3, "Private database diagnostics.")),
            new TestHostEnvironment("Production"));

        var result = await controller.GetHealth(CancellationToken.None);
        var response = Assert.IsType<ObjectResult>(result);
        var json = JsonSerializer.Serialize(response.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("Production", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("database", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("migration", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Private database diagnostics", json, StringComparison.Ordinal);
    }

    private static async Task<ApiErrorResponse> InvokeExceptionMiddlewareAsync(Exception exception)
    {
        var context = new DefaultHttpContext();
        await using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;
        var middleware = new GlobalExceptionMiddleware(
            _ => Task.FromException(exception),
            NullLogger<GlobalExceptionMiddleware>.Instance,
            new TestHostEnvironment("Production"));

        await middleware.InvokeAsync(context);
        responseBody.Position = 0;
        return (await JsonSerializer.DeserializeAsync<ApiErrorResponse>(
            responseBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web)))!;
    }

    private const string ApprovedConnectionString =
        "Server=localhost;Database=DocuTrack_Development;Trusted_Connection=True";

    private static SuperAdminBootstrapService CreateBootstrapService(
        FakeUserAuthStore store,
        FakeActivityAuditStore audit) =>
        new(
            store,
            new RecordingPasswordHasher(),
            audit,
            new DevelopmentDatabaseTargetValidator());
}
