namespace DocuTrack.Backend.Configuration;

public enum ReparsePointInspectionStatus
{
    ConfirmedAbsent,
    PresentAndNotReparsePoint,
    ReparsePoint,
    CannotInspect
}

public interface IWindowsPathInspector
{
    ReparsePointInspectionStatus Inspect(string path);
}

public sealed class WindowsPathInspector : IWindowsPathInspector
{
    public ReparsePointInspectionStatus Inspect(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return ReparsePointInspectionStatus.CannotInspect;
        }

        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                return ReparsePointInspectionStatus.ReparsePoint;
            }

            return (attributes & FileAttributes.Directory) != 0
                ? ReparsePointInspectionStatus.PresentAndNotReparsePoint
                : ReparsePointInspectionStatus.CannotInspect;
        }
        catch (FileNotFoundException)
        {
            return ConfirmMissingChild(path);
        }
        catch (DirectoryNotFoundException)
        {
            return ConfirmMissingChild(path);
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException ||
            exception is IOException ||
            exception is ArgumentException ||
            exception is NotSupportedException ||
            exception is System.Security.SecurityException)
        {
            return ReparsePointInspectionStatus.CannotInspect;
        }
    }

    private static ReparsePointInspectionStatus ConfirmMissingChild(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(root) ||
            string.Equals(
                fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            return ReparsePointInspectionStatus.CannotInspect;
        }

        var parent = Path.GetDirectoryName(fullPath);
        var childName = Path.GetFileName(fullPath);
        if (string.IsNullOrEmpty(parent) || string.IsNullOrEmpty(childName))
        {
            return ReparsePointInspectionStatus.CannotInspect;
        }

        try
        {
            var parentAttributes = File.GetAttributes(parent);
            if ((parentAttributes & FileAttributes.Directory) == 0 ||
                (parentAttributes & FileAttributes.ReparsePoint) != 0)
            {
                return ReparsePointInspectionStatus.CannotInspect;
            }

            foreach (var entry in Directory.EnumerateFileSystemEntries(parent))
            {
                if (string.Equals(
                        Path.GetFileName(entry),
                        childName,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return ReparsePointInspectionStatus.CannotInspect;
                }
            }

            return ReparsePointInspectionStatus.ConfirmedAbsent;
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException ||
            exception is IOException ||
            exception is ArgumentException ||
            exception is NotSupportedException ||
            exception is System.Security.SecurityException)
        {
            return ReparsePointInspectionStatus.CannotInspect;
        }
    }
}

/// <summary>
/// Fail-closed validation for the approved Development storage location.
/// </summary>
public static class DevelopmentStoragePathValidator
{
    public const string ApprovedStorageRoot = @"D:\Codes\C#\DocuTrack_DevelopmentStorage";
    public const string ProtectedWorkspaceRoot = @"D:\Codes\C#\DocuTrack";

    public static bool TryValidate(
        string? configuredPath,
        out string normalizedPath,
        out string error)
    {
        return TryValidate(
            configuredPath,
            new WindowsPathInspector(),
            out normalizedPath,
            out error);
    }

    public static bool TryValidate(
        string? configuredPath,
        IWindowsPathInspector pathInspector,
        out string normalizedPath,
        out string error)
    {
        normalizedPath = string.Empty;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            error = "The Development storage root is missing or blank.";
            return false;
        }

        if (!Path.IsPathFullyQualified(configuredPath))
        {
            error = "The Development storage root must be an absolute Windows path.";
            return false;
        }

        try
        {
            normalizedPath = Path.GetFullPath(configuredPath).TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);

            if (!string.Equals(
                    normalizedPath,
                    ApprovedStorageRoot,
                    StringComparison.OrdinalIgnoreCase))
            {
                error = "The Development storage root is not the approved storage location.";
                return false;
            }

            var protectedRoot = Path.GetFullPath(ProtectedWorkspaceRoot).TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            if (IsContainedBy(normalizedPath, protectedRoot))
            {
                error = "The Development storage root resolves inside the protected workspace.";
                return false;
            }
        }
        catch (Exception exception) when (
            exception is ArgumentException ||
            exception is NotSupportedException ||
            exception is PathTooLongException)
        {
            error = "The Development storage root is malformed or invalid.";
            return false;
        }

        var inspection = InspectExistingSegments(normalizedPath, pathInspector);
        if (inspection == ReparsePointInspectionStatus.ReparsePoint)
        {
            error = "The Development storage root or an existing parent is a junction or reparse point.";
            return false;
        }

        if (inspection == ReparsePointInspectionStatus.CannotInspect)
        {
            error = "A storage path segment could not be inspected safely.";
            return false;
        }

        return true;
    }

    public static bool IsContainedBy(string candidatePath, string containmentRoot)
    {
        var candidate = candidatePath.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
        var root = containmentRoot.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);

        if (string.Equals(candidate, root, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var rootWithSeparator = root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase);
    }

    private static ReparsePointInspectionStatus InspectExistingSegments(
        string normalizedPath,
        IWindowsPathInspector pathInspector)
    {
        var root = Path.GetPathRoot(normalizedPath);
        if (string.IsNullOrEmpty(root))
        {
            return ReparsePointInspectionStatus.CannotInspect;
        }

        var rootInspection = pathInspector.Inspect(root);
        if (rootInspection != ReparsePointInspectionStatus.PresentAndNotReparsePoint)
        {
            return rootInspection == ReparsePointInspectionStatus.ConfirmedAbsent
                ? ReparsePointInspectionStatus.CannotInspect
                : rootInspection;
        }

        var relativePath = normalizedPath[root.Length..].TrimStart(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);
        var segments = relativePath.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var index = 0; index < segments.Length; index++)
        {
            current = Path.Combine(current, segments[index]);
            var result = pathInspector.Inspect(current);
            if (result == ReparsePointInspectionStatus.ConfirmedAbsent)
            {
                return index == segments.Length - 1
                    ? ReparsePointInspectionStatus.ConfirmedAbsent
                    : ReparsePointInspectionStatus.CannotInspect;
            }

            if (result != ReparsePointInspectionStatus.PresentAndNotReparsePoint)
            {
                return result;
            }
        }

        return ReparsePointInspectionStatus.PresentAndNotReparsePoint;
    }
}
