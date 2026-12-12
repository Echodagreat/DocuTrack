namespace DocuTrack.Application.Security;

public interface IDevelopmentDatabaseTargetValidator
{
    bool IsApprovedDevelopmentTarget(string? connectionString);
}
