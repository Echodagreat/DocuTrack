# DocuTrack — Final Architecture Decisions

## Status and authority

This is the consolidated architecture reference for DocuTrack, prepared in the
authorized working copy. It reconciles the approved schema and approval rules,
the owner-approved offline security and visibility decisions, and the
read-only design-closure assessment.

This document records architecture; it does **not** authorize implementation,
database provisioning or changes, migrations, package installation,
application startup, deployment, or access to the protected original workspace.
Every implementation and environment change requires its own explicit
authorization.

Status labels used throughout:

- **APPROVED** — owner-approved architecture or business rule; not necessarily
  implemented.
- **EXISTING — VERIFIED IN WORKING COPY** — present in inspected working-copy
  source or documentation. This does not establish live database state.
- **PROPOSED — OWNER APPROVAL REQUIRED** — recommendation, not an approved
  implementation decision.
- **NOT IMPLEMENTED** — absent from the inspected working-copy implementation.
- **UNVERIFIED** — cannot be confirmed without runtime, environment, package,
  or database inspection.

## 1. Purpose and authority of this architecture record

**APPROVED:** Preserve the existing DocuTrack business rules and authentication
foundation while defining a safe path toward document visibility, offline
drafts, and synchronization. Owner approval of a design is not approval to
implement it. The working copy is the only authorized project workspace;
`D:\Codes\C#\DocuTrack` and its storage are protected.

**EXISTING — VERIFIED IN WORKING COPY:** The MILESTONE5 completion record says
authentication/security implementation was accepted for milestone handoff, but
explicitly does not claim production readiness. It reports 43 security tests
passed, a six-project solution build with no warnings/errors, and a previous
`git diff --check` with no whitespace errors. Those results were not rerun for
this consolidation and do not demonstrate SQL Server integration, production
deployment readiness, or synchronization correctness.

The earlier MILESTONE5 record says Milestone 6 may proceed as a separate
development milestone. This is not blanket authorization for the offline work
described here: the offline design and current owner instructions require
separate implementation, environment, package, and migration approval.

## 2. System architecture

**APPROVED architecture:**

- Windows WPF desktop client communicates with the ASP.NET Core Web API over
  HTTPS.
- SQL Server is the authoritative central database. The desktop never connects
  directly to SQL Server and never contains server database credentials.
- Keep the layered projects: `DocuTrack.Domain`,
  `DocuTrack.Application`, `DocuTrack.Infrastructure`,
  `DocuTrack.Shared`, `DocuTrack.Backend`, and `DocuTrack.Desktop`.
- Use WPF MVVM conventions in desktop features and controller-based MVC
  conventions in the backend. Domain and application rules remain independent
  of UI and persistence concerns.
- A future local SQLite cache is a separate, non-authoritative desktop store;
  it does not replace SQL Server or become a central backup.

**EXISTING — VERIFIED IN WORKING COPY:** The backend uses ASP.NET Core,
controllers, and EF Core SQL Server infrastructure. The desktop project targets
`net9.0-windows` and uses WPF. The desktop project file currently references
only `DocuTrack.Shared`; the inspected desktop is a minimal shell, not a
completed MVVM client.

**NOT IMPLEMENTED:** The desktop HTTP/API integration, offline cache, lease
handling, and synchronization client are not present in the inspected working
copy. The HTTPS boundary is an approved architecture requirement, not a claim
that a complete desktop-to-backend flow has been implemented or verified.

## 3. Existing database foundation and business rules

**APPROVED:** Retain the original 12 application tables as the foundation:

1. `DEPARTMENTS`
2. `USERS`
3. `ROLES`
4. `USER_ROLE_ASSIGNMENTS`
5. `CATEGORIES`
6. `APPROVAL_ROUTING_RULES`
7. `DOCUMENTS`
8. `DOCUMENT_VERSIONS`
9. `APPROVAL_REQUESTS`
10. `APPROVAL_ACTIONS`
11. `ARCHIVE_RECORDS`
12. `ACTIVITY_LOGS`

The project’s approved schema document records no `BRANCHES` table. The
working-copy EF context has DbSets for these 12 application entities. This is a
source/model observation only: no live database was queried. Preserve the
existing `InitialCreate` migration; any separately authorized schema work must
be additive and must not edit that migration.

The approved schema also records `APPROVAL_REQUESTS.workflow_mode
NVARCHAR(30) NOT NULL`, `APPROVAL_ACTIONS.acted_by INT NULL` for system
auto-cancellation attribution, and nullable `ACTIVITY_LOGS.user_id` for
unknown-email login audit events. These decisions do not expand the original
12-table foundation.

**APPROVED — Option A:** Each ordinary user belongs to exactly one department.
Department-scoped role assignments must match that department; no role
combination permits cross-department access. The system-scoped Super Admin has
no department assignment and does not inherit department roles.

The five approved roles are:

| Role | Scope |
|---|---|
| Super Admin | System |
| Department Admin | Department |
| Department User | Department |
| Approver | Department |
| Records Manager | Department |

Users may hold multiple active department roles in their one department;
effective permissions combine applicable active roles but remain bounded by
department and resource policy. Super Admin access to documents requires an
explicit system permission and audit, not merely the Super Admin role.

**UNVERIFIED:** The live table count, migration history, seed data, and database
constraints were not rechecked against SQL Server for this task.

## 4. Authentication and authorization

**EXISTING — VERIFIED IN WORKING COPY:** Milestone 5 provides reusable
authentication and security components:

- ASP.NET Identity PBKDF2 password hashing, verification, and rehash support.
- HMAC-SHA256 JWT issuance and validation for issuer, audience, signature, and
  lifetime.
- A credential stamp derived from the stored password hash; password changes
  and hash rehashes invalidate existing token stamps.
- Per-token logout revocation recorded in `ACTIVITY_LOGS` and checked during
  authentication.
- Current user, account status, department, and role assignments loaded from
  persistence for authenticated requests.
- Policies for Super Admin, Department Admin, Department User, Approver, and
  Records Manager; reusable department/role, assigned-approver, and
  self-approval guards.
- Development-only Super Admin bootstrap from configured credentials.
- Sanitized production health responses and protected diagnostics.

These are a foundation, not production readiness. The guards must be integrated
into actual business endpoints. No document visibility or access-request
endpoints were established by the reviewed design. The current authentication
token contains user identity, token ID, and credential stamp, but no device
identity. Token revocation is per token, not per installation.

The MILESTONE5 completion record also notes that SQL-backed throttling has not
been integration-tested against SQL Server, activity/revocation/throttle
retention is unresolved, Development tracking is operation-driven, and an
abandoned login reservation can remain pending if finalization fails. The
reported security tests use fakes and EF Core InMemory; they do not prove
SQL Server concurrency or integration behavior.

## 5. Document visibility and access requests

### 5.1 Approved effective visibility

**APPROVED:** The only initial visibility scopes are `Private`, `Department`,
and `ManagersOnly`. Enforce visibility in backend queries for every read,
search, download, report, and synchronization response; client-side filtering
is presentation only.

| Principal | Private | Department | ManagersOnly |
|---|---|---|---|
| Creator | May browse while active and otherwise authorized. | May browse while active and otherwise authorized. | May browse while active and otherwise authorized. |
| Department User | No general browsing, except as an authorized creator. | Authorized active users in the same department may browse after the scope is approved. | No general browsing, except as an authorized creator. |
| Department Admin | No general browsing, except as an authorized creator. | Authorized active users in the same department may browse after the scope is approved. | May browse within their department. |
| Records Manager | No general browsing, except as an authorized creator. | Authorized active users in the same department may browse after the scope is approved. | May browse within their department. |
| Approver | Assigned approver gets task-scoped access only; an authorized creator may browse. | May browse as an authorized active same-department user; task assignment adds no separate general access. | Assigned approver gets task-scoped access only; an authorized creator may browse. |
| Super Admin | Only with explicit system-level permission and audit. | Only with explicit system-level permission and audit. | Only with explicit system-level permission and audit. |

Creator status is not a permanent grant. Creator access requires an active
account, valid current department membership and other applicable
authorization, and continued compliance with security policies. A disabled,
suspended, or otherwise unauthorized creator does not retain access merely
because they created the document. Do not remove ordinary creator access while
the creator remains active and authorized under the effective policy. Creator
status creates no role or permission bypass.

Department Users do not automatically see every document in their department.
Multiple roles combine only within the user’s single assigned department. An
Approver role alone does not grant general ManagersOnly access; assignment to
an approval task grants task-scoped access only. No individual document-user
sharing table is approved for v1.

### 5.2 Effective fields and access-request design

**APPROVED AS DESIGN; NOT IMPLEMENTED:** Keep current effective policy on
`DOCUMENTS`:

| Field | Proposed SQL definition | Meaning |
|---|---|---|
| `visibility_scope` | `nvarchar(20) NOT NULL`, default `Private` | Current effective, approved scope; constrain to the three approved values. |
| `offline_allowed` | `bit NOT NULL`, default `false` | Current effective permission for offline copies of existing server files; does not bypass lease, visibility, or sensitivity checks. |

The owner-approved additional table `DOCUMENT_ACCESS_REQUESTS` stores
structured pending/history for visibility changes, offline permission changes,
or both. Its approved design includes request ID, document and department,
requester, exact assigned approver, nullable requested visibility and offline
permission, status, request/decision timestamps, decision actor/reason, and a
`rowversion` concurrency token. At least one requested policy value must be
present.

Preserve the documented integrity requirements: composite department-matching
foreign keys; valid-scope/status/state check constraints; no cascading deletes;
a filtered unique index allowing at most one pending policy request per
document; indexes for assigned pending work and history; and conditional
state-transition updates guarded by `rowversion`. Pending requests never change
effective policy. Approval updates the requested effective fields, request
decision, and audit event atomically. Rejection leaves effective policy
unchanged. Repeated/stale decisions conflict and cannot apply twice. The
effective policy columns—not `ACTIVITY_LOGS`—are the source of current
authorization.

An access-request decision must be assigned to exactly one eligible, active,
same-department Approver through a separately approved resolver. The selection
policy remains proposed in Section 6. Requester self-approval is prohibited,
and the assigned Approver must be revalidated at decision time. Enabling
offline permission requires approval. An authorized Department Admin may
immediately revoke `offline_allowed` while online; this restrictive change is
audited and stops future downloads/synchronization. No access-policy action is
allowed offline.

## 6. Approval workflow

**APPROVED:** Keep the existing document approval workflow separate from
visibility/access requests and preserve its semantics:

- **PrimaryBackup / Option A:** Evaluate Primary rules in `rule_id ASC`; use the
  first eligible active Approver, excluding the submitter, document creator,
  and version uploader. Use Backup only if no Primary is available or eligible
  at submission time, also in `rule_id ASC`. If no Primary or Backup is eligible,
  block submission. Once submitted, do not automatically transfer an assigned
  cycle to Backup; resolve eligibility and withdraw/resubmit under the approved
  rules.
- **ParallelAny:** First decision wins. Approval approves the document and
  records remaining pending siblings as `Cancelled` with `AutoCancelled` and
  `acted_by = NULL`; rejection rejects the document and cancels pending
  siblings in the same manner.
- **ParallelAll:** Every mandatory approver must approve before the document is
  approved; any rejection rejects it and records remaining pending siblings as
  `Cancelled` with `AutoCancelled` and `acted_by = NULL`.
- **Sequential:** Snapshot all stages at submission; only the first is
  `Pending`, later stages are `Queued`. Each stage has an explicit
  `sequence_order` and exactly one assigned approver. Before promoting the next
  queued stage, verify its assigned approver is still active and holds the
  Approver role in the document's department. If the check fails, the promotion
  transaction must roll back and return HTTP 422. Never skip or replace/reassign
  the stage's approver; correct the workflow through the approved
  withdrawal/resubmission process where applicable. Rejection rejects the
  document and auto-cancels remaining queued stages.

### Approval-cycle identity, snapshots, and history

**APPROVED AS DESIGN — NOT IMPLEMENTED:** Introduce a separate
`APPROVAL_CYCLES` concept to group approval activity for each document
submission. Each submission or resubmission creates a new cycle GUID, even
when resubmitting the same document version. A document may have only one
active cycle at a time. After rejection or withdrawal, a later resubmission
creates a new cycle; previous cycles remain available as history.

Associate every approval request and approval action with its correct cycle.
Snapshot the workflow configuration and routing decisions at submission so
later routing-rule edits do not rewrite historical decisions. Preserve
historical routing rule IDs and relevant snapshot values, whether Primary or
Backup was selected and why, and candidate eligibility evaluations with their
reasons. Sequential stages have explicit `sequence_order`, with exactly one
assigned approver per stage.

Do not guess cycle groupings for ambiguous historical approval records. Leave
historical data unchanged unless a separately approved migration strategy
establishes a reliable mapping. Do not add `final_action_id` unless the
relationship to an action in the same cycle can be enforced by a database
constraint; otherwise omit it.

This approved cycle/history layer supplements the earlier workflow
specification, which defines workflow modes but does not define cycle grouping.
It does not replace or change those modes. The explicit Sequential rollback and
HTTP 422 behavior above is also an owner-approved clarification.

Only an active Records Manager in the document’s department may archive an
Approved document. Archival, status update, and audit are one transaction.
Archived documents reject edits, new versions, and approval submissions while
preserving history.

**PROPOSED — OWNER APPROVAL REQUIRED:** Use a separate access-request resolver.
Existing routing information may inform candidate selection but must not change
the document workflow. The proposed deterministic policy is eligible Primary
rules in existing order, then Backup only if no eligible Primary exists at
request creation; exclude the requester; require active account, matching
department, and current Approver role; snapshot exactly one approver; fail
request creation if none is eligible; and never silently reassign a pending
request. Whether this Primary/Backup policy applies to access requests remains
an owner decision. Do not apply ParallelAny, ParallelAll, or Sequential to
access requests without a separate decision.

## 7. Offline authorization and device security

**APPROVED:** Maximum offline authorization lease is 72 hours from the last
successful online authentication and authorization refresh. It is a project
policy, not a universal standard. A server-issued cryptographically signed
lease is bound to the authenticated user, enrolled device identity/public key,
current department/authorization state, issue/expiry time, and limited offline
capabilities. Expiry locks cached business information and offline operations
until online reauthentication and authorization refresh succeed.

Every online operation and synchronization replay revalidates account status,
department, roles/permissions, document visibility, and operation validity
using server state; queued/client-supplied IDs, roles, and authorization
decisions are not trusted. Approval/rejection, archive, user/role
administration, routing, and access-policy changes remain online-only.
Offline-prepared submissions remain drafts until server validation and
acceptance.

**NOT IMPLEMENTED:** There is no device registry, device key enrollment,
device-specific JWT claim/revocation, or lease issuer/validator in the
inspected source.

**PROPOSED — OWNER APPROVAL REQUIRED:** Add a central `USER_DEVICES` registry
unless an approved external device-identity service is selected. Persist device
identity, user binding, public key, status/revocation information, and lease
generation. Keep the private key protected on the desktop with approved
Windows security mechanisms. `ACTIVITY_LOGS` must not be repurposed as this
registry: audit events do not provide constrained current device state,
atomic registration/revocation, or reliable one-device lookup.

Revoke devices online; reject future leases and synchronization for revoked
device identities. A disconnected device cannot receive immediate revocation:
an already issued lease may remain usable until its 72-hour expiry. Device
disablement, password changes, permission changes, and remote wipe cannot be
enforced immediately on disconnected clients. Protect against clock rollback
using signed server time and a protected monotonic/last-seen anchor; fail closed
when time is uncertain. Reboot and privileged local tampering remain residual
risks. Device enrollment proofing, MFA/step-up, key replacement, and lease
key-rotation procedures still require owner/security review.

## 8. Local storage, encryption, and pending drafts

### 8.1 Existing server documents versus new draft attachments

**APPROVED:** Do not cache contents of previously existing server documents
offline until a document sensitivity classification is designed and approved.
`offline_allowed` defaults to `false`; even future approval requires a valid
lease, current authorization and approved visibility, and an eligible
non-highly-sensitive classification. Revocation stops future downloads but
cannot guarantee removal from disconnected devices.

**APPROVED:** New files selected/created locally for an offline draft may be
staged temporarily in encrypted, account-isolated storage tied to that user,
draft, and enrolled device. They remain invisible to other users and are not
accepted server documents. The server validates file content, authorization,
department, and security conditions before accepting the submission. Expired
leases lock the draft and attachments. Account switching cannot expose them.
Temporary files, previews, thumbnails, and exports need equivalent protection.
Staging a new attachment never grants permission to download an existing
server document; no central table is proposed solely for local draft
attachments.

### 8.2 SQLite and keys

**PROPOSED — OWNER APPROVAL REQUIRED:** SQLite is the preferred local cache and
durable outbox candidate, not an installed or selected provider. Keep its
schema/context separate from central SQL Server. Evaluate EF Core 9 support,
provider and native-library licenses, Windows packaging, support/maintenance,
transaction recovery, and encryption coverage for database, WAL/SHM, and
temporary files before selection. SQLite alone is not encrypted.

Protect local database keys using reviewed Windows DPAPI/CNG or device-bound
key storage; never place plaintext keys beside local data. Encrypt staged
attachments separately and enforce per-user ACLs. DPAPI protection for a
Windows profile does not by itself isolate multiple DocuTrack accounts using
that same profile. Device-bound keys improve resistance to copying but may make
data unrecoverable after profile/device loss.

No general administrative decryption escrow is proposed for v1. Loss of the
only device/key may permanently lose unsynchronized drafts and attachments;
accepted server records can be recovered online after authorization. A
user-controlled recovery secret or organization escrow would need a separate
owner-approved design, controls, and audit. SSD deletion is not guaranteed
secure erasure.

### 8.3 Pending work behavior

**PROPOSED — OWNER APPROVAL REQUIRED** for final logout-retention and key
recovery policy. Safe defaults:

| Event | Behavior |
|---|---|
| Application closes offline | Preserve encrypted account/device-bound drafts and outbox; lock keys on close and recheck lease on restart. |
| Logout while offline | Lock immediately; retain encrypted work for that account by default; require explicit confirmation to discard. Offline logout cannot revoke a server token or remotely purge data. |
| Another user signs in | Keep the prior account partition inaccessible; never rely on UI separation alone. |
| Original user returns | Require online reauthentication, active device validation, and authorization refresh before unlock/sync. A replacement device needs an approved recovery method. |
| Lease expires | Lock metadata, drafts, staged attachments, and operations without silently deleting them; require online reauthentication/refresh. |
| Device is lost | Revoke when connectivity permits; block future server access. Do not claim immediate remote wipe or transfer of local drafts. |
| Queued draft is no longer authorized | Reject/mark for explicit review, preserve encrypted local work under policy, do not silently modify or reassign; expire inaccessible partial server uploads. |
| Upload is interrupted | Resume only the same validated account/device-bound upload session using acknowledged offsets/hashes; incomplete content stays inaccessible and retries do not duplicate documents/versions. |

## 9. Synchronization and conflict management

**NOT IMPLEMENTED:** No durable client outbox, server operation receipt, change
feed, sync checkpoint, or sync worker was found in the inspected source/model.
No live database feature state was checked.

**PROPOSED — OWNER APPROVAL REQUIRED:**

- Give every queued operation a unique client operation ID bound to user and
  device, operation type, payload hash, dependencies, base server version/ETag,
  encrypted payload/file manifest, retry metadata, and visible status.
- Add `SYNC_OPERATION_RECEIPTS` for durable multi-instance idempotency. Store
  the user/device/operation key, payload hash, and replayable original outcome.
  Commit receipt and accepted mutation atomically. Same key/hash returns the
  original result; same key/different hash conflicts. Unique constraints and
  transactions arbitrate duplicate requests across API instances. Approve
  retention before implementation.
- Evaluate SQL Server Change Tracking first for incremental change keys and
  checkpoints. Its availability/configuration has not been verified against a
  live database. Fix a high-watermark per sync pass, use consistent
  pagination/snapshot semantics, validate retention/min-valid versions, and
  force a full authorized resnapshot when a checkpoint is expired. Add
  `SYNC_CHANGE_OUTBOX` only if Change Tracking is unavailable or insufficient;
  a bare identity/timestamp cursor is not a safe committed-change watermark.
- Reauthorize every replay and download against current server state. Role,
  department, account, visibility, or offline-permission changes require
  tombstones/purge instructions or a full rescope; do not silently leave
  unauthorized cached records. The required authorization-version/invalidation
  mechanism is not present and remains to be designed.
- Resume uploads with server-issued session IDs, chunks, acknowledged offsets,
  and hashes. Incomplete uploads are not visible; the final operation is
  idempotent and revalidated before acceptance.
- Use rowversions/ETags/base versions where justified; never silently
  overwrite. Present conflicts for explicit rebase/discard. Multiple
  workstations have separate queues and rely on server idempotency/concurrency
  controls.

Offline approval/rejection, archive, user/role administration, routing, and
permission changes are never queued for offline completion.

## 10. Reporting, analytics, dashboards, backup, and deployment

### Approved project requirements

**APPROVED PROJECT REQUIREMENTS — NOT CLAIMED AS IMPLEMENTED:** The overall
project must deliver database deployment, data synchronization and backup,
MVC architecture, report generation, data analytics, a dashboard, other
approved system capabilities, and thorough testing before presentation.

The dashboard and analytics must include meaningful graphs and visual
analytics. Appropriate chart choices include bar charts, line charts, pie or
doughnut charts, stacked bar charts where useful, and KPI summary cards.
Reports, charts, dashboards, and exports must preserve approved role-based,
account-status, department, and document-visibility authorization. Client-side
filtering and `ACTIVITY_LOGS` alone are not authorization boundaries.

### Details still requiring design/approval

**UNRESOLVED:** Do not invent final metric definitions or formulas, data
sources, aggregation rules, refresh intervals, export formats, report-specific
role visibility, backup retention, RPO/RTO targets, deployment topology,
disaster-recovery procedures, or operational controls. Define and approve
these before implementing the corresponding features.

A local SQLite cache is not a central backup. Define coordinated SQL Server
and central file-storage backup/restore, encryption, and restore exercises.
Production deployment still requires safe environment configuration, managed
secrets, HTTPS, access-controlled storage, logging/monitoring, migration
approval, and operational/security testing. The desktop never receives SQL
Server credentials.

## 11. Database change inventory

| Addition | Status |
|---|---|
| Original 12 application tables | Existing approved foundation; live database not queried during this review. |
| `APPROVAL_CYCLES` | Approved design addition; not implemented. |
| `DOCUMENT_ACCESS_REQUESTS` | **APPROVED design addition; NOT IMPLEMENTED.** |
| `DOCUMENTS.visibility_scope` | **APPROVED design addition; NOT IMPLEMENTED;** default `Private`. |
| `DOCUMENTS.offline_allowed` | **APPROVED design addition; NOT IMPLEMENTED;** default `false`. |
| `USER_DEVICES` | **PROPOSED — OWNER APPROVAL REQUIRED.** |
| `SYNC_OPERATION_RECEIPTS` | **PROPOSED — OWNER APPROVAL REQUIRED.** |
| `SYNC_CHANGE_OUTBOX` | **PROPOSED conditional fallback only** if SQL Server Change Tracking is unavailable or insufficient. |
| Document `rowversion` | **PROPOSED if needed after concurrency review;** not in current document model. |

The approved `APPROVAL_CYCLES` and `DOCUMENT_ACCESS_REQUESTS` designs are not
existing tables. The request-table design includes its `rowversion`,
request/document/user composite relationships, state/scope checks, indexes,
and filtered uniqueness. The cycle design's detailed physical schema and
constraints still require database review. The original 12-table foundation
remains intact. Approval of a design does not authorize implementation or
migration; all schema changes must be additive, and a separate explicit
authorization is required before preparing or applying migrations. Do not edit
`InitialCreate`. No proposed table or field may be described as present in the
database until implemented and verified.

The earlier offline decision record described `DOCUMENT_ACCESS_REQUESTS` as
the one additional application table approved at that time. The later
owner-approved `APPROVAL_CYCLES` design adds a second design-level addition;
this supersedes only that earlier count, not the original 12-table foundation
or any implementation/migration authorization boundary.

## 12. Development-environment safety gate

**IMPLEMENTED SAFEGUARDS — VERIFIED IN WORKING-COPY SOURCE; NOT PROVISIONED:**

- `appsettings.Development.json` no longer contains the protected
  `DocuTrack` connection target or protected storage path. It identifies the
  approved storage root and leaves the connection target for approved secrets
  or environment configuration.
- `DevelopmentDatabaseTargetValidator` independently requires endpoint
  `localhost` and catalog `DocuTrack_Development` for runtime and design-time
  use. It rejects missing, malformed, unknown, protected, and production targets.
- `DocuTrackDbContextFactory` has no fallback; it requires an explicit
  `DOCUTRACK_DESIGNTIME_CONNECTION` and validates it independently.
- Runtime `AddInfrastructure` validates the effective connection string before
  registering SQL Server use.
- Development Super Admin bootstrap validates the actual configured runtime
  connection string through the registered target validator before any database
  store access; missing credentials remain a no-op.
- `DevelopmentStoragePathValidator` requires an absolute approved storage root,
  rejects protected-workspace containment, and fails closed for inaccessible
  or reparse-point/junction path segments. A missing approved storage leaf is
  accepted only after its drive root and every parent segment are confirmed;
  a missing drive/root or ancestor is rejected.

**REQUIRED BEFORE FUTURE STARTUP — separate authorization and provisioning:**

1. Approve and provision a distinct isolated development database/catalog,
   never `DocuTrack`.
2. The approved development storage path is already selected as
   `D:\Codes\C#\DocuTrack_DevelopmentStorage`; the directory remains
   unprovisioned. Provision it only with separate authorization, outside the
   protected original tree; selecting the path did not create the directory.
3. Configure secrets only through approved User Secrets/environment/managed
   secret mechanisms, without committing credentials.
4. Review Development bootstrap behavior against the approved isolated target
   before launching anything.

No such configuration, database, or storage changes were made for this
document.

## 13. Approved decisions

**APPROVED as architecture/business policy, not implementation authorization:**

- WPF desktop → HTTPS ASP.NET Core API → authoritative SQL Server; no direct
  desktop database access.
- Layered project structure and approved roles; ordinary users belong to
  exactly one department.
- Existing 12-table foundation and unchanged `InitialCreate`.
- `APPROVAL_CYCLES` as a separate approval-cycle design: every submission and
  resubmission receives a new cycle GUID; only one cycle is active per document;
  prior cycles remain historical; requests/actions are linked to their cycle;
  and workflow, routing, and candidate-eligibility decisions are snapshotted.
  This approved design is not implemented.
- Existing document approval-mode semantics remain intact.
- Maximum 72-hour offline authorization lease, bound to user and enrolled
  device; lock after expiry and fail closed when time validity is uncertain.
- `Private`, `Department`, and `ManagersOnly` are the only initial visibility
  scopes. Multiple active roles combine within one department; creator access
  remains conditional on current authorization.
- Super Admin document access requires explicit system permission and audit.
- `DOCUMENT_ACCESS_REQUESTS` and the two effective `DOCUMENTS` fields are
  approved at design level only, with the integrity, transaction, concurrency,
  audit, and department-isolation requirements in this document.
- Existing server document contents remain uncached offline until sensitivity
  classification is designed and approved; default `offline_allowed=false`.
- New offline-draft attachments may be staged only in protected,
  account-isolated local storage; server acceptance follows online validation.
- Online-only operations, current-server reauthorization on replay, and no
  individual sharing table for v1.
- SQLite is a candidate, not an approved/installed provider.

## 14. Proposed decisions awaiting owner approval

**PROPOSED — OWNER APPROVAL REQUIRED:**

1. Device enrollment proofing, `USER_DEVICES` versus an approved external
   service, proof-of-possession, revocation generations, and recovery.
2. Applying deterministic Primary/Backup rule ordering to access requests;
   this must remain separate from document approval behavior.
3. `SYNC_OPERATION_RECEIPTS`, its outcome format and retention; SQL Server
   Change Tracking configuration/retention; and `SYNC_CHANGE_OUTBOX` only as a
   fallback.
4. Detailed `APPROVAL_CYCLES` schema/constraints, active-cycle enforcement, and
   any reliable mapping of ambiguous historical approval records. The approved
   cycle behavior itself is not unresolved; do not guess historical mappings.
5. Authorization-version invalidation/tombstones and the behavior of existing
   caches after role, department, document visibility, or offline permission
   changes.
6. Document concurrency-token choice, if required for permitted edits.
7. EF Core 9-compatible SQLite encryption provider, license/native deployment,
   DPAPI/CNG/TPM approach, backups, and key recovery/escrow.
8. Pending-work retention on logout/account switch, key-loss recovery, and
   precise rejected/conflicted draft resolution.
9. Sensitivity classification source and authorized editor before any offline
   cache of existing server files.
10. Isolated Development SQL Server catalog/storage and safety configuration.
11. Detailed report/metric definitions, chart aggregation and refresh rules,
    export formats and role visibility, backup retention/RPO/RTO, deployment
    topology, disaster recovery, and operational controls.

Until device identity/revocation and lease handling are approved and
implemented, do not issue production offline leases. Until idempotency and a
durable change-feed/invalidation strategy are approved and implemented, do not
synchronize mutating operations.

## 15. Implementation sequence and authorization gates

The sequence below is a recommendation, not authorization:

1. **Final architecture closure and owner review:** accept this consolidated
   architecture record, identify any remaining owner decisions, and authorize
   the next milestone separately. Acceptance does not authorize implementation.
2. **Development-environment safety work:** obtain separate authorization to
   replace unsafe Development/design-time targets and add fail-closed
   validation.
3. **Isolated environment provisioning:** obtain separate approval to provision
   and verify a distinct Development database and storage location.
4. **Database change package:** review additive schema, defaults, constraints,
   indexes, and historical mapping; obtain explicit migration authorization.
   Keep `InitialCreate` unchanged.
5. **Backend visibility and access requests:** implement server-side
   authorization and the separate access-request transaction workflow without
   changing document approval behavior.
6. **Approval cycles and workflow:** implement the approved cycle identity,
   history, request/action associations, snapshots, and explicit sequential
   stage ordering while preserving every approved workflow semantic.
7. **Device enrollment and offline leases:** implement approved device
   binding/revocation and signed 72-hour lease behavior after enrollment and
   key decisions are approved.
8. **Encrypted local cache and drafts:** select an approved provider/key
   lifecycle, then implement account/device isolation and offline
   draft/new-attachment staging.
9. **Synchronization and conflict handling:** implement approved receipts,
   change-feed/checkpoint, resumable uploads, authorization invalidation,
   retry, and conflict behavior.
10. **Existing server-document offline access:** only after sensitivity
    classification and separate approval.
11. **Reports, analytics, dashboards, backup, deployment, and comprehensive
    testing:** deliver the required project scope after detailed definitions,
    operational controls, and test plans are approved.

Every database, package/provider, key-management, environment, and runtime
change requires its own explicit approval. This document does not authorize
implementation.

## 16. Risks, limitations, and assumptions

- Offline expiry and revocation cannot be immediate on a disconnected device;
  a privileged local user may tamper with time, client state, or cached data.
- Device key loss can make unsynchronized drafts permanently unrecoverable
  unless an owner-approved recovery design exists.
- SQL Server Change Tracking enablement, retention, and permissions are
  **UNVERIFIED**; no database connection was made.
- The working-copy model is not proof of live SQL Server schema, seed data, or
  migration state.
- The actual User Secrets values, environment variables, storage-directory
  contents, and Git-tracked/history secret state were not inspected.
- Previously reported Milestone 5 test/build results were not rerun here and do
  not establish production readiness or real SQL Server concurrency.
- Design-only fields/tables and proposed device/synchronization services must
  not be represented as existing functionality.
- The Development database and storage settings remain unsafe; application
  startup is a hard stop until the separate environment-safety gate is
  completed.

## 17. Verification and source references

**Source documents reconciled:**

- `Documentation\OFFLINE_SECURITY_AND_VISIBILITY_ARCHITECTURE_DECISIONS.md`
- `Documentation\MILESTONE5_COMPLETION_AND_SECURITY_REVIEW.md`
- `Documentation\APPROVAL_WORKFLOW_RULES.md`
- Owner-supplied Design Closure Assessment in the conversation (read-only).

**Working-copy implementation/configuration inspected read-only:** backend
`Program.cs`, `appsettings.json`, `appsettings.Development.json`,
`BackendServiceRegistration.cs`, `DependencyInjection.cs`,
`DocuTrackDbContextFactory.cs`, `DocuTrackDbContext.cs`, `AuthService.cs`,
`UserAuthStore.cs`, `JwtTokenService.cs`, JWT validation/options,
`CurrentUserContextMiddleware.cs`, `CurrentUserContext.cs`,
`AuthorizationGuards.cs`, `UserRoleAuthorizationHandler.cs`,
`ApprovalRoutingRule.cs` and its EF configuration, user/role assignment
entities/configuration, `ActivityAuditStore.cs`, `ActivityLog.cs` and its
configuration, `Document.cs` and its configuration, and the backend/desktop
project files.

**Final verification:** This is the only file created by this consolidation.
No source or project files, application configuration, databases, migrations,
packages, accounts, credentials, keys, secrets, storage content, or Git history
were changed. No application was started; no SQL Server connection was made;
no database was accessed; and no build, test, migration, package installation,
or deployment command was run. The protected original workspace and its
storage were not opened, inspected, or accessed.
