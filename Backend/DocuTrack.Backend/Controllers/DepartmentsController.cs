using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models;
using DocuTrack.Shared.Models.Departments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// System-level department administration. Only a system-scoped Super Admin may
/// create, rename, or change the status of a department.
/// </summary>
[ApiController]
[Authorize(Policy = Security.AuthorizationPolicyNames.SuperAdmin)]
[Route("api/departments")]
public sealed class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _departmentService;

    public DepartmentsController(IDepartmentService departmentService)
    {
        _departmentService = departmentService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DepartmentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> List(
        [FromQuery] string? search,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var departments = await _departmentService.ListAsync(search, status, cancellationToken);
        return Ok(departments.Select(ToDto).ToArray());
    }

    [HttpGet("{departmentId:int}")]
    [ProducesResponseType(typeof(DepartmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DepartmentDto>> Get(
        int departmentId,
        CancellationToken cancellationToken)
    {
        var department = await _departmentService.GetAsync(departmentId, cancellationToken);
        return Ok(ToDto(department));
    }

    [HttpPost]
    [ProducesResponseType(typeof(DepartmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DepartmentDto>> Create(
        CreateDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var department = await _departmentService.CreateAsync(
            actor.UserId,
            request.DepartmentName,
            request.Description,
            cancellationToken);

        return CreatedAtAction(
            nameof(Get),
            new { departmentId = department.DepartmentId },
            ToDto(department));
    }

    [HttpPut("{departmentId:int}")]
    [ProducesResponseType(typeof(DepartmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DepartmentDto>> Update(
        int departmentId,
        UpdateDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var department = await _departmentService.UpdateAsync(
            actor.UserId,
            departmentId,
            request.DepartmentName,
            request.Description,
            cancellationToken);

        return Ok(ToDto(department));
    }

    [HttpPatch("{departmentId:int}/status")]
    [ProducesResponseType(typeof(DepartmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DepartmentDto>> ChangeStatus(
        int departmentId,
        ChangeDepartmentStatusRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var department = await _departmentService.SetStatusAsync(
            actor.UserId,
            departmentId,
            request.DepartmentStatus,
            cancellationToken);

        return Ok(ToDto(department));
    }

    private CurrentUserContext GetCurrentUserContext()
    {
        if (HttpContext.Items.TryGetValue(CurrentUserContextMiddleware.ContextItemKey, out var value) &&
            value is CurrentUserContext user)
        {
            return user;
        }

        throw new AuthenticationFailedException();
    }

    private static DepartmentDto ToDto(DepartmentSummary department) => new()
    {
        DepartmentId = department.DepartmentId,
        DepartmentName = department.DepartmentName,
        Description = department.Description,
        DepartmentStatus = department.DepartmentStatus,
        UserCount = department.UserCount
    };
}
