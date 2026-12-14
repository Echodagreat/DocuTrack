namespace DocuTrack.Shared.Models.Backup;

public sealed class BackupFileDto
{
    public string FileName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

public sealed class BackupResultDto
{
    public string FileName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public DateTime CreatedAtUtc { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed class RestoreVerificationResultDto
{
    public string TargetDatabase { get; init; } = string.Empty;
    public bool Succeeded { get; init; }
    public int TableCount { get; init; }
    public int UserCount { get; init; }
    public int DocumentCount { get; init; }
    public string Message { get; init; } = string.Empty;
}
