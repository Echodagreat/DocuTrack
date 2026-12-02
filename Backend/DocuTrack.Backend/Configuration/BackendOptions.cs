using System.ComponentModel.DataAnnotations;

namespace DocuTrack.Backend.Configuration;

/// <summary>
/// Configuration options for centralized server-side document storage.
/// </summary>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    [Required]
    public string Provider { get; set; } = "Local";

    public string RootPath { get; set; } = string.Empty;

    [Range(1, 524_288_000)]
    public long MaxFileSizeBytes { get; set; } = 26_214_400;
}

/// <summary>
/// Configuration options controlling OpenAPI endpoint exposure.
/// </summary>
public sealed class OpenApiDocumentationOptions
{
    public const string SectionName = "OpenApi";

    public bool Enabled { get; set; }
    public string Title { get; set; } = "DocuTrack API";
    public string Version { get; set; } = "v1";
}
