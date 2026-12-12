# DocuTrack Complete Project Handoff

**Inspection scope:** read-only inspection of `D:\Codes\C#\DocuTrack_Milestone5_WorkingCopy` only, plus historical facts explicitly identified below. No build, test, EF command, SQL command, database connection, or migration operation was performed for this handoff. No read inspection of the protected original was performed; however, a relative-path patch operation accidentally created an unintended file there, disclosed in Section 14. The authorized handoff target is this working-copy file.

## Status labels used in this report

- **VERIFIED BY CURRENT INSPECTION** — observed in working-copy files or read-only Git/configuration output during this handoff.
- **HISTORICAL RESULT** — reported by an earlier task or project record; not rerun here.
- **OWNER-APPROVED DECISION** — an accepted business/architecture rule. Approval of a design is not approval to apply it to a database.
- **PROPOSED / NOT APPROVED** — a design option or operational decision that still needs owner approval.
- **NOT IMPLEMENTED** — no functioning code or end-to-end behavior was found.
- **UNVERIFIED** — cannot be confirmed under the current no-database/no-protected-original inspection limits.

## 1. Executive summary

DocuTrack is an intended centralized Windows desktop document and records management system for multiple departments. The planned product is a WPF desktop client talking over HTTPS to an ASP.NET Core Web API, with SQL Server as the authoritative shared database. It is **not a website**. Its API is the server side used by the desktop client.

**VERIFIED BY CURRENT INSPECTION:** the six-project .NET 9 solution and the 12-entity EF Core model exist. Milestone 5 authentication/security components are present in the working copy: password hashing, JWTs, login/logout/password-change endpoints, database-backed user/role loading, authorization policies and reusable department guards, development-only Super Admin bootstrap, audit/revocation support, and safe-development-target validation. The new Approach C scope-key migration is present as a file but has not been applied in the work described here. The desktop remains an empty WPF shell; it has no login, dashboard, API client, or department-management UI. The API has authentication and health endpoints only; it has no department or document CRUD endpoints.

**HISTORICAL RESULT:** the prior security-test run reported 90 passed and 0 failed, and a later full six-project solution build reported 0 warnings and 0 errors. These results were not repeated for this handoff and do not establish SQL Server behavior. The previous migration review identified a specific defect: `Up` does not drop `IX_USER_ROLE_ASSIGNMENTS_role_id`, while `Down` tries to create that same index. Do not apply or roll back the scope-key migration until that defect and the migration/model history are reviewed and corrected under appropriate authorization.

The first practical result the owner wants is a real desktop Super Admin login, department creation, department listing, and persistence after restarting. That cannot yet be demonstrated: the desktop UI/client, department endpoints, a verified development database, and a verified configured development Super Admin account are missing or unverified.

## 2. Project overview

DocuTrack is intended to replace fragmented departmental document and records handling with one controlled application. It is for a central organization whose departments create, review, approve, retain, archive, find, and report on records while respecting department boundaries and audit requirements.

The intended end-to-end path is:

1. A user signs into the WPF desktop application.
2. The desktop sends authenticated HTTPS requests to the ASP.NET Core API. The desktop must never connect directly to SQL Server or contain SQL credentials.
3. The API authenticates the user and loads current account, department, and role state from the authoritative SQL Server database.
4. The API validates authorization and department/resource scope, persists business records, and writes audit events.
5. Document bytes are stored on server-side storage; the database stores metadata and a server-side storage key, not a local desktop path.
6. Users work online initially. A later offline milestone may use a non-authoritative local cache and a controlled synchronization process.
7. Authorized users eventually receive dashboards, reports, analytics, and visualizations based on persisted data and the same server-side authorization rules.

**NOT IMPLEMENTED:** the business document lifecycle, department management, reports, analytics, server file handling, offline cache, and synchronization are not working end-to-end. The existing security foundation is not by itself a complete product.

## 3. Architecture and technology

| Component | Responsibility and observed state |
|---|---|
| Desktop | C# WPF on `net9.0-windows`; intended to provide the Windows user experience and call the API. Current `App.xaml` launches `MainWindow.xaml`, whose `Grid` is empty. `DocuTrack.Desktop.csproj` references only Shared. |
| Backend | ASP.NET Core 9 Web API using controller-based MVC conventions, bearer authentication, authorization policies, middleware, health checks, and OpenAPI. It is the only intended application layer that accesses the database and storage. |
| Application | Reusable authentication services, business/security rules and guards, independent of WPF and persistence. |
| Domain | Entities, constants, exceptions, and interfaces for core rules. |
| Infrastructure | EF Core 9 SQL Server model, migrations, database-backed authentication/audit persistence, password/JWT implementations, and environment-target validators. |
| Shared | DTOs/contracts used across the desktop and backend. |
| Central database | SQL Server is the authoritative shared data store. The desktop is not to connect directly. |
| Document storage | Intended server-controlled file storage outside the database. The `DOCUMENTS.file_path` value is a storage key/path understood by the server, not a desktop-local path. The current storage setting is validated, but no document storage service was found. |
| Offline/synchronization | Future desktop-local, non-authoritative cache with a bounded authorization lease and server revalidation on synchronization. No SQLite provider, local cache, lease, device registry, or sync worker was found. SQLite is deferred until the offline milestone. |

The approved architecture uses WPF MVVM conventions for desktop features and ASP.NET Core controller/MVC conventions on the API. The overall application is still a Windows desktop product, not an MVC website. The project requirement mentions MVC; the architecture record reconciles it as controller-based MVC on the API and MVVM on WPF.

## 4. Solution and project structure

**VERIFIED BY CURRENT INSPECTION:** solution path:

`D:\Codes\C#\DocuTrack_Milestone5_WorkingCopy\DocuTrack\DocuTrack.sln`

The solution file contains the six application projects below. The separate test project exists under `Tests\` and is not listed as a project in this `.sln`.

| Project/path | Responsibility, dependencies, important code, and status |
|---|---|
| `Desktop\DocuTrack.Desktop\` | WPF `App.xaml`, `App.xaml.cs`, `MainWindow.xaml`, and `MainWindow.xaml.cs`. Targets `net9.0-windows`, references only Shared. **NOT IMPLEMENTED:** login, navigation, MVVM feature screens, API/HTTPS client, dashboard, department UI, offline cache. |
| `Backend\DocuTrack.Domain\` | Core entities/constants/interfaces/exceptions; no project references. Important items include `Entities\User.cs`, `UserRoleAssignment.cs`, `DomainConstants.cs`, and interfaces such as `IUserAuthStore`, `IJwtTokenService`, and `IPasswordHashingService`. Approach C scope properties are in the User and UserRoleAssignment entities. |
| `Shared\DocuTrack.Shared\` | Shared request/response contracts and DTOs; no project references. Auth contracts are in `Models\Auth\AuthContracts.cs`. |
| `Backend\DocuTrack.Application\` | References Domain. Contains `Services\AuthService.cs`, `Services\SuperAdminBootstrapService.cs`, `Security\AuthorizationGuards.cs`, `Security\LoginAttemptTracker.cs`, and password/authorization rules. Reusable guards exist, but business API endpoints do not yet call them. |
| `Backend\DocuTrack.Infrastructure\` | References Application and Domain, uses ASP.NET shared framework, EF Core 9 SQL Server/Design, and JWT packages. Contains `Persistence\DocuTrackDbContext.cs`, twelve entity configurations, migrations/snapshot, `UserAuthStore.cs`, `ActivityAuditStore.cs`, `DevelopmentDatabaseTargetValidator.cs`, `Security\PasswordHashingService.cs`, `JwtTokenService.cs`, and `JwtOptions.cs`. |
| `Backend\DocuTrack.Backend\` | ASP.NET Core 9 Web API; references Shared, Application, and Infrastructure. Important files include `Program.cs`, `Configuration\BackendServiceRegistration.cs`, `Controllers\AuthController.cs`, `Controllers\HealthController.cs`, authentication/authorization middleware, and backend security policy handlers. Current controllers expose auth and health only. |

**VERIFIED BY CURRENT INSPECTION:** the project dependency direction is layered: Domain has no project dependency; Application depends on Domain; Infrastructure depends on Application and Domain; Backend composes Application/Infrastructure and Shared; Desktop currently depends only on Shared. `DocuTrackDbContext` exposes DbSets for the approved twelve domain entities.

## 5. Requirements and implementation status

| Requirement | Status |
|---|---|
| Centralized multi-department records system | **OWNER-APPROVED DECISION; PARTIALLY IMPLEMENTED.** The domain model and architecture support it; operational department/document APIs and UI are absent. |
| SQL Server deployment and safe environment setup | **PARTIALLY IMPLEMENTED / UNVERIFIED.** Development-target validators exist. No connection string is present in either checked-in appsettings file. User Secrets/environment values and live database availability were not inspected. Deployment is not verified. |
| Data synchronization and database/file backup | **NOT IMPLEMENTED.** The architecture requires coordinated central SQL Server and file-storage backup. Retention, RPO/RTO, restore exercises, and deployment topology are **PROPOSED / NOT APPROVED**. Local SQLite is not a backup. |
| MVC architecture | **OWNER-APPROVED DECISION.** API uses controller-based MVC; desktop is WPF and should use MVVM. No website is intended. |
| Reporting, analytics, dashboard, charts | **NOT IMPLEMENTED.** The project requirement is approved; report definitions, formulas, sources, refresh intervals, export formats, and role visibility remain to be designed/approved. |
| Complete business workflows | **NOT IMPLEMENTED.** Approval rules are documented, but no document submission/approval controller or workflow engine was found. Archive behavior is also documented, not implemented. |
| Authentication and authorization | **IMPLEMENTED FOUNDATION; NOT END-TO-END VERIFIED.** Backend components and focused tests exist, but the desktop is not connected and there are no document/department operations to secure. |
| Auditability | **PARTIALLY IMPLEMENTED.** Authentication, access-denial, token-revocation, and login-throttle markers use `ACTIVITY_LOGS`. Business workflow audit and retention policy are missing. |
| Offline work | **DESIGNED / NOT IMPLEMENTED.** The offline architecture is documented; no SQLite package, local database, device enrollment, signed lease, encrypted cache, queue, or synchronization code was found. |
| Department isolation | **REUSABLE SECURITY COMPONENTS IMPLEMENTED; BUSINESS ENFORCEMENT NOT END-TO-END.** Authenticated server context and guards exist. No department/document CRUD endpoints integrate them yet. |

## 6. Approved decisions and business rules

### Roles

The five approved roles are the only application roles:

| Role | Scope and intended boundary |
|---|---|
| Super Admin | System governance, including creating/configuring departments and system administration. Has no department assignment and does not automatically receive any department role. It must not act as a department operational user, Approver, or Records Manager. |
| Department Admin | Administration within the user’s own department, including department-level users/configuration as authorized. Cannot assign Super Admin or other system-scoped roles and cannot act cross-department. |
| Department User | Ordinary operational work in the user’s own department, subject to resource visibility and workflow state. |
| Approver | Can act only on requests assigned to that user, in the same department, while eligible. Self-approval is prohibited. |
| Records Manager | Can manage/archive only eligible approved records in the user’s own department. |

**OWNER-APPROVED DECISION:** ordinary users belong to exactly one department; their department-role assignments must match that department. Super Admin is system-scoped, has `department_id = NULL`, and does not inherit department permissions. Any Super Admin document access would require a separately explicit system permission and audit; the role alone is not a document-access grant.

### Assignment approach and department transfers

The earlier nullable composite alternate-key approach used `(user_id, department_id)`, where `department_id` could be NULL. SQL Server’s composite-FK behavior with a NULL component can skip the intended scope match, and EF Core model construction exposed nullable composite alternate-key problems. This did not provide a reliable, non-null scope identity.

**OWNER-APPROVED DECISION:** Approach C uses explicit required scope keys and assignment scope, described in Section 8. This does not authorize applying a migration or changing either database.

**UNVERIFIED / NOT APPROVED:** no department-transfer workflow or historical department-membership model is established. The current rule is one department per ordinary user. A later technical-specification discussion of membership history/transfers is not evidence that such tables or a transfer workflow were approved or implemented.

### Document visibility and offline access

**OWNER-APPROVED DESIGN, NOT IMPLEMENTED:** initial visibility values are `Private`, `Department`, and `ManagersOnly`. Backend queries must enforce visibility for every read/search/download/report/sync response; filtering in the desktop alone is not security. `offline_allowed` is a separate permission, default `false`, and does not override account/department authorization, visibility, sensitivity, or an offline lease. The current `Document` entity/configuration has no visibility, offline-permission, or sensitivity fields.

The approved offline authorization lease is at most 72 hours and bound to a user and enrolled device. Expiry locks cached business data and offline operations until online reauthorization. Existing server document contents must not be cached offline until sensitivity classification is designed and approved. New offline-draft attachments may be staged only in protected, encrypted, account-isolated storage; key management and recovery details remain unresolved. SQLite is deferred until the offline implementation milestone.

### Approval workflow

`Documentation\APPROVAL_WORKFLOW_RULES.md` documents the following approved document approval modes. They are **business rules, not functioning workflows in the current code**:

- **PrimaryBackup:** evaluate active Primary routing rules in `rule_id` order. Use the first eligible Primary. At submission only, select the first eligible Backup if no Primary is available/eligible. If neither is eligible, reject submission. Do not silently transfer an already-submitted cycle later; withdraw, resolve eligibility/routing, and resubmit. Approval approves; rejection immediately rejects.
- **ParallelAny:** first decision wins. Either first approval or first rejection sets the document result and automatically cancels remaining pending requests with `AutoCancelled` actions attributed to the system (`acted_by = NULL`).
- **ParallelAll:** all mandatory approvers must approve. Any rejection rejects the document and auto-cancels remaining pending siblings.
- **Sequential:** snapshot all mandatory stages at submission; stage 1 is Pending and later stages are Queued. Approval validates/promotes the next eligible stage. Rejecting a stage rejects the document and cancels remaining queued stages.

Approvers must be active, assigned/eligible in the same department, and cannot be the document creator, version uploader, or submitter for the item they approve. A new approval-cycle GUID per submission/resubmission and preserved cycle history are approved architecture behavior, but the detailed cycle schema/constraints and historical mapping remain unresolved; the `APPROVAL_CYCLES` table and cycle workflow are not implemented. Archive is limited to an active same-department Records Manager and an Approved document; archive row, status update, and audit must be atomic, but no archive API/workflow exists.

## 7. Database design and protection

### Approved table inventory

The approved foundation consists of exactly these twelve application tables; no `BRANCHES` table is approved or present in the EF DbSet inventory.

| Table | Purpose |
|---|---|
| `DEPARTMENTS` | Organization’s departments and their status. Real department rows are created by Super Admin; none should be seeded. |
| `USERS` | User identity, account status, password hash, and current department/scope. |
| `ROLES` | The five approved role definitions and System/Department scope. |
| `USER_ROLE_ASSIGNMENTS` | User-to-role assignment, department scope, assigner, and assignment time. |
| `CATEGORIES` | Department document categories. |
| `APPROVAL_ROUTING_RULES` | Department/category routing and eligible approver rules. |
| `DOCUMENTS` | Document metadata, owner/department, status, and server-side file storage key. |
| `DOCUMENT_VERSIONS` | Version metadata, upload attribution, and file storage key. |
| `APPROVAL_REQUESTS` | Approval work and workflow-mode/state information. |
| `APPROVAL_ACTIONS` | Approval decisions/history, including system auto-cancel attribution. |
| `ARCHIVE_RECORDS` | Archive metadata and archival attribution. |
| `ACTIVITY_LOGS` | Authentication/security/business audit events. |

The approved schema records the `APPROVAL_REQUESTS.workflow_mode` column, nullable `APPROVAL_ACTIONS.acted_by` for system `AutoCancelled`, and nullable `ACTIVITY_LOGS.user_id` for audit events such as unknown-email login attempts. All timestamps use `DATETIME2(7)`. Foreign keys use NO ACTION/Restrict behavior. Preserve the existing table/column contract except for explicitly approved additive changes. Role definitions are seeded in code/migrations; no real departments or production Super Admin account should be seeded. Only a configured Development Super Admin bootstrap account may be created.

### Database environments

The protected database name is `DocuTrack`; the separately intended Development catalog is `DocuTrack_Development` on the approved `localhost` endpoint. Prior project context described local Windows authentication. These are configuration/design facts, **not current live database verification**.

**VERIFIED BY CURRENT INSPECTION:** `DevelopmentDatabaseTargetValidator` only accepts the approved `localhost` / `DocuTrack_Development` target and explicitly rejects `DocuTrack`. `DocuTrackDbContextFactory` requires the environment variable `DOCUTRACK_DESIGNTIME_CONNECTION` and has no configuration fallback. `DependencyInjection.AddInfrastructure` validates the runtime connection string before registering SQL Server.

**VERIFIED BY CURRENT INSPECTION:** neither `appsettings.json` nor `appsettings.Development.json` contains the connection string, JWT issuer/audience/signing key, or bootstrap credential fields. The Development settings contain the storage root `D:\Codes\C#\DocuTrack_DevelopmentStorage`. The backend project has `UserSecretsId` `DocuTrack.Backend`. User Secrets and environment-variable values were not inspected; do not infer that secrets exist or disclose them. The actual storage directory was not inspected. Launch profiles declare `http://localhost:5024` and `https://localhost:7126` (with HTTP also listed in the HTTPS profile).

**UNVERIFIED:** current connection reachability, actual catalog existence, actual role/account/department rows, migration history in either database, and whether either database was changed by another process. The Approach C task record states that no database was connected to and no migration was applied. Do not use either database until specifically authorized; never use the protected `DocuTrack` database for testing.

**Database deployment scripts:** the working-copy `Database\` directory was present and empty at inspection. No SQL deployment, backup, or restore scripts were found there.

## 8. Approach C technical context

Approach C adds two required derived scope keys and one required assignment-scope field:

- `USERS.scope_department_key INT NOT NULL`
- `USER_ROLE_ASSIGNMENTS.scope_department_key INT NOT NULL`
- `USER_ROLE_ASSIGNMENTS.assignment_scope NVARCHAR(30) NOT NULL`

The invariant is:

| Record | `department_id` | `scope_department_key` | `assignment_scope` |
|---|---:|---:|---|
| System Super Admin user | `NULL` | `0` | Not a user column |
| Department user | positive department ID | same positive ID | Not a user column |
| System role assignment | `NULL` | `0` | `System` |
| Department role assignment | positive department ID | same positive ID | `Department` |

Department ID `0` is reserved for the system sentinel; actual departments must have positive IDs. A department assignment must match the user’s department and key. Assignment scope must match role scope. The only allowed role/scope pairs are Super Admin/System and the four department roles/Department. Approval routing must point to an approver in the same department. Explicit non-null scope keys prevent SQL NULL behavior from bypassing the intended composite scope relationship.

EF Core configurations add non-null composite alternate/candidate keys and FKs:

- `USERS(user_id, scope_department_key)` is a candidate key.
- `ROLES(role_id, role_scope)` is a candidate key.
- `USER_ROLE_ASSIGNMENTS(user_id, scope_department_key)` references the corresponding user key.
- `USER_ROLE_ASSIGNMENTS(role_id, assignment_scope)` references the role key.
- `APPROVAL_ROUTING_RULES(approver_user_id, department_id)` references `USERS(user_id, scope_department_key)`.

CHECK constraints independently enforce valid user/assignment scope values, positive department IDs, and approved role-name/scope pairs. CHECK constraints and composite FKs are both needed: the checks validate allowed row combinations; the composite FKs ensure related entities agree on the same scope. The checks explicitly test NULL/non-NULL branches and the new required scope fields are non-null, avoiding the old nullable-FK escape.

The migration begins with preflight SQL **before schema changes**. It throws on nonpositive departments/users, a role table other than exactly the five approved name/scope pairs, inconsistent user/role assignments, or routing approvers from a different department. Only after preflight does it add nullable scope columns, derive/backfill each key from the existing department ID (NULL maps to sentinel 0), set assignment scope from the referenced role, and alter all three columns to NOT NULL. The SQL does not delete rows or silently correct inconsistent source data; invalid data aborts before DDL/backfill.

This design direction is owner-approved. It does **not** authorize migration generation, application, rollback, or database modification. Actual SQL Server CHECK/FK enforcement and transactional rollback remain untested.

## 9. Current implementation inventory

### Authentication/security

**VERIFIED BY CURRENT INSPECTION:**

- `Infrastructure\Security\PasswordHashingService.cs` uses ASP.NET Core Identity `PasswordHasher<User>` with a configured work factor of 600,000 iterations; it supports verification and rehash-needed results.
- `Infrastructure\Security\JwtTokenService.cs` issues HMAC-SHA256 signed JWTs with subject, token ID (`jti`), issue time, and credential stamp.
- `Configuration\JwtTokenValidationParametersFactory.cs` requires issuer, audience, signing key, lifetime/expiry, signed tokens, and HMAC-SHA256. `JwtOptions` requires a signing key of at least 32 UTF-8 bytes and validates the token lifetime.
- `Application\Services\AuthService.cs` normalizes email, uses a dummy hash for unknown-email timing resistance, checks password/account/department status, performs hash upgrades, issues tokens, and handles logout and password changes.
- `Persistence\UserAuthStore.cs` loads department and persisted role assignments from EF, does not trust client-supplied identity/roles/departments, and creates the Development Super Admin using a serializable transaction.
- `ActivityAuditStore.cs` persists audit events and stores a SHA-256 digest of a revoked token ID, checked during authentication. The credential stamp is derived from the current stored password hash so credential changes invalidate tokens.
- `AuthController.cs` exposes `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/logout`, and `POST /api/auth/change-password`.
- `CurrentUserContextMiddleware.cs` extracts the authenticated subject/token claims, reloads current database-backed user state, checks credential stamp/token revocation, and places the server-derived user context into `HttpContext.Items`.
- `SuperAdminBootstrapService.cs` operates only in Development, requires the validated Development database target and configured credentials, and skips creation when a Super Admin exists. It uses the System role and the Approach C null-department/scope-zero values. No credential is hard-coded or included here.
- `Program.cs` invokes bootstrap only under Development and logs the non-secret result message.

**UNVERIFIED:** whether bootstrap credentials are configured in User Secrets/environment, whether the seeded role exists in the live development catalog, whether a Super Admin account exists, and whether a real login succeeds.

### Authorization and department scope

`BackendServiceRegistration.cs` registers policies for Super Admin, Department Admin, Department User, Approver, and Records Manager. `UserRoleAuthorizationHandler.cs` resolves authorization from the server-loaded `CurrentUserContext`, not raw client role claims. `AuthorizationGuards.cs` checks active account, department boundaries, allowed role assignments, assigned-approver status, eligible approved-record management, and self-approval.

The guard explicitly denies Super Admin department operational actions and does not infer department roles from the System role. Department Admin cannot assign Super Admin/system roles or assign outside their department.

**PARTIALLY IMPLEMENTED:** these are reusable server-side components. No document, category, approval, archive, or department business endpoint currently exists to demonstrate guard integration. `EnsureDepartmentReadAccessAsync` includes a Super Admin read exception; it must not be reused alone to authorize future document reads, because the approved document visibility policy requires explicit resource visibility checks and an explicit system permission for Super Admin.

### Login attempt protection and auditing

Development uses the in-memory singleton `LoginAttemptTracker`: email/IP sliding windows, 5 email failures/15 minutes, 20 IP failures/5 minutes, periodic stale-key eviction, up to 100,000 tracked keys, and up to 1,024 pending reservations. Its state is per backend process and not shared across Development instances.

Non-Development registers `AuditLogLoginAttemptTracker`, which uses SQL-backed `ACTIVITY_LOGS` fingerprints and, on SQL Server, transaction-owned application locks for cross-instance reservations. This has not been integration-tested with SQL Server. Audit/throttle/revocation retention is undefined. Operation-driven cleanup and possible abandoned reservations are noted in `MILESTONE5_COMPLETION_AND_SECURITY_REVIEW.md`.

### Health and middleware

`HealthController.cs` exposes `GET /health`; Production receives only a generic Healthy/Unhealthy status and timestamp. Detailed diagnostics at `GET /health/diagnostics` require the Super Admin policy. Development can return detailed diagnostics at `/health`.

`GlobalExceptionMiddleware.cs` maps common authentication, validation, forbidden, conflict, and database exceptions to consistent error responses and hides infrastructure details in Production. `Program.cs` wires authentication, current-user middleware, authorization, HTTPS redirection, controllers, logging, and OpenAPI.

### Persistence, document storage, and desktop

`DocuTrackDbContext` and configurations model the twelve approved entities. No live database behavior was exercised. The storage setting is validated by `DevelopmentStoragePathValidator.cs`, which accepts only the approved absolute Development storage path and rejects unsafe/reparse-point paths. No file upload/download/storage implementation was found.

The desktop consists of the startup shell and blank `MainWindow`; it has no login view, navigation, dashboard, API client, department view, or persistence workflow. There are no department endpoints. There is no way to create a department through the current application.

## 10. Migration and EF Core status

### Exact migration directory inventory

**VERIFIED BY CURRENT INSPECTION:** `Backend\DocuTrack.Infrastructure\Persistence\Migrations` contains:

1. `20261202040656_InitialCreate.cs`
2. `20261202040656_InitialCreate.Designer.cs`
3. `20261209114759_ScopeKeyEnforcement.cs`
4. `20261209114759_ScopeKeyEnforcement.Designer.cs`
5. `DocuTrackDbContextModelSnapshot.cs`

There is **no** `20261209125322_ScopeKeyEnforcement.cs` and no corresponding designer. The earlier reference to `20261209125322_ScopeKeyEnforcement` came from a mistaken attempted file view/path in the work log; that path did not exist. It was not a second migration generated by EF. The actual migration is `20261209114759_ScopeKeyEnforcement`, identified by the migration attribute in its designer.

### Sequence, model, and migration review

The reported no-connect EF list from the prior read-only review found the sequence:

1. `20261202040656_InitialCreate`
2. `20261209114759_ScopeKeyEnforcement`

The snapshot contains the Approach C model, and the previous read-only `has-pending-model-changes` check reported no model changes. These are **HISTORICAL RESULTS**, not rerun for this report. The design-time factory requires a validated `DOCUTRACK_DESIGNTIME_CONNECTION`; a no-connect migration-list operation can enumerate metadata without applying migrations or connecting to a database.

`20261202040656_InitialCreate.cs` remains the baseline migration source. Its `.Designer.cs` is modified in the working copy relative to the copied-workspace Git baseline and contains earlier nullable-composite-key model metadata; it is not itself a schema migration operation. Inspect this generated target-model history together with the current snapshot before future scaffolding.

The new migration has preflight, backfill, required columns, CHECK constraints, candidate keys, indexes, and composite FKs as described in Section 8. Its constraint ordering drops old FKs/old user key before adding replacement keys and FKs. The principal identified defect is the old role index:

- `Up` creates `IX_USER_ROLE_ASSIGNMENTS_role_id_assignment_scope` but does **not** drop the existing `IX_USER_ROLE_ASSIGNMENTS_role_id`.
- The existing index therefore remains as redundant database state not present in the intended EF model.
- `Down` calls `CreateIndex` for `IX_USER_ROLE_ASSIGNMENTS_role_id` even though `Up` never removed it. A rollback is therefore not coherent and can fail with a duplicate index name.

The `Down` comment documents that rollback discards derived scope data and restores the weaker nullable composite keys. Do not roll back after scope data becomes operationally significant. No real rollback was run.

The migration preflight requires exactly five approved role rows at migration time; the CHECK restricts role/scope pairs. A unique role-name constraint plus the five-pair check prevents an alternate/duplicate role name at that point. The CHECK does not guarantee that all five role rows will continue to exist if an unreferenced role is later deleted. That is a future integrity/operations consideration, not a reason to silently alter data during migration.

**UNVERIFIED:** no SQL Server migration execution, preflight behavior against real data, DB transaction rollback, migration state in either database, or runtime constraint enforcement has been tested.

## 11. Tests and verification history

The separate project is `Tests\DocuTrack.Security.Tests\DocuTrack.Security.Tests.csproj` (xUnit, .NET 9, EF Core InMemory). Its eight test classes are:

- `AuthServiceTests.cs`
- `AuthorizationTests.cs`
- `BootstrapHealthAndMiddlewareTests.cs`
- `DevelopmentEnvironmentSafetyTests.cs`
- `PasswordAndJwtTests.cs`
- `PersistenceAndThrottleTests.cs`
- `ScopeKeyModelTests.cs`
- `TestDoubles.cs`

The tests cover password hash/verify/rehash, JWT issuer/audience/signature/expiry and credential stamps, login error equivalence/account states, current user and token revocation, five authorization policies, department guards and role assignment, approver/self-approval and records-manager rules, bootstrap restrictions/duplicates, production health sanitization, Development storage/database target validation, EF model metadata, InMemory store behavior, and throttle concurrency/eviction/capacity.

**HISTORICAL RESULTS only; none rerun for this handoff:**

- An earlier security run reported **43 passed, 0 failed** (`MILESTONE5_COMPLETION_AND_SECURITY_REVIEW.md`).
- A later Approach C security run reported **90 passed, 0 failed**.
- An earlier full test run reported **79 passed and 5 failed**, associated with the nullable alternate-key/model-construction defect; this predates the Approach C correction.
- A later six-project solution build reported **0 warnings and 0 errors**.
- A prior no-connect EF migration list and pending-model-change check reported the two-migration sequence and no pending model changes.

EF model metadata tests establish model construction/metadata expectations, not SQL Server enforcement. EF InMemory tests do not behave like relational SQL Server for CHECK constraints, FKs, collation, application locks, transaction rollback, or concurrency. No SQL Server integration test result is established. A successful solution build is not evidence that the desktop application works.

## 12. Development setup and safe start conditions

**VERIFIED BY CURRENT INSPECTION:**

- Backend has `UserSecretsId` `DocuTrack.Backend`.
- Checked-in base and Development appsettings contain no connection string, JWT issuer/audience/signing key, or bootstrap name/email/password.
- Development appsettings specifies `D:\Codes\C#\DocuTrack_DevelopmentStorage`.
- Runtime and design-time database validators only allow the isolated `localhost` / `DocuTrack_Development` target and reject the protected `DocuTrack` catalog.
- Design-time EF requires `DOCUTRACK_DESIGNTIME_CONNECTION`; there is no fallback.
- Development bootstrap is skipped if its credentials are missing, and prohibited outside Development.
- Launch profile ports are HTTP 5024 and HTTPS 7126.

**UNVERIFIED:** whether User Secrets or environment variables are set, whether the Development database and storage directory exist, whether the connection is reachable, whether HTTPS certificates are trusted, and whether the Super Admin bootstrap ran. No credentials or secrets are included in this report.

Before attempting backend startup, the owner/next Copilot should verify that the intended isolated Development catalog and storage directory are provisioned, configure a safe connection string/JWT settings/bootstrap credentials in User Secrets or environment variables, and verify the actual runtime target. Do not use the protected database. Note a code-level deployment limitation: `AddInfrastructure` unconditionally uses the Development-only target validator, and `BackendServiceRegistration` validates the approved Development storage path without environment-specific production configuration. As currently written, production/non-Development infrastructure cannot select a separate production database/storage target. Resolve this environment separation deliberately before production deployment; do not bypass the fail-closed checks.

## 13. Desktop application and first visible milestone

**VERIFIED BY CURRENT INSPECTION:** `App.xaml` starts a single `MainWindow`; its XAML contains an empty Grid. There are no other desktop screens or desktop service registrations. Authentication is not connected to the desktop. There is no dashboard or department-management screen. The API has no department listing or creation endpoint. No end-to-end business record can currently be created, retrieved, updated, or confirmed persisted through the desktop.

The target demonstration is:

1. Launch the WPF desktop.
2. Log in using a verified Development Super Admin account.
3. Open a dashboard.
4. Create a department.
5. View it in the department list.
6. Restart the application.
7. Confirm the same department remains persisted in the isolated Development database.

It is **NOT IMPLEMENTED** today. The desktop is blank, there is no API client or department UI, the API exposes no department CRUD endpoints, and no active Super Admin/database state was verified. The migration defect and rehash-token issue should be addressed before using the security foundation as the basis for this milestone. Live SQL work remains separately gated by explicit authorization.

## 14. Prior incident and integrity safeguards

**HISTORICAL INCIDENT:** a prior Copilot command was run with the protected original as its working directory instead of the working copy. It used a no-connect EF command and did not connect to SQL Server, but its build generated 19 files under the protected original’s Domain/Infrastructure `bin` and `obj` directories. Four source-file edits were subsequently reverted and were reported as matching the working-copy baseline. The generated protected-original artifacts were intentionally not cleaned up.

**ADDITIONAL HANDOFF INCIDENT:** while creating this report, the patch tool resolved a relative path against the protected original and created `D:\Codes\C#\DocuTrack\Documentation\DOCTRACK_COMPLETE_PROJECT_HANDOFF.md` instead of the authorized working-copy target. This was an unintended, out-of-scope file creation. I did not read, verify, or delete that file because the instruction expressly prohibited further access or modification of the protected original. I then wrote the requested report to the explicit working-copy path. The unintended original-side file remains and requires the owner to decide whether it may be removed; this report does not claim all writes were confined to the working copy.

A previous read-only verification reported that the SHA-256 hashes of protected-original and working-copy `20261202040656_InitialCreate.cs` matched. The actual hash strings and the names of the four restored source files are not retained in the available handoff evidence. They cannot be independently rechecked here without accessing the protected original, which is expressly prohibited. Do not claim a fresh hash comparison or inspect/clean the protected original.

For all future work, use only `D:\Codes\C#\DocuTrack_Milestone5_WorkingCopy`, and explicitly set the working directory and project/startup-project paths for any build, test, or EF tooling. Do not use relative paths that could resolve against `D:\Codes\C#\DocuTrack`. Do not run EF apply/remove/update commands or SQL without separate authorization. The 19 prior generated artifacts remain an unresolved known external change; this report did not inspect them.

## 15. Git and working-copy integrity

**VERIFIED BY CURRENT INSPECTION:** the working copy is a Git repository on branch `main`. HEAD is the baseline commit:

`746a2c334a11c827b81912817c1f7a381e70ed62 chore: establish copied workspace baseline`

No later commit was present when inspected. The implementation and project documentation are uncommitted relative to that baseline. Immediately before creating this report, Git showed 26 modified tracked files and 31 untracked files. The complete paths were:

**Modified tracked files**

```text
Backend/DocuTrack.Application/Security/AuthorizationGuards.cs
Backend/DocuTrack.Application/Security/LoginAttemptTracker.cs
Backend/DocuTrack.Application/Services/AuthService.cs
Backend/DocuTrack.Application/Services/SuperAdminBootstrapService.cs
Backend/DocuTrack.Backend/Configuration/BackendServiceRegistration.cs
Backend/DocuTrack.Backend/Controllers/HealthController.cs
Backend/DocuTrack.Backend/DocuTrack.Backend.csproj
Backend/DocuTrack.Backend/Middleware/GlobalExceptionMiddleware.cs
Backend/DocuTrack.Backend/Program.cs
Backend/DocuTrack.Backend/appsettings.Development.json
Backend/DocuTrack.Domain/Constants/DomainConstants.cs
Backend/DocuTrack.Domain/Entities/User.cs
Backend/DocuTrack.Domain/Entities/UserRoleAssignment.cs
Backend/DocuTrack.Domain/Interfaces/IActivityAuditStore.cs
Backend/DocuTrack.Domain/Interfaces/IJwtTokenService.cs
Backend/DocuTrack.Infrastructure/DependencyInjection.cs
Backend/DocuTrack.Infrastructure/DocuTrack.Infrastructure.csproj
Backend/DocuTrack.Infrastructure/Persistence/Configurations/ApprovalRoutingRuleConfiguration.cs
Backend/DocuTrack.Infrastructure/Persistence/Configurations/DepartmentConfiguration.cs
Backend/DocuTrack.Infrastructure/Persistence/Configurations/RoleConfiguration.cs
Backend/DocuTrack.Infrastructure/Persistence/Configurations/UserConfiguration.cs
Backend/DocuTrack.Infrastructure/Persistence/Configurations/UserRoleAssignmentConfiguration.cs
Backend/DocuTrack.Infrastructure/Persistence/DatabaseConnectivityChecker.cs
Backend/DocuTrack.Infrastructure/Persistence/DocuTrackDbContextFactory.cs
Backend/DocuTrack.Infrastructure/Persistence/Migrations/20261202040656_InitialCreate.Designer.cs
Backend/DocuTrack.Infrastructure/Persistence/Migrations/DocuTrackDbContextModelSnapshot.cs
```

**Untracked files**

```text
Backend/DocuTrack.Application/Security/IDevelopmentDatabaseTargetValidator.cs
Backend/DocuTrack.Backend/Configuration/DevelopmentStoragePathValidator.cs
Backend/DocuTrack.Backend/Configuration/JwtTokenValidationParametersFactory.cs
Backend/DocuTrack.Backend/Controllers/AuthController.cs
Backend/DocuTrack.Backend/Middleware/CurrentUserContextMiddleware.cs
Backend/DocuTrack.Backend/Security/AuditLogLoginAttemptTracker.cs
Backend/DocuTrack.Backend/Security/AuthorizationPolicyNames.cs
Backend/DocuTrack.Backend/Security/UserRoleAuthorizationHandler.cs
Backend/DocuTrack.Infrastructure/Persistence/ActivityAuditStore.cs
Backend/DocuTrack.Infrastructure/Persistence/DevelopmentDatabaseTargetValidator.cs
Backend/DocuTrack.Infrastructure/Persistence/Migrations/20261209114759_ScopeKeyEnforcement.Designer.cs
Backend/DocuTrack.Infrastructure/Persistence/Migrations/20261209114759_ScopeKeyEnforcement.cs
Backend/DocuTrack.Infrastructure/Persistence/UserAuthStore.cs
Backend/DocuTrack.Infrastructure/Security/JwtOptions.cs
Backend/DocuTrack.Infrastructure/Security/JwtTokenService.cs
Backend/DocuTrack.Infrastructure/Security/PasswordHashingService.cs
Documentation/DOCTRACK_FINAL_ARCHITECTURE_DECISIONS.md
Documentation/DOCTRACK_FINAL_TECHNICAL_SPECIFICATION_V1.4.md
Documentation/MILESTONE5_COMPLETION_AND_SECURITY_REVIEW.md
Documentation/MILESTONE5_SECURITY_CONFIGURATION.md
Documentation/OFFLINE_SECURITY_AND_VISIBILITY_ARCHITECTURE_DECISIONS.md
Tests/DocuTrack.Security.Tests/AuthServiceTests.cs
Tests/DocuTrack.Security.Tests/AuthorizationTests.cs
Tests/DocuTrack.Security.Tests/BootstrapHealthAndMiddlewareTests.cs
Tests/DocuTrack.Security.Tests/DevelopmentEnvironmentSafetyTests.cs
Tests/DocuTrack.Security.Tests/DocuTrack.Security.Tests.csproj
Tests/DocuTrack.Security.Tests/GlobalUsings.cs
Tests/DocuTrack.Security.Tests/PasswordAndJwtTests.cs
Tests/DocuTrack.Security.Tests/PersistenceAndThrottleTests.cs
Tests/DocuTrack.Security.Tests/ScopeKeyModelTests.cs
Tests/DocuTrack.Security.Tests/TestDoubles.cs
```

The handoff file is the authorized new file in the working copy and appears as untracked. The accidental original-side duplicate is disclosed in Section 14; therefore it would be inaccurate to say all writes for this task were confined to the working copy.

All current Git-reported implementation changes above are inside the approved working copy. That does not mean no files were ever changed outside it: the historical protected-original incident in Section 14 is known. Because this task forbids inspecting the protected original, the exact external artifact list and any unrelated outside changes cannot be audited here.

## 16. Known defects, risks, and documentation drift

1. **Migration index defect (confirmed by source inspection):** missing drop of `IX_USER_ROLE_ASSIGNMENTS_role_id` in Up; Down recreates the still-present index. Correct before any migration apply/rollback.
2. **Password rehash token-stamp defect (static code-path finding; not runtime-tested):** `UserAuthStore.GetByEmailWithAccessAsync` returns an `AsNoTracking` user. On `SuccessRehashNeeded`, `AuthService` updates the persisted hash through `UpdatePasswordHashAsync`, then generates the login token from the original detached user object. Its password hash is still the old hash, so the token credential stamp is based on the old hash; the next request reloads the new hash and rejects the freshly issued token. Add a focused test and correct this path before relying on hash upgrades.
3. **Development-only database/storage validators are wired unconditionally:** `AddInfrastructure` only permits the Development catalog, and storage options only accept the approved Development path. This is safe as a development fence but prevents a distinct production target until environment-specific validation is designed.
4. **No business endpoints:** role policies/guards have no department, document, approval, or archive operations on which to enforce scope.
5. **No SQL Server integration validation:** model/InMemory results do not prove migrations, CHECK/FK behavior, SQL application-lock throttling, or rollback.
6. **Role-count future integrity:** migration preflight confirms all five approved role pairs at migration time; the row-level CHECK does not prevent later deletion of an unreferenced role row.
7. **Operational audit retention is undefined:** login, throttle, revocation, and audit rows have no approved retention/cleanup policy.
8. **Development throttling is process-local:** it is bounded/evicted but not shared between multiple Development backend instances.
9. **Super Admin global read exception requires care:** the generic department-read guard allows a Super Admin read; future document operations need explicit visibility and system authorization, not that guard alone.
10. **Architecture documents contain older statements:** `MILESTONE5_SECURITY_CONFIGURATION.md` still says the nullable alternate-key problem is unresolved; that predates the later owner-approved Approach C implementation. `DOCTRACK_FINAL_TECHNICAL_SPECIFICATION_V1.4.md` includes older Option A/unresolved language and many proposed schema additions; it is a design document, not proof of implementation. The architecture record’s statements that Development database/storage settings remain unsafe also predate the later environment-safety code/config changes. Treat the current source and later owner decisions as the evidence, and reconcile stale documentation only with owner authorization.

## 17. Recommended next work, in dependency order

This is a handoff recommendation, not authorization to touch a database:

1. Correct the migration index defect in the working-copy migration source; review the migration and designer/snapshot chain, including the modified `InitialCreate.Designer.cs`. Do not apply it.
2. Add a focused regression test for the detached-user password-rehash/token-stamp path and fix it.
3. Re-run the targeted security tests and six-project solution build from the explicit working-copy paths. Report fresh results; do not treat historical results as current.
4. Review every user/role creation and assignment path for required `scope_department_key` and `assignment_scope` population before adding business operations.
5. Reconcile stale project documentation and verify the working-copy snapshot/model again with safe no-connect EF tooling, without applying migrations.
6. Obtain explicit owner authorization for isolated SQL Server integration work. Provision/confirm only `DocuTrack_Development`, never `DocuTrack`; test migration preflight, constraints, application-lock throttling, and transaction rollback only after that approval.
7. Configure/verify Development-only User Secrets or environment settings and storage path; verify the database safety guard rejects the protected catalog. Do not disclose credentials.
8. Start the backend only after safe settings are verified; check health and protected diagnostics.
9. Verify or create the Development Super Admin only through the Development bootstrap and authorized isolated database. Do not invent credentials or claim bootstrap success without evidence.
10. Implement a minimal authenticated desktop API client/login, dashboard shell, Super Admin department-create/list API, persistence and audit checks, and corresponding WPF screens. Then demonstrate restart persistence against the isolated Development database.
11. Continue categories/users, document upload/versioning, approval routing and workflow, visibility/access requests, archive, and audit through incremental tested milestones using the approved guards.
12. Implement report generation, analytics and graphs after metric definitions and role visibility are approved; coordinate SQL Server and file-storage backup/restore requirements.
13. Implement offline only in its later milestone after device enrollment/revocation, lease, encrypted provider/key recovery, idempotency/change-feed, conflict policy, and remaining owner decisions are closed. **Do not install/configure SQLite prematurely.**

## 18. First practical end-to-end milestone

The target demonstration is a real, observable workflow: launch WPF, log in as the Development Super Admin, open the dashboard, create a department, list it, restart, and confirm the same department remains persisted. That is the most useful next product milestone because it validates the full desktop → HTTPS API → authorization → SQL persistence path.

It is **NOT IMPLEMENTED** today. The desktop is blank, there is no API client or department UI, the API exposes no department CRUD endpoints, and no active Super Admin/database state was verified. The migration defect and rehash-token issue should be addressed before using the security foundation as the basis for this milestone. Live SQL work remains separately gated by explicit authorization.

## 19. START HERE — INSTRUCTIONS FOR THE NEXT COPILOT

This is an existing DocuTrack project, not a new project. Do not recreate the solution or rewrite completed functionality. Read this handoff and the approved project documentation first, then inspect the actual working-copy files before proposing changes. Preserve all owner-approved decisions; do not reopen settled architecture decisions without a concrete technical reason.

Work exclusively in `D:\Codes\C#\DocuTrack_Milestone5_WorkingCopy`. **Never modify or inspect** the protected original at `D:\Codes\C#\DocuTrack`. Never connect to or modify either database without explicit owner authorization. Continue from the existing implementation. First address the migration index defect and verify the implementation; do not apply/remove migrations or connect to SQL Server as part of that code review. Also investigate the password-rehash/token-stamp defect identified in this report.

Do not jump ahead to offline functionality; SQLite remains deferred. Prioritize a small, real, testable application workflow, especially the first Super Admin department create/list/restart-persistence milestone, after its safety prerequisites are explicitly authorized and verified. Explain technical concepts clearly because the project owner is still learning software development. Provide complete grouped instructions where practical instead of consuming tokens through many small exchanges.

Every command that builds, tests, generates files, or invokes EF tooling must explicitly use the working-copy working directory and exact project paths. Prefer no-connect inspection first. Never assume a successful build means the application works; distinguish unit/InMemory evidence from SQL Server integration evidence.

## 20. Information not verified; next inspection targets

- Live state of `DocuTrack` and `DocuTrack_Development`, including rows, migration history, schema, connectivity, or whether anyone else changed them.
- Whether User Secrets/environment variables contain valid connection/JWT/bootstrap settings; secret values were intentionally not read or included.
- Whether storage directory `D:\Codes\C#\DocuTrack_DevelopmentStorage` exists or is secured.
- Whether the Development Super Admin exists or can log in.
- SQL Server migration execution, constraint enforcement, SQL throttle concurrency, transaction rollback, and integration tests.
- Fresh current test/build results; none were run for this documentation-only task.
- Exact four protected-original source filenames, exact 19 generated artifact filenames, and prior SHA-256 digest values. The previous review reported the four files matched the copied baseline and the InitialCreate source hash comparison matched, but this report cannot independently confirm them without violating the no-access rule.
- Any changes outside the working copy beyond the known historical protected-original incident. The current Git status covers the working copy only.
- Detailed report formulas, backup retention/RPO/RTO, production topology, department-transfer workflow, device enrollment/recovery, encrypted SQLite provider/key recovery, sync receipt/change-feed design, sensitivity classification, and conflict-resolution details remain unapproved or unresolved as described above.

**Saved handoff:** `D:\Codes\C#\DocuTrack_Milestone5_WorkingCopy\Documentation\DOCTRACK_COMPLETE_PROJECT_HANDOFF.md`

