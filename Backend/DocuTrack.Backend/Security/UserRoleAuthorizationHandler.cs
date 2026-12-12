using DocuTrack.Application.Security;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Constants;
using Microsoft.AspNetCore.Authorization;

namespace DocuTrack.Backend.Security;

public sealed class UserRoleRequirement : IAuthorizationRequirement
{
    public UserRoleRequirement(string roleName)
    {
        RoleName = roleName;
    }

    public string RoleName { get; }
}

public sealed class UserRoleAuthorizationHandler : AuthorizationHandler<UserRoleRequirement>
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UserRoleAuthorizationHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        UserRoleRequirement requirement)
    {
        var currentUser = _httpContextAccessor.HttpContext?.Items
            .TryGetValue(CurrentUserContextMiddleware.ContextItemKey, out var value) == true
            ? value as CurrentUserContext
            : null;

        if (currentUser is null || !currentUser.IsActive)
        {
            return Task.CompletedTask;
        }

        var isAuthorized = string.Equals(
            requirement.RoleName,
            RoleNames.SuperAdmin,
            StringComparison.OrdinalIgnoreCase)
            ? currentUser.IsSuperAdmin
            : currentUser.DepartmentId is int departmentId &&
              currentUser.HasDepartmentRole(requirement.RoleName, departmentId);

        if (isAuthorized)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
