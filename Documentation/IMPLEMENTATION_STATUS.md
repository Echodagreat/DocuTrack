# DocuTrack — Implementation Status

Last updated: 2026-12-14

This is a working status record for the implementation milestones. It does not
replace the approved architecture documents.

## Current milestone position

| Milestone | Status |
|---|---|
| 1 — Stabilization | Code complete and verified against the real Development database |
| 2 — Desktop foundation | Implemented and exercised end to end |
| 3 — First workflow (login → dashboard → create department → restart) | Verified end to end against SQL Server `DocuTrack_Development` |
| 4 — Administration (users, roles, categories, authorization, audit) | Implemented and verified end to end against SQL Server `DocuTrack_Development` |
| 5 — Documents and approval workflows | Implemented in the current working tree; backend authorization and SQL Server workflows still require end-to-end verification |
| 6 — Archives, reports, activity, and backup | Implemented in the current working tree; role-specific runtime verification still required |
| 7 — Five role-specific desktop experiences | Navigation and screens are present; required real-account UI and unauthorized-operation checks are not yet demonstrated |

## Milestone 3 verification (2026-12-13)

All checks below were executed against the real SQL Server database
`DocuTrack_Development`. No EF InMemory or mock data was used for this run.

### Database inspection (before any change)

| Check | Result |
|---|---|
| Database exists | Yes, id 6, ONLINE, created 2026-12-09 |
| Tables / data | No user tables, no data, no `__EFMigrationsHistory` |
| Migration state | No migration had been applied |
| Corrective migration appropriate | Yes — full chain applied into an empty database is non-destructive |

### Migration result

Three migrations applied in order:

1. `20261202040656_InitialCreate`
2. `20261209114759_ScopeKeyEnforcement`
3. `20261212073336_RemoveRedundantRoleIndex`

Post-migration checks: 12 domain tables created, 5 roles seeded
(Super Admin/System; Department Admin, Department User, Approver, Records
Manager/Department), 13 check constraints present, redundant single-column
role index removed while the composite
`IX_USER_ROLE_ASSIGNMENTS_role_id_assignment_scope` remains. Zero users,
zero departments before bootstrap.

### Runtime verification

| Step | Result |
|---|---|
| Backend start | Started on `https://localhost:7126` after trusting the dev certificate |
| `GET /health` | 200, `database: Connected`, `pendingMigrations: 0` |
| Super Admin bootstrap | Created once; later starts report "already exists; bootstrap skipped" |
| Desktop start | Login window rendered |
| Super Admin login | 200; user `admin@docutrack.local`, role `Super Admin [System]`, no department |
| Dashboard values | Live counts: 5 departments / 3 active, 1 user, 0 documents before reactivation; 5 / 4 after |
| Create department | `Human Resources` created through the desktop UI |
| List | Row appeared immediately; banner confirmed the save |
| Edit | Renamed to `Human Resources & Payroll`, description updated; backend `PUT /api/departments/5` returned 200 |
| Deactivate | Status `Inactive`; backend `PATCH /api/departments/5/status` returned 200; button switched to `Activate` |
| Activate | Status `Active`; button switched back to `Deactivate` |
| Restart | Desktop closed (process exited), relaunched, logged in again; `Human Resources & Payroll` still present and Active; dashboard showed 5 departments / 4 active |
| Audit trail | `DepartmentCreated`, `DepartmentUpdated`, `DepartmentStatusChanged` entries present in `ACTIVITY_LOGS` |

Negative API checks performed earlier: duplicate name (case-insensitive) → 400,
invalid status value → 400, request without token → 401.

### Test and build results

| Check | Result |
|---|---|
| `dotnet build DocuTrack\DocuTrack.sln` | 0 warnings, 0 errors |
| `dotnet test DocuTrack\DocuTrack.sln` | 99 passed, 0 failed, 0 skipped |
| `dotnet ef migrations has-pending-model-changes` | None |

### Defects found and fixed during verification

1. Status button label never changed to `Activate` on inactive rows, because the
   local `Text="Deactivate"` value took precedence over the style trigger.
   Fixed by moving the default into a style setter.
2. Department list rows announced the DTO type name to accessibility clients.
   Fixed by overriding `DepartmentDto.ToString()` to return the department name.

### Data created in the Development database during verification

| Id | Name | Status | Origin |
|---|---|---|---|
| 1 | Finance & Accounting | Active | API verification |
| 2 | Verification Artifact | Inactive | Accidental duplicate-name test, renamed and deactivated |
| 3 | Quality Assurance | Active | Desktop UI verification |
| 4 | awdawd | Active | Created manually in the running window during the test session |
| 5 | Human Resources & Payroll | Active | Desktop UI verification |

These are verification records, not seeded data. They were not deleted because
deletion of business data was outside the approved operations. Say the word and
they can be removed through an approved cleanup script.

## Milestone 4 verification (2026-12-13)

Milestone 4 adds user administration, department-scoped role assignment,
category administration, backend authorization, and audit logging. The design
translation is recorded in `Documentation/BASE44_DESIGN_TRANSLATION.md`.

### Backend surface

| Area | Implemented |
|---|---|
| User contracts | `Shared/DocuTrack.Shared/Models/Users/UserContracts.cs` |
| Category contracts | `Shared/DocuTrack.Shared/Models/Categories/CategoryContracts.cs` |
| Persistence | `UserStore`, `CategoryStore`; no schema change was needed |
| Services | `UserService`, `CategoryService` |
| Guards | `IUserAdministrationGuard`, `ICategoryAccessGuard` in `AuthorizationGuards` |
| User API | `GET /api/users`, `GET /api/users/roles`, `GET /api/users/departments`, `GET /api/users/{id}`, `POST /api/users`, `PUT /api/users/{id}`, `PATCH /api/users/{id}/status`, `POST /api/users/{id}/reset-password` |
| Category API | `GET /api/categories`, `GET /api/categories/{id}`, `POST /api/categories`, `PUT /api/categories/{id}`, `DELETE /api/categories/{id}` |

Rules enforced in the service/guard layer, not only by hiding controls:

- Emails are trimmed, normalized, and unique case-insensitively.
- A department account cannot hold a system-scoped role, and a system account
  cannot hold a department role.
- Department Admins can only list and mutate accounts in their own department,
  and cannot assign roles outside their department.
- A Super Admin account cannot be deactivated if it is the last active one; an
  administrator cannot deactivate their own account.
- A user's department is immutable after creation, because the scope key is part
  of the user alternate key. An attempted transfer returns `400` with guidance
  to deactivate and recreate the account in the destination department.
- Categories are read-scoped by department. Only Department Admins can create,
  update, or delete categories in their own department; Super Admin has
  system-wide read-only visibility.
- Deleting a category is rejected while documents still reference it.
- User, category, login, and access-denied events are written to
  `ACTIVITY_LOGS` (`UserCreated`, `UserUpdated`, `UserStatusChanged`,
  `CategoryCreated`, `CategoryUpdated`, `CategoryDeleted`, `AccessDenied`,
  `LoginSucceeded`, `LoginFailed`).

### Automated test result

| Check | Result |
|---|---|
| `dotnet build DocuTrack\DocuTrack.sln` | 0 warnings, 0 errors |
| `dotnet test DocuTrack\DocuTrack.sln` | 119 passed, 0 failed, 0 skipped |

`Tests/DocuTrack.Security.Tests/UserAndCategoryAdministrationTests.cs` covers
user CRUD, scope keys, department isolation, role escalation, department
immutability, duplicate email/name rejection, inactive departments, last active
Super Admin counting, read scoping, and category delete guards.

### Runtime API verification

The verification used the real SQL Server database and the running backend on
`https://localhost:7126`. Credentials were read from User Secrets and were not
printed. All of the following returned the expected result:

- Super Admin login, user listing, role listing, department listing.
- Create a Department Admin account in an active department; the row immediately
  showed the correct department, role, and `Active` status.
- Duplicate email with different casing was rejected with `400`.
- Department Admin login; the user list contained only the Department Admin's
  own department, and the assignable-role list excluded `Super Admin`.
- Department Admin attempted to create a user with `Super Admin` or in another
  department; both requests were rejected and recorded as `AccessDenied`.
- Super Admin attempted to change the account's department; rejected with `400`
  and an explanatory message. A same-department profile update succeeded.
- Department Admin created, searched, updated, and deleted a category; the
  second delete returned `404`.
- Department Admin attempted to create a category in another department;
  rejected with `403`.
- Super Admin could read categories system-wide but could not create, update, or
  delete them (`403` in each case).
- Department Admin could not read a system account by id (`403`).
- Department Admin could not deactivate their own account.
- Deactivating the verification account blocked subsequent login (`401`);
  reactivation restored login.
- Audit rows for every create/update/status/category/access-denied action were
  confirmed directly in `ACTIVITY_LOGS`.

One transport quirk was observed only in Windows PowerShell 5.1: occasional
`DELETE` calls were closed on the client side. The same calls succeeded through
`curl` and through the desktop's `HttpClient`; the backend log confirmed the
requests that did arrive were handled correctly. This is a verification-script
artifact, not an application defect.

### Desktop UI verification

The application was launched and driven through Windows UI Automation against
the live backend.

Super Admin run: 30 checks passed, 0 failed. Verified:

- Login window, shell, and sidebar render.
- Sidebar shows Dashboard, Departments, User management, and Categories.
- User Management lists accounts with name/email identity, department, roles,
  status pill, and Edit / Reset password / Deactivate actions.
- Add user modal opens with the department selector and role checklist.
- Edit user modal opens, shows the department immutability note, and cancels
  cleanly.
- Categories page renders system-wide, shows the read-only note and "View only",
  and hides "Add category" for Super Admin.
- Departments and Dashboard still render.

Department Admin run verified:

- Sidebar shows Dashboard, User management, and Categories, but not Departments.
- The user list contains only the Department Admin's own department.
- The role filter and the Add user role checklist exclude Super Admin.
- "Add category" is available; a category was created through the modal, appeared
  in the table, and was deleted through the row action.
- Dashboard still renders.

Native Windows confirmation dialogs are not exposed to UI Automation in this
session, so the confirmation text could not be read back. The confirmation path
was verified by code inspection and by the resulting `DELETE ... 204` response
and `CategoryDeleted` audit entry after invoking the row action.

### Data created during Milestone 4 verification

| Item | State | Note |
|---|---|---|
| `T4 Verification Dept Admin` (`t4.verify.20261213074547@docutrack.local`, user id 2) | Inactive | Created through the API to verify Department Admin behavior; left inactive because there is no hard-delete operation |
| Categories `T4 Category …`, `T4 Delete Guard …`, `UI Verify …` | Deleted | Created and deleted during API/UI verification; no category rows remain |
| Activity log rows | Retained | Audit records from the verification actions |

### Known limitations after Milestone 4

- Activity Logs are recorded in the database but there is no dedicated desktop
  activity-log screen yet.
- Users cannot be hard-deleted. Categories can be deleted only when no document
  references them.
- Department transfer for an existing user is intentionally rejected.
- No document, approval, archive, report, or analytics screens yet.
- Expired or revoked tokens still surface as an error message rather than an
  automatic return to the login screen.

## Continuation state (2026-12-14)

The working tree now contains document registration/versioning, department
scoped document visibility, approval routing and decisions, archiving, report
generation, activity logs, backups, and WPF views for those modules. The
services/controllers and matching desktop view models are present. This is code
inventory, not an end-to-end completion claim: the five-role acceptance run
below has not yet been recorded for these additions.

The desktop sidebar now composes role-appropriate destinations from the
authenticated role assignments. Role checks in the shell, document, approval,
archive, activity, and reporting views were aligned to require the actual role
scope and department assignment. These checks only control presentation; the
backend remains responsible for authorization.

Build verification on 2026-12-14:

| Check | Result |
|---|---|
| `dotnet build DocuTrack\DocuTrack.sln --no-restore -m:1` | Passed, 0 warnings, 0 errors |
| `dotnet test DocuTrack\DocuTrack.sln --no-restore -m:1` | Passed, 120 tests, 0 failed |
| Backend `/health` against Development SQL Server | Healthy, database connected, 0 pending migrations |
| Development Super Admin recovery command | Reset existing account hash, reloaded and verified it, and recorded the audit event |
| Dashboard binding recovery (2026-12-14) | All three read-only progress values explicitly use `Mode=OneWay`; Super Admin dashboard rendered category/month chart items without a binding exception |

The build uses `-m:1` because parallel MSBuild project-reference discovery in
this environment exits without a diagnostic. The successful single-node build
compiled all seven projects. The five-role runtime walkthrough against the
Development SQL Server database remains outstanding.

Security follow-up in this continuation:

- Dashboard aggregates now follow document visibility for Department Users
  and Approvers; department and user totals are returned only to Super Admins
  and Department Admins.
- Archive listing is limited to Records Managers and Department Admins, with
  Super Admin read-only oversight.
- Reports are limited to Department Admins and Records Managers, with
  Super Admin system-wide access. Department User and Approver requests are
  rejected by the backend even if made outside the desktop.
- Added an explicit `--reset-development-super-admin-password` command. It is
  Development-only, fails closed unless the connection string targets exactly
  `localhost/DocuTrack_Development`, generates a cryptographically random
  temporary password in memory, updates and verifies the existing account
  through the secure password hasher, records an audit event, prints the new
  temporary credential once to the invoking console, and exits. The password
  is never written to application logs or configuration.

## What was implemented in the earlier change set

### Defect fixes

1. **Password rehash credential stamp** (`Backend/DocuTrack.Application/Services/AuthService.cs`)
   - After a successful login that upgrades a legacy password hash, the in-memory
     user now receives the upgraded hash before the JWT is generated, so the issued
     `credential_stamp` matches the persisted hash. Regression test
     `LoginWithRehashedPasswordIssuesTokenThatRemainsValid` covers it.

2. **Migration index defect**
   - Corrective migration `20261212073336_RemoveRedundantRoleIndex` drops
     `IX_USER_ROLE_ASSIGNMENTS_role_id` only if it still exists.
   - `ScopeKeyEnforcement.Down` recreates that index only if missing.

### Department administration (Super Admin only)

- `POST /api/departments`, `GET /api/departments?search=&status=`,
  `GET /api/departments/{id}`, `PUT /api/departments/{id}`,
  `PATCH /api/departments/{id}/status`.
- Policy: `SuperAdmin` (system scope only).
- Validation: trimmed names, 70-character name limit, 255-character description
  limit, case-insensitive duplicate rejection.
- Audit events: `DepartmentCreated`, `DepartmentUpdated`, `DepartmentStatusChanged`.

### Dashboard

- `GET /api/dashboard/summary`.
- Super Admin gets system-wide totals; department accounts get their own
  department totals computed from persisted data.

### Desktop application

- MVVM foundation, HTTPS-only `ApiClient` with base URL from `appsettings.json`,
  bearer token handling, structured error parsing.
- Login window with validation and connection guidance.
- Role-aware shell, account panel, change-password dialog, sign out.
- Dashboard with live metric cards and documents-by-status bars.
- Departments screen with search, status filter, list, create/edit drawer and
  confirmed activate/deactivate.
- Only implemented destinations are shown; there are no placeholder pages.

## Database operations performed

- Inspected the local SQL Server instance (existence check only).
- Applied the three migrations to `DocuTrack_Development` exactly once.
- Ran the Development Super Admin bootstrap (one user, one system-scoped role
  assignment).
- Created and modified the verification departments listed above through the
  application.
- The protected `DocuTrack` database was never connected to or modified.
- No table, column, or index was dropped or altered outside the reviewed
  migrations.

## Secrets

Development secrets are stored in User Secrets for `DocuTrack.Backend`
(connection string, JWT issuer/audience/signing key, bootstrap credentials).
Values are not recorded in this document or in source control.

## Known limitations carried forward

- Department CRUD endpoints remain Super Admin only; Department Admins manage
  users and categories, not the department record itself.
- No document, approval, archive, report, or analytics screens yet.
- No SQL Server integration tests in the automated suite; unit tests use EF
  InMemory and fakes. The manual runtime verification above covers SQL Server.
- Expired/revoked tokens surface as an error message; automatic return to the
  login screen is not implemented yet.
- Departments and users cannot be hard-deleted (deliberate; no hard delete
  endpoint exists).

## Exact steps to reproduce the verified run

```powershell
# 1. Trust the ASP.NET development certificate (desktop calls HTTPS)
dotnet dev-certs https --trust

# 2. Start the backend
cd "<WORKING_COPY_ROOT>"
dotnet run --project Backend\DocuTrack.Backend --launch-profile https

# 3. Start the desktop (second terminal or Visual Studio)
dotnet run --project Desktop\DocuTrack.Desktop

# 4. Sign in with the Development Super Admin credentials configured in User Secrets
# 5. Open Departments, create a department, edit it, deactivate and activate it
# 6. Close the desktop, start it again, sign in, and confirm the department persists
```
