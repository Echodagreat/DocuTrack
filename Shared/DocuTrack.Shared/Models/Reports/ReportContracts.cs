namespace DocuTrack.Shared.Models.Reports;

/// <summary>
/// A generated report. Rows are positional cells so the desktop can render any
/// report shape without hardcoded columns.
/// </summary>
public sealed class ReportResultDto
{
    public string ReportKey { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public DateTime GeneratedAtUtc { get; init; }
    public string ScopeLabel { get; init; } = string.Empty;
    public IReadOnlyList<string> Filters { get; init; } = Array.Empty<string>();
    public IReadOnlyList<ReportColumnDto> Columns { get; init; } = Array.Empty<ReportColumnDto>();
    public IReadOnlyList<ReportRowDto> Rows { get; init; } = Array.Empty<ReportRowDto>();
    public IReadOnlyList<ReportSummaryItemDto> Summary { get; init; } = Array.Empty<ReportSummaryItemDto>();
    public int RowCount { get; init; }
}

public sealed class ReportColumnDto
{
    public string Header { get; init; } = string.Empty;
    public double Width { get; init; } = 140;
}

public sealed class ReportRowDto
{
    public IReadOnlyList<string> Cells { get; init; } = Array.Empty<string>();
}

public sealed class ReportSummaryItemDto
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
}

public sealed class ReportDefinitionDto
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool SupportsDateRange { get; init; }
    public bool SupportsCategory { get; init; }
}
