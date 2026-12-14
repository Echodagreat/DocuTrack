using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DocuTrack.Shared.Models;
using DocuTrack.Shared.Models.Activity;
using DocuTrack.Shared.Models.Approvals;
using DocuTrack.Shared.Models.Auth;
using DocuTrack.Shared.Models.Backup;
using DocuTrack.Shared.Models.Dashboard;
using DocuTrack.Shared.Models.Departments;
using DocuTrack.Shared.Models.Documents;
using DocuTrack.Shared.Models.Reports;
using DocuTrack.Shared.Models.Users;
using DocuTrack.Shared.Models.Categories;

namespace DocuTrack.Desktop.Services;

/// <summary>
/// The desktop's only path to data. Every call goes through the backend API;
/// the desktop never connects to SQL Server directly.
/// </summary>
public sealed class ApiClient
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private string? _token;

    public ApiClient(AppSettings settings)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(settings.ApiBaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(Math.Max(5, settings.RequestTimeoutSeconds))
        };

        _http.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public string BaseAddress => _http.BaseAddress?.ToString().TrimEnd('/') ?? string.Empty;

    public void SetToken(string? token) => _token = token;

    // ---- Authentication -------------------------------------------------

    public Task<LoginResponse> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<LoginResponse>(
            HttpMethod.Post,
            "api/auth/login",
            new LoginRequest { Email = email, Password = password },
            cancellationToken);
    }

    public Task<AuthenticatedUserDto> GetCurrentUserAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<AuthenticatedUserDto>(
            HttpMethod.Get,
            "api/auth/me",
            null,
            cancellationToken);
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default)
    {
        return SendWithoutContentAsync(
            HttpMethod.Post,
            "api/auth/logout",
            null,
            cancellationToken);
    }

    public Task ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        return SendWithoutContentAsync(
            HttpMethod.Post,
            "api/auth/change-password",
            new ChangePasswordRequest
            {
                CurrentPassword = currentPassword,
                NewPassword = newPassword
            },
            cancellationToken);
    }

    // ---- Dashboard ------------------------------------------------------

    public Task<DashboardSummaryDto> GetDashboardSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<DashboardSummaryDto>(
            HttpMethod.Get,
            "api/dashboard/summary",
            null,
            cancellationToken);
    }

    // ---- Departments ----------------------------------------------------

    public Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(
        string? search = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query.Add("status=" + Uri.EscapeDataString(status.Trim()));
        }

        var path = "api/departments";
        if (query.Count > 0)
        {
            path += "?" + string.Join("&", query);
        }

        return SendAsync<IReadOnlyList<DepartmentDto>>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    public Task<DepartmentDto> CreateDepartmentAsync(
        string departmentName,
        string? description,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<DepartmentDto>(
            HttpMethod.Post,
            "api/departments",
            new CreateDepartmentRequest
            {
                DepartmentName = departmentName,
                Description = description
            },
            cancellationToken);
    }

    public Task<DepartmentDto> UpdateDepartmentAsync(
        int departmentId,
        string departmentName,
        string? description,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<DepartmentDto>(
            HttpMethod.Put,
            $"api/departments/{departmentId}",
            new UpdateDepartmentRequest
            {
                DepartmentName = departmentName,
                Description = description
            },
            cancellationToken);
    }

    public Task<DepartmentDto> ChangeDepartmentStatusAsync(
        int departmentId,
        string departmentStatus,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<DepartmentDto>(
            HttpMethod.Patch,
            $"api/departments/{departmentId}/status",
            new ChangeDepartmentStatusRequest { DepartmentStatus = departmentStatus },
            cancellationToken);
    }

    // ---- Users ----------------------------------------------------------

    public Task<IReadOnlyList<UserDto>> GetUsersAsync(
        string? search = null,
        string? role = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            query.Add("role=" + Uri.EscapeDataString(role.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query.Add("status=" + Uri.EscapeDataString(status.Trim()));
        }

        var path = "api/users";
        if (query.Count > 0)
        {
            path += "?" + string.Join("&", query);
        }

        return SendAsync<IReadOnlyList<UserDto>>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    public Task<IReadOnlyList<AssignableRoleDto>> GetAssignableRolesAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<AssignableRoleDto>>(
            HttpMethod.Get,
            "api/users/roles",
            null,
            cancellationToken);
    }

    public Task<IReadOnlyList<AssignableDepartmentDto>> GetAssignableDepartmentsAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<AssignableDepartmentDto>>(
            HttpMethod.Get,
            "api/users/departments",
            null,
            cancellationToken);
    }

    public Task<UserDto> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<UserDto>(
            HttpMethod.Post,
            "api/users",
            request,
            cancellationToken);
    }

    public Task<UserDto> UpdateUserAsync(
        int userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<UserDto>(
            HttpMethod.Put,
            $"api/users/{userId}",
            request,
            cancellationToken);
    }

    public Task<UserDto> ChangeUserStatusAsync(
        int userId,
        string accountStatus,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<UserDto>(
            HttpMethod.Patch,
            $"api/users/{userId}/status",
            new ChangeUserStatusRequest { AccountStatus = accountStatus },
            cancellationToken);
    }

    public Task ResetUserPasswordAsync(
        int userId,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        return SendWithoutContentAsync(
            HttpMethod.Post,
            $"api/users/{userId}/reset-password",
            new ResetUserPasswordRequest { NewPassword = newPassword },
            cancellationToken);
    }

    // ---- Categories -----------------------------------------------------

    public Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(
        string? search = null,
        int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        if (departmentId is int scopedDepartmentId)
        {
            query.Add("departmentId=" + scopedDepartmentId);
        }

        var path = "api/categories";
        if (query.Count > 0)
        {
            path += "?" + string.Join("&", query);
        }

        return SendAsync<IReadOnlyList<CategoryDto>>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    public Task<CategoryDto> CreateCategoryAsync(
        CreateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<CategoryDto>(
            HttpMethod.Post,
            "api/categories",
            request,
            cancellationToken);
    }

    public Task<CategoryDto> UpdateCategoryAsync(
        int categoryId,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<CategoryDto>(
            HttpMethod.Put,
            $"api/categories/{categoryId}",
            request,
            cancellationToken);
    }

    public Task DeleteCategoryAsync(
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        return SendWithoutContentAsync(
            HttpMethod.Delete,
            $"api/categories/{categoryId}",
            null,
            cancellationToken);
    }

    // ---- Documents ------------------------------------------------------

    public Task<IReadOnlyList<DocumentDto>> GetDocumentsAsync(
        string? search = null,
        int? departmentId = null,
        int? categoryId = null,
        string? status = null,
        bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        if (departmentId is int scoped)
        {
            query.Add("departmentId=" + scoped);
        }

        if (categoryId is int category)
        {
            query.Add("categoryId=" + category);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query.Add("status=" + Uri.EscapeDataString(status.Trim()));
        }

        if (includeArchived)
        {
            query.Add("includeArchived=true");
        }

        var path = "api/documents";
        if (query.Count > 0)
        {
            path += "?" + string.Join("&", query);
        }

        return SendAsync<IReadOnlyList<DocumentDto>>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    public Task<DocumentDetailDto> GetDocumentAsync(
        int documentId,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<DocumentDetailDto>(
            HttpMethod.Get,
            $"api/documents/{documentId}",
            null,
            cancellationToken);
    }

    public Task<DocumentDto> CreateDocumentAsync(
        CreateDocumentRequest request,
        string filePath,
        CancellationToken cancellationToken = default)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(request.Title), "Title");
        content.Add(new StringContent(request.Description ?? string.Empty), "Description");
        content.Add(new StringContent(request.ReferenceNo ?? string.Empty), "ReferenceNo");
        content.Add(new StringContent(request.DocumentDate.ToString("yyyy-MM-dd")), "DocumentDate");
        content.Add(new StringContent(request.CategoryId.ToString()), "CategoryId");
        if (request.DepartmentId is int departmentId)
        {
            content.Add(new StringContent(departmentId.ToString()), "DepartmentId");
        }

        content.Add(new StringContent(request.VisibilityScope), "VisibilityScope");
        content.Add(new StringContent(request.OfflineAllowed ? "true" : "false"), "OfflineAllowed");
        content.Add(new StringContent(request.ChangeDescription ?? string.Empty), "ChangeDescription");
        content.Add(CreateFileContent(filePath), "file", Path.GetFileName(filePath));

        return SendMultipartAsync<DocumentDto>("api/documents", content, cancellationToken);
    }

    public Task<DocumentDto> UpdateDocumentAsync(
        int documentId,
        UpdateDocumentRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<DocumentDto>(
            HttpMethod.Put,
            $"api/documents/{documentId}",
            request,
            cancellationToken);
    }

    public Task<DocumentDto> UploadVersionAsync(
        int documentId,
        string filePath,
        string? changeDescription,
        CancellationToken cancellationToken = default)
    {
        var content = new MultipartFormDataContent();
        content.Add(new StringContent(changeDescription ?? string.Empty), "ChangeDescription");
        content.Add(CreateFileContent(filePath), "file", Path.GetFileName(filePath));

        return SendMultipartAsync<DocumentDto>(
            $"api/documents/{documentId}/versions",
            content,
            cancellationToken);
    }

    public Task<IReadOnlyList<ApprovalInboxItemDto>> SubmitForApprovalAsync(
        int documentId,
        int? versionId,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<ApprovalInboxItemDto>>(
            HttpMethod.Post,
            $"api/documents/{documentId}/submit-approval",
            new SubmitApprovalRequest { VersionId = versionId },
            cancellationToken);
    }

    public Task WithdrawApprovalAsync(
        int documentId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        return SendWithoutContentAsync(
            HttpMethod.Post,
            $"api/documents/{documentId}/withdraw-approval",
            new WithdrawApprovalRequest { Reason = reason },
            cancellationToken);
    }

    public async Task DownloadDocumentVersionAsync(
        int documentId,
        int versionId,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(
            HttpMethod.Get,
            $"api/documents/{documentId}/versions/{versionId}/download",
            null);
        using var response = await ExecuteAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateApiExceptionAsync(response, cancellationToken);
        }

        await using var target = File.Create(destinationPath);
        await response.Content.CopyToAsync(target, cancellationToken);
    }

    // ---- Approvals ------------------------------------------------------

    public Task<IReadOnlyList<ApprovalInboxItemDto>> GetApprovalInboxAsync(
        bool includeCompleted,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<ApprovalInboxItemDto>>(
            HttpMethod.Get,
            "api/approvals/inbox?includeCompleted=" + (includeCompleted ? "true" : "false"),
            null,
            cancellationToken);
    }

    public Task<ApprovalRequestDetailDto> GetApprovalAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<ApprovalRequestDetailDto>(
            HttpMethod.Get,
            $"api/approvals/{requestId}",
            null,
            cancellationToken);
    }

    public Task<ApprovalInboxItemDto> DecideApprovalAsync(
        int requestId,
        string decision,
        string? comments,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<ApprovalInboxItemDto>(
            HttpMethod.Post,
            $"api/approvals/{requestId}/decision",
            new ApprovalDecisionRequest
            {
                Decision = decision,
                Comments = comments
            },
            cancellationToken);
    }

    public Task<IReadOnlyList<ApprovalRoutingRuleDto>> GetRoutingRulesAsync(
        int? categoryId,
        CancellationToken cancellationToken = default)
    {
        var path = "api/approvals/rules";
        if (categoryId is int category)
        {
            path += "?categoryId=" + category;
        }

        return SendAsync<IReadOnlyList<ApprovalRoutingRuleDto>>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    public Task<ApprovalRoutingRuleDto> CreateRoutingRuleAsync(
        CreateRoutingRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<ApprovalRoutingRuleDto>(
            HttpMethod.Post,
            "api/approvals/rules",
            request,
            cancellationToken);
    }

    public Task<ApprovalRoutingRuleDto> UpdateRoutingRuleAsync(
        int ruleId,
        UpdateRoutingRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<ApprovalRoutingRuleDto>(
            HttpMethod.Put,
            $"api/approvals/rules/{ruleId}",
            request,
            cancellationToken);
    }

    public Task DeleteRoutingRuleAsync(
        int ruleId,
        CancellationToken cancellationToken = default)
    {
        return SendWithoutContentAsync(
            HttpMethod.Delete,
            $"api/approvals/rules/{ruleId}",
            null,
            cancellationToken);
    }

    public Task<IReadOnlyList<EligibleApproverDto>> GetEligibleApproversAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<EligibleApproverDto>>(
            HttpMethod.Get,
            "api/approvals/eligible-approvers",
            null,
            cancellationToken);
    }

    // ---- Archive --------------------------------------------------------

    public Task<IReadOnlyList<ArchiveRecordDto>> GetArchiveAsync(
        string? search = null,
        int? departmentId = null,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        if (departmentId is int scoped)
        {
            query.Add("departmentId=" + scoped);
        }

        if (fromDate is DateOnly from)
        {
            query.Add("fromDate=" + from.ToString("yyyy-MM-dd"));
        }

        if (toDate is DateOnly to)
        {
            query.Add("toDate=" + to.ToString("yyyy-MM-dd"));
        }

        var path = "api/archive";
        if (query.Count > 0)
        {
            path += "?" + string.Join("&", query);
        }

        return SendAsync<IReadOnlyList<ArchiveRecordDto>>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    public Task<ArchiveRecordDto> ArchiveDocumentAsync(
        ArchiveDocumentRequest request,
        CancellationToken cancellationToken = default)
    {
        return SendAsync<ArchiveRecordDto>(
            HttpMethod.Post,
            "api/archive",
            request,
            cancellationToken);
    }

    // ---- Reports --------------------------------------------------------

    public Task<IReadOnlyList<ReportDefinitionDto>> GetReportDefinitionsAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<ReportDefinitionDto>>(
            HttpMethod.Get,
            "api/reports",
            null,
            cancellationToken);
    }

    public Task<ReportResultDto> RunReportAsync(
        string reportKey,
        DateOnly? fromDate = null,
        DateOnly? toDate = null,
        int? departmentId = null,
        int? categoryId = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (fromDate is DateOnly from)
        {
            query.Add("fromDate=" + from.ToString("yyyy-MM-dd"));
        }

        if (toDate is DateOnly to)
        {
            query.Add("toDate=" + to.ToString("yyyy-MM-dd"));
        }

        if (departmentId is int scoped)
        {
            query.Add("departmentId=" + scoped);
        }

        if (categoryId is int category)
        {
            query.Add("categoryId=" + category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        var path = "api/reports/" + Uri.EscapeDataString(reportKey);
        if (query.Count > 0)
        {
            path += "?" + string.Join("&", query);
        }

        return SendAsync<ReportResultDto>(
            HttpMethod.Get,
            path,
            null,
            cancellationToken);
    }

    // ---- Activity and backups ------------------------------------------

    public Task<IReadOnlyList<ActivityLogDto>> GetActivityAsync(
        string? search = null,
        string? activityType = null,
        int take = 250,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string> { "take=" + take };
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(activityType))
        {
            query.Add("activityType=" + Uri.EscapeDataString(activityType.Trim()));
        }

        return SendAsync<IReadOnlyList<ActivityLogDto>>(
            HttpMethod.Get,
            "api/activity?" + string.Join("&", query),
            null,
            cancellationToken);
    }

    public Task<IReadOnlyList<BackupFileDto>> GetBackupsAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<IReadOnlyList<BackupFileDto>>(
            HttpMethod.Get,
            "api/backup",
            null,
            cancellationToken);
    }

    public Task<BackupResultDto> CreateBackupAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<BackupResultDto>(
            HttpMethod.Post,
            "api/backup",
            null,
            cancellationToken);
    }

    public Task<RestoreVerificationResultDto> VerifyRestoreAsync(
        CancellationToken cancellationToken = default)
    {
        return SendAsync<RestoreVerificationResultDto>(
            HttpMethod.Post,
            "api/backup/verify-restore",
            null,
            cancellationToken);
    }

    // ---- Transport ------------------------------------------------------

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, path, body);
        var response = await ExecuteAsync(request, cancellationToken);

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateApiExceptionAsync(response, cancellationToken);
            }

            var payload = await response.Content.ReadFromJsonAsync<T>(
                JsonOptions,
                cancellationToken);

            if (payload is null)
            {
                throw new ApiException(
                    "The DocuTrack server returned an empty response.",
                    (int)response.StatusCode);
            }

            return payload;
        }
    }

    private async Task SendWithoutContentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = CreateRequest(method, path, body);
        var response = await ExecuteAsync(request, cancellationToken);

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await CreateApiExceptionAsync(response, cancellationToken);
            }
        }
    }

    private async Task<T> SendMultipartAsync<T>(
        string path,
        MultipartFormDataContent content,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = content
        };

        if (!string.IsNullOrWhiteSpace(_token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        }

        using var response = await ExecuteAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw await CreateApiExceptionAsync(response, cancellationToken);
        }

        var payload = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
        if (payload is null)
        {
            throw new ApiException(
                "The DocuTrack server returned an empty response.",
                (int)response.StatusCode);
        }

        return payload;
    }

    private static ByteArrayContent CreateFileContent(string filePath)
    {
        var bytes = File.ReadAllBytes(filePath);
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return content;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        if (!string.IsNullOrWhiteSpace(_token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        }

        return request;
    }

    private async Task<HttpResponseMessage> ExecuteAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new ApiException(
                "Unable to reach the DocuTrack server at " + BaseAddress + ". " +
                "Confirm the backend is running and that the development HTTPS " +
                "certificate is trusted (dotnet dev-certs https --trust).",
                isConnectionFailure: true)
            {
                Source = exception.Message
            };
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException(
                "The DocuTrack server did not respond in time. Check that the " +
                "backend is running and try again.",
                isConnectionFailure: true);
        }
    }

    private static async Task<ApiException> CreateApiExceptionAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        ApiErrorResponse? error = null;

        try
        {
            error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>(
                JsonOptions,
                cancellationToken);
        }
        catch (JsonException)
        {
            // Non-JSON error body; fall back to the status code message below.
        }
        catch (NotSupportedException)
        {
            // Unexpected content type; fall back to the status code message below.
        }

        var message = error?.Message;
        if (string.IsNullOrWhiteSpace(message))
        {
            message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Your session is no longer valid. Please sign in again.",
                HttpStatusCode.Forbidden => "You are not authorized to perform this operation.",
                HttpStatusCode.NotFound => "The requested record was not found.",
                _ => $"The DocuTrack server rejected the request ({(int)response.StatusCode})."
            };
        }

        return new ApiException(
            message,
            (int)response.StatusCode,
            error?.ErrorCode,
            error?.Errors);
    }
}
