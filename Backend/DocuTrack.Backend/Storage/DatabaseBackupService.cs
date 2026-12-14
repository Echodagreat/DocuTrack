using System.Data;
using DocuTrack.Backend.Configuration;
using DocuTrack.Domain.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace DocuTrack.Backend.Storage;

/// <summary>
/// Creates SQL Server backups of the approved development catalog and verifies a
/// restore into a disposable, isolated database. The protected production
/// catalog is never used.
/// </summary>
public sealed class DatabaseBackupService : IDatabaseBackupService
{
    private const string ApprovedDatabaseName = "DocuTrack_Development";
    private const string RestoreDatabasePrefix = "DocuTrack_Development_RestoreVerify_";

    private readonly IConfiguration _configuration;
    private readonly BackupOptions _options;

    public DatabaseBackupService(
        IConfiguration configuration,
        IOptions<BackupOptions> options)
    {
        _configuration = configuration;
        _options = options.Value;
    }

    public async Task<BackupInfo> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        var connectionString = GetApprovedConnectionString();
        Directory.CreateDirectory(_options.Directory);

        var fileName = $"{ApprovedDatabaseName}_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}.bak";
        var fullPath = Path.Combine(_options.Directory, fileName);
        if (File.Exists(fullPath))
        {
            throw new IOException("A backup with the generated name already exists; refusing to overwrite it.");
        }

        await using (var connection = new SqlConnection(connectionString))
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandTimeout = 300;
            command.CommandText =
                $"BACKUP DATABASE [{ApprovedDatabaseName}] TO DISK = @path WITH COPY_ONLY, CHECKSUM, INIT, STATS = 25";
            command.Parameters.Add(new SqlParameter("@path", SqlDbType.NVarChar, 4000) { Value = fullPath });
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        var file = new FileInfo(fullPath);
        if (!file.Exists || file.Length <= 0)
        {
            throw new IOException("SQL Server reported success but the backup file is missing or empty.");
        }

        return new BackupInfo(file.Name, file.Length, file.CreationTimeUtc);
    }

    public Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_options.Directory))
        {
            return Task.FromResult<IReadOnlyList<BackupInfo>>(Array.Empty<BackupInfo>());
        }

        var backups = new DirectoryInfo(_options.Directory)
            .GetFiles("*.bak", SearchOption.TopDirectoryOnly)
            .OrderByDescending(file => file.CreationTimeUtc)
            .Select(file => new BackupInfo(file.Name, file.Length, file.CreationTimeUtc))
            .ToArray();

        return Task.FromResult<IReadOnlyList<BackupInfo>>(backups);
    }

    public async Task<RestoreVerificationInfo> VerifyLatestRestoreAsync(
        CancellationToken cancellationToken = default)
    {
        var latest = (await ListBackupsAsync(cancellationToken)).FirstOrDefault()
            ?? throw new InvalidOperationException("No backup file is available to verify.");

        var backupPath = Path.Combine(_options.Directory, latest.FileName);
        var targetDatabase = RestoreDatabasePrefix + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
        if (!targetDatabase.StartsWith(RestoreDatabasePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Restore target validation failed.");
        }

        var connectionString = GetApprovedConnectionString();
        var masterBuilder = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        };

        var fileList = new List<(string LogicalName, string Type)>();
        string dataPath;
        string logPath;

        await using (var master = new SqlConnection(masterBuilder.ConnectionString))
        {
            await master.OpenAsync(cancellationToken);

            await using (var fileListCommand = master.CreateCommand())
            {
                fileListCommand.CommandTimeout = 120;
                fileListCommand.CommandText = "RESTORE FILELISTONLY FROM DISK = @path";
                fileListCommand.Parameters.Add(new SqlParameter("@path", SqlDbType.NVarChar, 4000) { Value = backupPath });
                await using var reader = await fileListCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    fileList.Add((
                        reader.GetString(reader.GetOrdinal("LogicalName")),
                        reader.GetString(reader.GetOrdinal("Type"))));
                }
            }

            if (fileList.Count == 0)
            {
                throw new InvalidOperationException("The backup did not report any database files.");
            }

            await using var pathsCommand = master.CreateCommand();
            pathsCommand.CommandText =
                "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(4000)), " +
                "CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(4000))";
            await using var pathsReader = await pathsCommand.ExecuteReaderAsync(cancellationToken);
            if (!await pathsReader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException("Could not determine the SQL Server default data path.");
            }

            dataPath = pathsReader.GetString(0);
            logPath = pathsReader.GetString(1);
        }

        var moveClauses = new List<string>();
        var index = 0;
        foreach (var file in fileList)
        {
            index++;
            var isLog = string.Equals(file.Type, "L", StringComparison.OrdinalIgnoreCase);
            var extension = isLog ? ".ldf" : ".mdf";
            var destination = Path.Combine(
                isLog ? logPath : dataPath,
                targetDatabase + (index > 1 ? "_" + index : string.Empty) + extension);
            moveClauses.Add($"MOVE N'{file.LogicalName.Replace("'", "''")}' TO N'{destination.Replace("'", "''")}'");
        }

        var restored = false;
        try
        {
            await using (var master = new SqlConnection(masterBuilder.ConnectionString))
            {
                await master.OpenAsync(cancellationToken);
                await using var restore = master.CreateCommand();
                restore.CommandTimeout = 600;
                restore.CommandText =
                    $"RESTORE DATABASE [{targetDatabase}] FROM DISK = @path WITH " +
                    string.Join(", ", moveClauses) +
                    ", RECOVERY, STATS = 25";
                restore.Parameters.Add(new SqlParameter("@path", SqlDbType.NVarChar, 4000) { Value = backupPath });
                await restore.ExecuteNonQueryAsync(cancellationToken);
            }

            restored = true;

            var restoredBuilder = new SqlConnectionStringBuilder(connectionString)
            {
                InitialCatalog = targetDatabase
            };

            int tableCount;
            int userCount;
            int documentCount;
            await using (var restoredConnection = new SqlConnection(restoredBuilder.ConnectionString))
            {
                await restoredConnection.OpenAsync(cancellationToken);

                await using var count = restoredConnection.CreateCommand();
                count.CommandText =
                    "SELECT (SELECT COUNT(*) FROM sys.tables), " +
                    "(SELECT COUNT(*) FROM USERS), " +
                    "(SELECT COUNT(*) FROM DOCUMENTS)";
                await using var reader = await count.ExecuteReaderAsync(cancellationToken);
                await reader.ReadAsync(cancellationToken);
                tableCount = reader.GetInt32(0);
                userCount = reader.GetInt32(1);
                documentCount = reader.GetInt32(2);
            }

            return new RestoreVerificationInfo(
                targetDatabase,
                true,
                tableCount,
                userCount,
                documentCount,
                "Backup restored into an isolated verification database and table/row counts were read successfully.");
        }
        finally
        {
            if (restored)
            {
                await DropDatabaseAsync(masterBuilder.ConnectionString, targetDatabase, cancellationToken);
            }
        }
    }

    private string GetApprovedConnectionString()
    {
        var connectionString = _configuration.GetConnectionString("DocuTrackConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("A development database connection is required.");
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(builder.InitialCatalog, ApprovedDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Backup and restore are restricted to the approved development database.");
        }

        return connectionString;
    }

    private static async Task DropDatabaseAsync(
        string masterConnectionString,
        string databaseName,
        CancellationToken cancellationToken)
    {
        if (!databaseName.StartsWith(RestoreDatabasePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to drop a database outside the restore-verification prefix.");
        }

        await using var master = new SqlConnection(masterConnectionString);
        await master.OpenAsync(CancellationToken.None);
        await using var drop = master.CreateCommand();
        drop.CommandTimeout = 120;
        drop.CommandText =
            $"IF DB_ID(N'{databaseName.Replace("'", "''")}') IS NOT NULL " +
            $"BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
            $"DROP DATABASE [{databaseName}]; END";
        await drop.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
