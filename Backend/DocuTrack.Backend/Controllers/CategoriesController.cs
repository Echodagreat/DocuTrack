using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models;
using DocuTrack.Shared.Models.Categories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Department category administration. Reads are department-scoped; mutations
/// are limited to Department Admins in their own department.
/// </summary>
[ApiController]
[Authorize]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var categories = await _categoryService.ListAsync(
            actor,
            search,
            departmentId,
            cancellationToken);

        return Ok(categories.Select(ToDto).ToArray());
    }

    [HttpGet("{categoryId:int}")]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryDto>> Get(
        int categoryId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var category = await _categoryService.GetAsync(actor, categoryId, cancellationToken);
        return Ok(ToDto(category));
    }

    [HttpPost]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CategoryDto>> Create(
        CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var category = await _categoryService.CreateAsync(
            actor,
            request.CategoryName,
            request.DepartmentId,
            request.Description,
            cancellationToken);

        return CreatedAtAction(nameof(Get), new { categoryId = category.CategoryId }, ToDto(category));
    }

    [HttpPut("{categoryId:int}")]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CategoryDto>> Update(
        int categoryId,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var category = await _categoryService.UpdateAsync(
            actor,
            categoryId,
            request.CategoryName,
            request.Description,
            cancellationToken);

        return Ok(ToDto(category));
    }

    [HttpDelete("{categoryId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(
        int categoryId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        await _categoryService.DeleteAsync(actor, categoryId, cancellationToken);
        return NoContent();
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

    private static CategoryDto ToDto(CategorySummary category) => new()
    {
        CategoryId = category.CategoryId,
        DepartmentId = category.DepartmentId,
        DepartmentName = category.DepartmentName,
        CategoryName = category.CategoryName,
        Description = category.Description,
        CreatedBy = category.CreatedBy,
        CreatedByName = category.CreatedByName,
        DocumentCount = category.DocumentCount
    };
}
