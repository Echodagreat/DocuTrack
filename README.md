# DocuTrack

DocuTrack is a .NET 9 document and records management application. The solution contains a WPF desktop client, an ASP.NET Core API, shared contracts, domain/application/infrastructure projects, EF Core migrations, and automated security tests.

## Project layout

- `Desktop/DocuTrack.Desktop` — WPF client.
- `Backend/DocuTrack.Backend` — ASP.NET Core API and controllers.
- `Backend/DocuTrack.Application` — application services and authorization checks.
- `Backend/DocuTrack.Domain` — domain entities and interfaces.
- `Backend/DocuTrack.Infrastructure` — SQL Server persistence, migrations, password hashing, JWT, and storage.
- `Shared/DocuTrack.Shared` — API request/response contracts used by the client and backend.
- `Tests/DocuTrack.Security.Tests` — automated security and application tests.
- `Documentation` — architecture, security configuration, workflow, and QA documents.
- `DocuTrack/DocuTrack.sln` — complete solution.

## Requirements

- .NET 9 SDK.
- Windows for the WPF desktop client and local file-storage safety checks.
- A local SQL Server instance and an explicitly approved Development database.

## Configure Development secrets

Never commit connection strings, JWT signing keys, bootstrap passwords, or user-secrets files. The backend project has a .NET User Secrets ID. From `Backend/DocuTrack.Backend`, configure the required values using the .NET Secret Manager or environment variables. Required settings are described in [Development security configuration](Documentation/MILESTONE5_SECURITY_CONFIGURATION.md):

- `ConnectionStrings:DocuTrackConnection` must target `localhost` and the isolated `DocuTrack_Development` catalog only.
- `Jwt:Issuer`, `Jwt:Audience`, `Jwt:SigningKey` (at least 32 UTF-8 bytes), and `Jwt:AccessTokenLifetimeMinutes`.
- `Storage:RootPath` must use the approved Development storage location.
- Optional initial Super Admin bootstrap values are Development-only and must be kept in User Secrets or environment variables.

For a clean clone, copy `Backend/DocuTrack.Backend/appsettings.example.json` to `Backend/DocuTrack.Backend/appsettings.Development.json`. Replace its angle-bracket placeholders with local, non-secret paths and identifiers. Keep `ConnectionStrings:DocuTrackConnection` and `Jwt:SigningKey` empty in that file and supply them through User Secrets or environment variables. The storage root must satisfy the existing Development path validator; an arbitrary path may be rejected. Set the backup directory to a local path accessible to both the API process and the SQL Server service. The Development appsettings file is ignored by Git.

The application validates the runtime and design-time database target and rejects the protected `DocuTrack` catalog. EF Core design-time operations additionally require `DOCUTRACK_DESIGNTIME_CONNECTION` to be explicitly configured with the approved Development target. Do not run migrations until you have independently checked that the effective connection targets only `localhost / DocuTrack_Development`.

## Configure the desktop client

Copy `Desktop/DocuTrack.Desktop/appsettings.example.json` to `Desktop/DocuTrack.Desktop/appsettings.json` and set `ApiBaseUrl` to the API URL for your local environment. The local file is ignored by Git. This setting contains no credentials.

## Build and test

From the repository root:

```powershell
dotnet restore .\DocuTrack\DocuTrack.sln
dotnet build .\DocuTrack\DocuTrack.sln --no-restore
dotnet test .\DocuTrack\DocuTrack.sln --no-build
```

Run the backend and desktop client from their respective project directories after configuring local settings and confirming the Development database target. The backend launch profiles use localhost URLs. Do not expose a Development service to an untrusted network.

## Local files excluded from publication

The repository ignore rules exclude build output, IDE state, local appsettings, User Secrets, local database files, runtime uploads/storage, and backup artifacts. The initial publication also excludes the QA verification scripts, QA evidence, temporary QA account identifiers, and `TEMP_DEV_WORKFLOW_FIXTURE.txt`. These QA files remain local and are not part of the published source inventory.
