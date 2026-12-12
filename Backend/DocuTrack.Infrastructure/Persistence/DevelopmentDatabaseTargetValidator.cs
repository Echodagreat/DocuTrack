using Microsoft.Data.SqlClient;
using DocuTrack.Application.Security;

namespace DocuTrack.Infrastructure.Persistence;

/// <summary>
/// Fail-closed validation for the approved isolated Development SQL Server target.
/// </summary>
public sealed class DevelopmentDatabaseTargetValidator : IDevelopmentDatabaseTargetValidator
{
    public const string ApprovedEndpoint = "localhost";
    public const string ApprovedCatalog = "DocuTrack_Development";
    private static readonly HashSet<string> AllowedOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "DATASOURCE",
        "INITIALCATALOG",
        "INTEGRATEDSECURITY",
        "USERID",
        "PASSWORD",
        "ENCRYPT",
        "TRUSTSERVERCERTIFICATE",
        "MULTIPLEACTIVERESULTS",
        "CONNECTTIMEOUT",
        "APPLICATIONNAME"
    };

    public bool IsApprovedDevelopmentTarget(string? connectionString) =>
        TryValidate(connectionString, out _);

    public static bool TryValidate(string? connectionString, out string error)
    {
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            error = "The SQL Server connection string is missing or blank.";
            return false;
        }

        try
        {
            if (GetExplicitOptions(connectionString, out var options, out var duplicateOption))
            {
                error = $"SQL Server connection option '{duplicateOption}' is specified more than once.";
                return false;
            }

            var builder = new SqlConnectionStringBuilder(connectionString);
            foreach (var option in options)
            {
                var normalizedOption = NormalizeOptionName(option);
                if (!AllowedOptions.Contains(normalizedOption))
                {
                    error = $"SQL Server connection option '{option}' is not allowed for Development.";
                    return false;
                }
            }

            var server = NormalizeEndpoint(builder.DataSource);
            var catalog = builder.InitialCatalog.Trim();

            if (string.IsNullOrWhiteSpace(server))
            {
                error = "The SQL Server endpoint is missing.";
                return false;
            }

            if (!string.Equals(server, ApprovedEndpoint, StringComparison.OrdinalIgnoreCase))
            {
                error = "The SQL Server endpoint is not the approved Development endpoint.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(catalog))
            {
                error = "The SQL Server database/catalog is missing.";
                return false;
            }

            if (string.Equals(catalog, "DocuTrack", StringComparison.OrdinalIgnoreCase))
            {
                error = "The protected DocuTrack database/catalog is prohibited.";
                return false;
            }

            if (!string.Equals(catalog, ApprovedCatalog, StringComparison.OrdinalIgnoreCase))
            {
                error = "The SQL Server database/catalog is not the approved Development catalog.";
                return false;
            }

            return true;
        }
        catch (ArgumentException)
        {
            error = "The SQL Server connection string is malformed.";
            return false;
        }
        catch (FormatException)
        {
            error = "The SQL Server connection string is malformed.";
            return false;
        }
    }

    private static string NormalizeEndpoint(string? dataSource)
    {
        if (string.IsNullOrWhiteSpace(dataSource))
        {
            return string.Empty;
        }

        return dataSource.Trim();
    }

    private static bool GetExplicitOptions(
        string connectionString,
        out List<string> options,
        out string duplicateOption)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        options = [];
        duplicateOption = string.Empty;
        var segmentStart = 0;
        var inValue = false;
        var quote = '\0';
        var inBraces = false;

        for (var index = 0; index <= connectionString.Length; index++)
        {
            var atEnd = index == connectionString.Length;
            var current = atEnd ? ';' : connectionString[index];

            if (!atEnd && quote != '\0')
            {
                if (current == quote)
                {
                    if (index + 1 < connectionString.Length && connectionString[index + 1] == quote)
                    {
                        index++;
                    }
                    else
                    {
                        quote = '\0';
                    }
                }

                continue;
            }

            if (!atEnd && inBraces)
            {
                if (current == '}')
                {
                    if (index + 1 < connectionString.Length && connectionString[index + 1] == '}')
                    {
                        index++;
                    }
                    else
                    {
                        inBraces = false;
                    }
                }

                continue;
            }

            if (!atEnd && inValue && (current == '"' || current == '\''))
            {
                quote = current;
                continue;
            }

            if (!atEnd && inValue && current == '{')
            {
                inBraces = true;
                continue;
            }

            if (!atEnd && current == '=' && !inValue)
            {
                inValue = true;
                continue;
            }

            if (current != ';')
            {
                continue;
            }

            var segment = connectionString.Substring(segmentStart, index - segmentStart).Trim();
            segmentStart = index + 1;
            inValue = false;
            if (segment.Length == 0)
            {
                continue;
            }

            var equalsIndex = segment.IndexOf('=');
            if (equalsIndex <= 0)
            {
                continue;
            }

            var option = NormalizeOptionName(segment[..equalsIndex]);
            options.Add(segment[..equalsIndex].Trim());
            if (!seen.Add(option))
            {
                duplicateOption = segment[..equalsIndex].Trim();
                return true;
            }
        }

        return false;
    }

    private static string NormalizeOptionName(string option)
    {
        var compact = new string(option
            .Where(character => !char.IsWhiteSpace(character) && character != '_')
            .ToArray());
        return compact.ToUpperInvariant() switch
        {
            "SERVER" or "ADDRESS" or "ADDR" or "NETWORKADDRESS" => "DATASOURCE",
            "DATABASE" => "INITIALCATALOG",
            "TRUSTEDCONNECTION" => "INTEGRATEDSECURITY",
            "UID" => "USERID",
            "PWD" => "PASSWORD",
            "CONNECTIONTIMEOUT" => "CONNECTTIMEOUT",
            "APP" => "APPLICATIONNAME",
            "TRUSTSERVERCERTIFICATE" => "TRUSTSERVERCERTIFICATE",
            _ => compact.ToUpperInvariant()
        };
    }
}
