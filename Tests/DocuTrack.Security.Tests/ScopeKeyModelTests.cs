using DocuTrack.Domain.Entities;
using DocuTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DocuTrack.Security.Tests;

public sealed class ScopeKeyModelTests
{
    [Fact]
    public void ScopeKeysAreRequiredAndModelUsesNonNullableCompositePrincipalKeys()
    {
        using var dbContext = CreateContext();
        var user = dbContext.Model.FindEntityType(typeof(User))!;
        var assignment = dbContext.Model.FindEntityType(typeof(UserRoleAssignment))!;
        var role = dbContext.Model.FindEntityType(typeof(Role))!;

        var userScopeKey = user.FindProperty(nameof(User.ScopeDepartmentKey));
        var assignmentScopeKey = assignment.FindProperty(nameof(UserRoleAssignment.ScopeDepartmentKey));
        var assignmentScope = assignment.FindProperty(nameof(UserRoleAssignment.AssignmentScope));

        Assert.NotNull(userScopeKey);
        Assert.False(userScopeKey.IsNullable);
        Assert.NotNull(assignmentScopeKey);
        Assert.False(assignmentScopeKey.IsNullable);
        Assert.NotNull(assignmentScope);
        Assert.False(assignmentScope.IsNullable);

        Assert.Contains(user.GetKeys(), key =>
            key.Properties.Select(property => property.Name)
                .SequenceEqual(new[]
                {
                    nameof(User.UserId),
                    nameof(User.ScopeDepartmentKey)
                }));

        Assert.Contains(role.GetKeys(), key =>
            key.Properties.Select(property => property.Name)
                .SequenceEqual(new[]
                {
                    nameof(Role.RoleId),
                    nameof(Role.RoleScope)
                }));
    }

    [Fact]
    public void RoleAssignmentAndRoutingUseTheExpectedCompositeForeignKeys()
    {
        using var dbContext = CreateContext();
        var assignment = dbContext.Model.FindEntityType(typeof(UserRoleAssignment))!;
        var routingRule = dbContext.Model.FindEntityType(typeof(ApprovalRoutingRule))!;

        var assignmentUserForeignKey = Assert.Single(
            assignment.GetForeignKeys(),
            foreignKey => foreignKey.GetConstraintName() == "FK_URA_USERS_scope");
        Assert.Equal(
            new[] { nameof(UserRoleAssignment.UserId), nameof(UserRoleAssignment.ScopeDepartmentKey) },
            assignmentUserForeignKey.Properties.Select(property => property.Name));
        Assert.Equal(
            new[] { nameof(User.UserId), nameof(User.ScopeDepartmentKey) },
            assignmentUserForeignKey.PrincipalKey.Properties.Select(property => property.Name));

        var assignmentRoleForeignKey = Assert.Single(
            assignment.GetForeignKeys(),
            foreignKey => foreignKey.GetConstraintName() == "FK_URA_ROLES_scope");
        Assert.Equal(
            new[] { nameof(UserRoleAssignment.RoleId), nameof(UserRoleAssignment.AssignmentScope) },
            assignmentRoleForeignKey.Properties.Select(property => property.Name));
        Assert.Equal(
            new[] { nameof(Role.RoleId), nameof(Role.RoleScope) },
            assignmentRoleForeignKey.PrincipalKey.Properties.Select(property => property.Name));

        var routingUserForeignKey = Assert.Single(
            routingRule.GetForeignKeys(),
            foreignKey => foreignKey.GetConstraintName() == "FK_ARR_USERS_approver_scope");
        Assert.Equal(
            new[] { nameof(ApprovalRoutingRule.ApproverUserId), nameof(ApprovalRoutingRule.DepartmentId) },
            routingUserForeignKey.Properties.Select(property => property.Name));
        Assert.Equal(
            new[] { nameof(User.UserId), nameof(User.ScopeDepartmentKey) },
            routingUserForeignKey.PrincipalKey.Properties.Select(property => property.Name));
        Assert.All(routingUserForeignKey.Properties, property => Assert.False(property.IsNullable));
    }

    [Fact]
    public void ModelContainsNullSafeScopeAndApprovedRoleChecks()
    {
        using var dbContext = CreateContext();
        var model = dbContext.GetService<IDesignTimeModel>().Model;
        var departments = model.FindEntityType(typeof(Department))!;
        var users = model.FindEntityType(typeof(User))!;
        var assignments = model.FindEntityType(typeof(UserRoleAssignment))!;
        var roles = model.FindEntityType(typeof(Role))!;

        Assert.Contains(departments.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_DEPARTMENTS_positive_id" &&
            constraint.Sql.Contains("[department_id] > 0", StringComparison.Ordinal));
        Assert.Contains(users.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_USERS_scope_department" &&
            constraint.Sql.Contains("[department_id] IS NULL", StringComparison.Ordinal) &&
            constraint.Sql.Contains("[department_id] IS NOT NULL", StringComparison.Ordinal));
        Assert.Contains(assignments.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_URA_scope_department" &&
            constraint.Sql.Contains("[department_id] IS NULL", StringComparison.Ordinal) &&
            constraint.Sql.Contains("[department_id] IS NOT NULL", StringComparison.Ordinal));
        Assert.Contains(roles.GetCheckConstraints(), constraint =>
            constraint.Name == "CK_ROLES_approved_name_scope" &&
            constraint.Sql.Contains("Super Admin", StringComparison.Ordinal) &&
            constraint.Sql.Contains("Records Manager", StringComparison.Ordinal));
    }

    private static DocuTrackDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new DocuTrackDbContext(options);
    }
}
