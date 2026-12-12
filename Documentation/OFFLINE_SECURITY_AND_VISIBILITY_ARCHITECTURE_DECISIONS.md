# DocuTrack Offline Security and Document Visibility Decisions

## Status and scope

This document records approved architecture decisions for offline authorization,
document visibility, access-policy requests, local caching, and synchronization.
It is a design record only. It does not authorize source changes, package
installation, database changes, migrations, application startup, or deployment.

The existing 12 application tables remain intact. `DOCUMENT_ACCESS_REQUESTS`
is the one additional application table approved by the owner. Any other
central schema addition requires separate approval. The existing
`InitialCreate` migration remains unchanged; future schema changes must be
additive.

## 1. Offline authorization and the 72-hour lease

The desktop may use cached business metadata and prepare permitted drafts and
queued work only while a valid offline authorization lease remains in force.
The maximum lease is **72 hours from the last successful online
authentication and authorization refresh**. This is a project policy, not a
universal security standard.

The backend issues a cryptographically signed lease after successful online
authentication and current authorization checks. It is bound to:

- The authenticated user.
- An enrolled device identity and device public key.
- The user's current department and authorization version.
- The lease issue and expiry times.
- The limited offline capabilities granted to that user/device.

The lease is not a substitute for server authorization. On every synchronization
or online operation, the API authenticates the user and revalidates account
status, department membership, permissions, document visibility, and operation
validity using current server-side state. It ignores client-supplied department
IDs, cached roles, and queued authorization decisions.

At lease expiry, lock cached business information and offline operations until
online reauthentication and authorization refresh succeed. Online-only
operations include approval/rejection, archive, user and role administration,
routing changes, visibility/access-policy changes, and other security- or
concurrency-sensitive actions. An offline-prepared submission remains a local
draft until the server validates and accepts it.

### Time and revocation limitations

Use the signed server expiry, protected last-seen server time, and a monotonic
clock anchor to detect local clock rollback. If time validation is uncertain or
rollback is detected, fail closed and require online revalidation. A monotonic
clock may reset on reboot, and ordinary software cannot guarantee lease expiry
against a privileged local user who can alter system time, restore local state,
or modify the client. A TPM-backed trusted clock may strengthen a managed-device
deployment, subject to availability and a separate technical/security review.

A disconnected device cannot receive immediate account disablement, password
change, permission revocation, or remote wipe. These take effect on the next
successful online connection, subject to the 72-hour lease boundary and the
local device's security state. Do not claim that the lease provides immediate
remote revocation.

## 2. Document visibility permissions

The only initial visibility scopes are `Private`, `Department`, and
`ManagersOnly`. Visibility is evaluated by the backend on every read, search,
download, report, and synchronization request. Client-side filtering is only a
presentation aid and never an authorization boundary.

| Principal | Private | Department | ManagersOnly |
|---|---|---|---|
| Creator | May browse while active and otherwise authorized. | May browse while active and otherwise authorized. | May browse while active and otherwise authorized. |
| Department User | No general access, except as an authorized creator. | Authorized active users in the same department may browse. | No general access, except as an authorized creator. |
| Department Admin | No general access, except as an authorized creator. | Authorized active users in the same department may browse. | May browse within their department. |
| Records Manager | No general access, except as an authorized creator. | Authorized active users in the same department may browse. | May browse within their department. |
| Approver | An assigned approver receives task-scoped access only; an authorized creator may browse. | May browse as an authorized active same-department user; assignment alone adds no browsing privilege. | An assigned approver receives task-scoped access only; an authorized creator may browse. |
| Super Admin | Only with explicit system-level permission; audit access. | Only with explicit system-level permission; audit access. | Only with explicit system-level permission; audit access. |

Department-scoped access additionally requires an active account and matching
department. Department Users do not automatically see all department documents:
they receive the Department-scope grant only after that scope is approved and
only while the server's other authorization conditions hold.

A user may have multiple active role assignments within their single assigned
department. Effective permissions combine the permissions of all applicable
active roles, subject to department isolation and the document's effective
visibility policy. For example, a user with both Department Admin and Approver
roles receives applicable Department Admin browsing permissions as well as
Approver task permissions. An Approver role alone does not grant general
ManagersOnly browsing access. Assignment to an approval task grants task-scoped
access only; it does not independently grant general document browsing. No
combination of department-scoped roles grants access to another department's
documents. Super Admin remains governed by explicit system-level permissions
and audited access; its permissions are not inferred from department-scoped
role combinations.

Creator status is not a permanent authorization grant. Creator access requires
the creator's account to remain active, current department membership and other
applicable authorization conditions to remain valid, and continued compliance
with security and access policies. A disabled, suspended, or otherwise
unauthorized account does not retain access solely because it created the
document. Do not remove ordinary creator access while the account remains
active and authorized under the effective visibility policy. Creator status
does not create a role or permission bypass.

Individual sharing with selected users is out of scope for the first version.
No document-user ACL table is approved. The current generic department-read
guard must not be used by itself to implement document visibility: its
Super-Admin read path must not become an implicit unrestricted document grant.
Super Admin document access requires an explicit system permission and audit.

## 3. Effective document policy and access-request schema

The current model has no document visibility/offline fields. The following
additions are approved as a design for future implementation; they are not
implemented in this phase.

### `DOCUMENTS` effective fields

| Column | Proposed SQL type | Nullability/default | Purpose |
|---|---|---|---|
| `visibility_scope` | `nvarchar(20)` | `NOT NULL`, default `Private` | Current effective, approved visibility scope. Check constraint permits only `Private`, `Department`, `ManagersOnly`. |
| `offline_allowed` | `bit` | `NOT NULL`, default `0` | Current effective permission for offline file caching. Applies to file content, not a grant to bypass visibility or lease checks. |

The current effective values on `DOCUMENTS` are the source of authorization
state. `ACTIVITY_LOGS` is not used to determine current access.

### `DOCUMENT_ACCESS_REQUESTS`

This table stores structured pending and historical requests to change
visibility, offline-file permission, or both.

| Column | Proposed SQL type | Nullability and purpose |
|---|---|---|
| `access_request_id` | `uniqueidentifier` | `NOT NULL` primary key; stable request identity. |
| `document_id` | `int` | `NOT NULL`; target document. |
| `department_id` | `int` | `NOT NULL`; document's department, used for scope integrity. |
| `requested_by` | `int` | `NOT NULL`; authenticated requester. |
| `assigned_approver` | `int` | `NOT NULL`; exact active eligible same-department Approver assigned to decide. |
| `requested_visibility_scope` | `nvarchar(20)` | Nullable; requested scope, if this request changes visibility. |
| `requested_offline_allowed` | `bit` | Nullable; requested offline-file permission, if this request changes that permission. |
| `request_status` | `nvarchar(20)` | `NOT NULL`; constrained to `Pending`, `Approved`, `Rejected`, or `Cancelled`. |
| `requested_at` | `datetime2(7)` | `NOT NULL`; server timestamp. |
| `decided_by` | `int` | Nullable while pending; actor for an approval, rejection, or authorized cancellation. |
| `decided_at` | `datetime2(7)` | Nullable while pending; server decision timestamp. |
| `decision_reason` | `nvarchar(500)` | Nullable; decision or rejection explanation, subject to audit/content policy. |
| `row_version` | `rowversion` | `NOT NULL`; optimistic concurrency token to prevent duplicate decisions. |

At least one of `requested_visibility_scope` or `requested_offline_allowed`
must be non-NULL. The requested scope has the same allowed values as the
effective scope. Check constraints require decision actor/time for Approved
and Rejected terminal states, and require them to be absent while Pending.
Cancellation actor rules must allow system cancellation only if the owner
approves such a path.

### Relationships, constraints, and indexes

- Add a unique key on `DOCUMENTS(document_id, department_id)` so a composite
  request FK can enforce that the request's department matches its document.
- Use composite FKs from `(requested_by, department_id)`,
  `(assigned_approver, department_id)`, and `(decided_by, department_id)` to
  the existing Users `(user_id, department_id)` key. This enforces
  same-department membership. Request/actor references use Restrict/NoAction.
- Keep document, user, and request history from being cascade-deleted.
- Add a filtered unique index on `document_id` for `request_status = 'Pending'`
  to permit at most one pending access-policy request per document.
- Add indexes for pending work by assigned approver/status/time and request
  history by document/request time.
- Enforce request state transition with a conditional update and rowversion.
  A repeated or stale decision must affect zero rows and be reported as a
  conflict; it must not apply the policy a second time.

If existing `DOCUMENTS` rows are migrated, their safe defaults are
`visibility_scope = 'Private'` and `offline_allowed = 0`. Any data backfill or
policy widening requires separate review and approval.

`visibility_approved_by`, `visibility_approved_at`, and
`requested_visibility_scope` are not needed as `DOCUMENTS` columns in this
design: request and decision state belongs in `DOCUMENT_ACCESS_REQUESTS`, and
the current effective scope is already on `DOCUMENTS`. This avoids duplicate
pending state and misleading approval metadata. The separate request table is
necessary to persist the assigned approver, requester, identity, status,
timestamp, offline-permission request, and decision history safely.

## 4. Access-request approval workflow

1. Requests are submitted online. The API derives the requester and department
   from the authenticated server context and loads the document from the
   database. Client-provided ownership or role values are ignored.
2. The backend assigns an eligible, active Approver from that document's
   department and snapshots the exact approver in the request row. If no
   eligible approver is available, request creation fails rather than silently
   selecting an ineligible user.
3. The requester cannot be the assigned approver or decide their own request.
   At decision time, the backend revalidates the assigned approver's active
   account, department, current Approver role, and exact assignment.
4. While Pending, the effective `DOCUMENTS.visibility_scope` and
   `offline_allowed` values remain unchanged. The assigned approver receives
   task-scoped access to decide only.
5. In one SQL transaction, approval conditionally marks the request Approved,
   updates the requested effective policy value(s), records actor/time, and
   writes the corresponding `ACTIVITY_LOGS` event. Rejection conditionally
   marks the request Rejected, leaves effective policy unchanged, and writes
   an audit event. Concurrent or repeated decisions fail as stale/conflicting
   operations.
6. Offline permission enabling requires approval. An authorized Department
   Admin may revoke `offline_allowed` immediately while online; this
   restrictive operation does not wait for an approval. It updates effective
   state and records an audit event transactionally. Future downloads and
   synchronization responses must stop returning that file.
7. Record request submission, assignment, approval, rejection, cancellation,
   and immediate offline-permission revocation in `ACTIVITY_LOGS`. These
   records supplement, but never replace, current effective policy or
   structured request state.

Do not merge access-policy requests into the existing document approval
workflow in a manner that changes its `PrimaryBackup`, `ParallelAny`,
`ParallelAll`, or `Sequential` semantics.

## 5. Offline files and sensitivity

### Previously existing server documents

These are files already stored centrally and downloaded to a desktop for
offline viewing. Offline caching of their contents remains prohibited until a
document sensitivity classification system is designed and approved.
`offline_allowed` defaults to `false`. Even after a future approval permits
offline caching, it also requires:

- A valid, unexpired lease bound to the current user and enrolled device.
- Current approved document visibility for that user.
- An eligible sensitivity classification that is not highly sensitive.
- Successful backend authorization at the time the file is downloaded.

Revocation stops future downloads and causes future synchronization to deny
the file, but cannot guarantee erasure of copies already present on a
disconnected device.

### New attachments prepared for an offline draft

These are files selected or created locally while preparing a new submission
without connectivity, not copies of existing server documents. Recommend
allowing them to be staged temporarily as part of the user's encrypted offline
draft. They must:

- Remain in encrypted, account-isolated local storage and be associated with
  the authenticated user's local draft and enrolled device.
- Remain invisible to other users and must not appear as accepted server
  documents.
- Not be uploaded or submitted as an accepted document until online; the server
  must validate and authorize the operation before acceptance.
- Pass the server's normal file validation, authorization, department, and
  security checks before acceptance.
- Resume interrupted uploads safely without creating duplicate documents or
  versions.
- Become inaccessible with the draft when the lease expires, until online
  reauthentication succeeds.
- Remain isolated on account switch. Logout and pending-work retention follow
  the existing encrypted pending-work policy.
- Receive the same protection for temporary files, previews, thumbnails, and
  exports as for the staged attachment.

A locally staged attachment does not authorize downloading or caching an
existing server document. This recommendation does not authorize offline
approval, archive, routing, access-policy changes, or user/role administration.
No new central database table is proposed solely for local draft attachments.
Metadata, permitted drafts, and pending operations remain subject to the valid
72-hour lease.

## 6. SQLite, encryption, and local cache security

SQLite remains the preferred local cache and durable outbox candidate. Keep
its schema/context separate from the central SQL Server EF context and
migrations. The local database is not authoritative, a SQL Server substitute,
or a central backup.

Before selecting a provider, evaluate EF Core 9 compatibility, native Windows
runtime packaging, provider maintenance, transaction and WAL recovery behavior,
concurrency, migration strategy, diagnostics, and each package/native
dependency's license. SQLite core licensing does not automatically settle the
license of a bundled provider. SQLCipher and its managed/native distribution
have separate licensing and support considerations. No package is selected or
installed by this decision.

Use full database encryption that includes WAL/SHM and temporary data, such as
an approved SQLCipher provider, or an equivalently reviewed approach. Protect
keys with Windows DPAPI/CNG or another approved Windows credential mechanism;
do not store plaintext keys beside the database. Encrypt staged offline-draft
attachments separately, restrict directories with per-user ACLs, and protect
temporary files, previews, thumbnails, and exports equivalently. Bind staged
files to the user's local draft and device, and keep them inaccessible to
another account. Define a recovery approach for key/profile loss before
production; user-bound key protection may make data unrecoverable after profile
loss. Physical deletion on SSDs is not guaranteed secure erasure.

Partition cache and outbox by authenticated account/device. On account switch,
lock the prior account's cache immediately and never expose it to the new
account. Preserve queued work only encrypted and inaccessible to another
account until the original user reauthenticates, or discard only after explicit
user confirmation. On logout, lock immediately and follow the approved purge
policy; a disconnected device cannot be remotely purged.

## 7. Synchronization and conflicts

The desktop uses a durable local outbox. Each operation has a unique client
operation ID, account/device binding, operation type, local aggregate ID,
dependencies, base server version/ETag, payload hash, encrypted payload/file
manifest, retry metadata, and explicit status such as Pending, Uploading,
Synchronized, Failed, Conflict, or NeedsReauth.

The server must provide durable idempotency: the same authenticated user,
operation ID, and payload hash returns the original outcome; reuse of that ID
with a different payload returns a conflict. The idempotency receipt and
accepted operation must be committed atomically. No such mechanism was found
in the current model, so its central persistence approach and retention require
separate approval before sync implementation.

A single per-profile worker automatically resumes on connectivity and after
restart. It processes dependencies in order, applies bounded exponential
backoff with jitter, supports manual retry, and displays the last successful
sync time, pending count, and actionable failure reason. Authentication expiry
pauses work until reauthentication. Server authorization is revalidated for
every replay.

Uploads use server-issued upload-session IDs, chunks, acknowledged offsets and
content hashes. Interrupted uploads resume safely; incomplete files are not
visible, and retries must not create duplicate documents or versions. New
attachments staged for an offline draft remain encrypted and account-isolated
with that draft, inaccessible after lease expiry until online reauthentication,
and are not accepted server documents. Offline submissions remain local drafts
until the server validates and accepts them. Approval/rejection, archive,
user/role administration, routing, and permission changes are never queued for
offline completion.

Use ETags/rowversions and base versions for conflict detection. Never silently
overwrite. Present server and local versions and require an explicit rebase or
discard decision for permitted drafts. Changed department membership,
visibility, category, account status, or file permission yields a visible
failure/conflict rather than an authorization bypass. Separate devices have
separate queues; server idempotency and concurrency control prevent duplicate
or lost updates across workstations.

Incremental downloads require a durable checkpoint/change-feed mechanism that
does not miss changes across a page/checkpoint boundary. No approved change
feed mechanism was found. Its implementation and retention must be reviewed
before synchronization begins; it must scope every returned row/file to
current server authorization.

## 8. Device loss, account revocation, and expiry limitations

| Event | Required response | Limitation |
|---|---|---|
| Lease expires | Lock cache and operations until online reauthentication and refresh. | Privileged local users may manipulate time or client state; software-only expiry is not tamper-proof. |
| Account, password, department, or role changes | Enforce on next online connection; reject queued work no longer authorized; refresh or purge cached data. | A disconnected device cannot receive immediate revocation. |
| Visibility or offline permission revoked | Stop future downloads/sync and lock or purge local files on next connection. | Copies already present offline cannot be remotely erased immediately. |
| Device lost or stolen | Revoke enrolled device credentials and sessions online, use full-disk encryption/device management, and assess credential rotation. | No remote wipe while disconnected; app encryption reduces but cannot eliminate local compromise. |
| Account switch/logout | Lock account-partitioned cache; do not reveal old-account work to another account. | Secure deletion is not guaranteed on SSDs; pending work needs an explicit retain/discard policy. |
| Clock rollback or uncertain expiry | Detect where possible and fail closed pending online refresh. | A reboot or privileged tampering can defeat software-only time guarantees. |

## 9. Implementation sequence and separate approval gates

1. **Design closure:** decide the remaining approver-selection, device-enrollment,
   idempotency/change-feed, local key recovery, and pending-work policies listed
   below. No code or schema changes.
2. **Safe environment configuration (separate authorization):** remove working
   copy configuration that points to the protected original database/storage
   and remove design-time fallback to `DocuTrack`. Before any future startup,
   use a separately approved isolated database and storage location.
3. **Database change package (separate implementation/migration approval):**
   add the two effective policy fields, `DOCUMENT_ACCESS_REQUESTS`, required
   composite document/user keys, constraints and indexes in a new additive
   migration. Leave InitialCreate untouched. Review defaults/backfill and
   migration SQL against an approved isolated environment only.
4. **Backend authorization and request workflow:** implement visibility query
   predicates, task-only approver access, request assignment and atomic
   approve/reject/revoke transactions. Audit every transition. Test
   cross-department isolation, pending/rejected behavior, requester
   self-approval, and concurrent duplicate decisions.
5. **Device and lease foundation:** enroll a device key, issue/validate signed
   72-hour leases, protect keys, lock on expiry/rollback, and test account
   switching/logout/key loss. Do not permit offline copies of existing server
   documents at this stage.
6. **SQLite cache and metadata/draft offline support:** select approved provider
   and encryption/license approach; implement account-isolated cache, durable
   outbox, lease-gated metadata and drafts, and expiry behavior and visible
   status. Encrypted local attachments may be staged only as part of an
   account-isolated offline draft under the controls in Sections 5 and 6.
7. **Offline files and sync:** only after sensitivity classification is
   approved, consider caching explicitly permitted existing server documents;
   implement idempotency, incremental checkpoints, resumable transfer,
   authorization refresh, retry, conflicts and multi-workstation behavior.
8. **Operational/security readiness:** test device loss/revocation, clock
   rollback, interrupted writes/uploads, duplicate retries, expired
   authentication, conflicting edits, restart recovery, key recovery and
   authorized file access. Production readiness requires separate review and
   is not implied by this design.

Each database, package/provider, key-management, and runtime implementation
step requires separate implementation authorization. This document approves
architecture only.

## 10. Remaining owner decisions and safe defaults

1. **Approver selection for access requests:** the policy requires an eligible
   active same-department Approver, but does not define how to choose among
   multiple candidates or whether existing routing rules govern these
   requests. Safe default: use an explicitly configured eligible assignment;
   reject request creation if selection is ambiguous or none is eligible.
2. **Device enrollment/revocation registry:** the approved model has no device
   registry, and no second new table is approved here. Decide whether an
   existing enterprise device/identity service will provide registration and
   revocation. Until then, do not issue production offline leases.
3. **Sensitive-document classification:** no classification field or policy
   exists in the inspected model. Decide its source and authorized editor.
   Safe default: no file contents cached offline until classification is
   defined.
4. **Server idempotency and incremental change feed:** the current schema has
   no identified durable operation-receipt or change-feed mechanism. Decide
   whether an existing infrastructure service can supply these guarantees or
   authorize the required additive persistence. Until then, do not synchronize
   mutating operations.
5. **SQLite encryption/provider and key recovery:** select after EF Core 9
   compatibility, license, Windows deployment, recovery, and support review.
   Safe default: no production local cache containing document data until the
   encrypted provider/key lifecycle is approved.
6. **Pending queue on logout/account switch:** decide how to handle
   unsynchronized work owned by the prior user. Safe default: lock and retain
   it encrypted for that same user, and require explicit confirmation before
   discarding.

The 72-hour lease, three visibility scopes, no individual sharing in v1,
single added access-request table, default-deny offline files, no sensitive
offline files, approval/revocation semantics, and existing approval workflow
preservation are owner-approved decisions and are not listed as unresolved.

## 11. Source facts and scope

The working copy's `Document` entity/configuration currently has no visibility,
offline permission, or sensitivity fields. The WPF project currently has no
SQLite, HTTP client, lease, or offline implementation. Existing approval
requests/actions are tied to the document-version approval workflow and are
not repurposed by this design.

At the time this architecture record was first prepared, the working copy's
`appsettings.Development.json` contained a connection string targeting
`localhost;Database=DocuTrack` and a storage-root string under
`D:\\Codes\\C#\\DocuTrack\\Storage`. The subsequent authorized Development
Environment Safety remediation removed that connection target and replaced
the configured storage root with
`D:\\Codes\\C#\\DocuTrack_DevelopmentStorage`. Current runtime and design-time
database target validation permits only `localhost` and
`DocuTrack_Development`; the design-time factory has no fallback. These
safeguards do not provision either target or guarantee that the approved
database or storage directory exists.

Storage configuration validation rejects known reparse points and fails when
path inspection reports an error. A missing approved storage leaf is accepted
only after the drive root and every parent segment are confirmed present; a
missing drive/root or ancestor is rejected. This is a startup-time path check,
not an atomic filesystem boundary: a path can change after validation. A future
storage implementation must use appropriately restricted ACLs and handle-based
operations that do not follow reparse points. The approved path is selected,
but no storage directory has been provisioned.

Development Super Admin bootstrap validates the actual configured runtime
connection string through the registered target validator before any database
store access. Missing credentials remain a no-op, and invalid targets cannot
create or reset an account.

## 12. Read-only confirmation

This architecture record was prepared for the authorized working copy only.
No source, project, configuration, database, migration, package, account, or
storage content was changed. No SQL Server connection, application startup,
build, test, or migration command was run. The protected original workspace
and its storage contents were not accessed. No implementation was started.
