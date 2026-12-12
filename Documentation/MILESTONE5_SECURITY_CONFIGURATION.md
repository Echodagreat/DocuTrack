# Milestone 5 security configuration

The backend requires JWT configuration at startup. Do not commit signing keys,
bootstrap passwords, or other secret values.

## Required JWT settings

Configure these values for every environment:

| Setting | Requirement |
|---|---|
| `Jwt:Issuer` | Non-empty issuer identifier |
| `Jwt:Audience` | Non-empty audience identifier |
| `Jwt:SigningKey` | Secret containing at least 32 UTF-8 bytes |
| `Jwt:AccessTokenLifetimeMinutes` | Integer from 1 through 1440 |

Use distinct signing keys for Development and deployed environments. Generate
the signing key with an approved cryptographically secure secret manager or
random generator; do not use a memorable phrase. Rotating the key invalidates
existing JWTs and changes the HMAC fingerprints used by shared login throttling.

For Development, the backend project has a `UserSecretsId`. Store values with
the .NET User Secrets tool from `Backend\DocuTrack.Backend`, or configure
environment variables. ASP.NET Core environment-variable names use double
underscores, for example `Jwt__Issuer`, `Jwt__Audience`, `Jwt__SigningKey`, and
`Jwt__AccessTokenLifetimeMinutes`.

## Optional Development bootstrap

The Development-only bootstrap reads:

- `BootstrapSuperAdmin:FullName`
- `BootstrapSuperAdmin:Email`
- `BootstrapSuperAdmin:Password`

Set these only in Development User Secrets or environment variables. If email
or password is absent, startup skips bootstrap without querying for an account.
Bootstrap additionally requires successful validation of the approved runtime
database target. Bootstrap skips when a Super Admin already exists. The service
does not log the password. No credentials are included in this document, and no
account is created by configuring these settings alone outside Development.

Do not expose a Development backend to untrusted networks. Production must use
managed secret configuration and HTTPS; the backend must never pass its SQL
Server connection string or credentials to the desktop application.

## Development Environment Safety implementation

The approved isolated Development targets are:

- SQL Server endpoint: `localhost`
- SQL Server catalog: `DocuTrack_Development`
- Storage root: `D:\Codes\C#\DocuTrack_DevelopmentStorage`

The protected `DocuTrack` catalog and the protected workspace storage root are
prohibited. The base appsettings file must not contain a fallback connection
string or unsafe storage path. Supply the runtime connection through approved
User Secrets or environment configuration using
`ConnectionStrings__DocuTrackConnection`. EF Core design-time tools require
`DOCUTRACK_DESIGNTIME_CONNECTION`; the design-time factory has no fallback.

Runtime and design-time validation independently require the approved endpoint
and catalog and reject unapproved connection-string options, including
failover/alternate-target options. Only explicitly allowed connection options
are accepted; new options require review. Storage validation requires an
absolute approved path, separator-aware protected-workspace containment checks,
and Windows reparse-point inspection. Confirmed absence is distinct from an
inspection error: only the missing approved storage leaf may be accepted, and
only after the drive root and all parent segments have been confirmed. A
missing drive/root or ancestor, inaccessible segment, or reparse point is
rejected. The directory remains unprovisioned.

This storage check is not an atomic filesystem boundary. A path component may
change after startup validation, and this phase does not implement handle-based
storage I/O. Any future storage provider must use restrictive ACLs and
handle-based operations that prevent following reparse points. On non-Windows
hosts, storage-path inspection fails closed.

Database validation checks the configured endpoint and catalog strings; it does
not attest the identity of the SQL Server reached through DNS, local SQL client
aliases, or host configuration. No connection was made to verify endpoint
resolution or the catalog.

Bootstrap validates the effective runtime connection string in the service
before checking credentials or querying the store. Missing credentials remain
a no-op. Invalid targets cannot create or reset a Super Admin account.

The remediated configuration was implemented without provisioning or connecting
to `DocuTrack_Development`, creating storage, running migrations, or starting the
application. Automated tests use isolated fakes and do not connect to SQL Server.
Those tests exercise configuration and service registration without resolving a
database context; they do not prove availability of the approved SQL Server
catalog or storage path. The Phase 2B focused safety and bootstrap test run
passed 42 tests; the solution build succeeded with zero warnings and errors.

The existing EF Core mapping issue involving nullable `User.DepartmentId` in a
composite alternate key remains unresolved. It is a separate model-design
defect, not a Development target-validation behavior. No entity configuration,
migration, schema, or department-integrity rule was changed to address it.
