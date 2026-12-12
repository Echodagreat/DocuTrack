# DocuTrack Final Technical Specification — Version 1.4

**Status:** `CONDITIONALLY READY — OWNER DECISIONS REQUIRED`

**Implementation authorization:** `NO IMPLEMENTATION AUTHORIZED`

**Scope:** Read-only technical specification for owner review.

## 1. Document Control and Status

- Version: 1.4
- Status: proposed final technical specification
- Working copy: `D:\Codes\C#\DocuTrack_Milestone5_WorkingCopy`
- Protected original: `D:\Codes\C#\DocuTrack`
- SQL Server: central authoritative database
- Application platform: WPF desktop and ASP.NET Core Web API
- Runtime: .NET 9 / EF Core 9
- Branches: not a database concept
- Existing database and source implementation: protected

This document supersedes earlier descriptive reports for technical consistency purposes. It does not authorize implementation, migration creation, database deployment, or changes to the protected original.

## 2. Executive Technical Verdict

The baseline 12-table database design is technically identifiable from the existing migration and entity/configuration source. The implementation has partial authentication, but approval cycles, document access requests, department membership history, department transfers, device registration, and synchronization receipts are not present in the inspected source.

The specification is suitable for owner review but is not implementation-ready until the owner decides the Department-membership model and the unresolved access-request and synchronization policies.

### Blocking decisions

1. `USERS.department_id` must remain the existing Option A current-department field or be replaced only through an explicitly approved historical-membership design.
2. `USER_DEPARTMENT_MEMBERSHIPS` and `DEPARTMENT_TRANSFERS` are proposed, not approved.
3. The access-request approver resolver is proposed, not approved.
4. Access-request cancellation actors and permissions require owner approval.
5. `USER_DEVICES` and `SYNC_OPERATION_RECEIPTS` are proposed additions.
6. The migration must not fabricate memberships, approval cycles, or historical routing decisions.

### Verified technical defects in earlier reviews

- `USERS.department_id` is nullable, so `(user_id, department_id)` must not be configured as an EF Core alternate key.
- Approval-cycle and approval-request composite key ordering must match exactly.
- Approval-actions require a candidate key on `(request_id, cycle_id)` before a composite foreign key can reference it.
- Historical role grants must not use a unique key that prevents the same role from appearing on later memberships.
- Filtered unique indexes do not prove exactly-one membership or prevent all temporal overlaps.
- A nullable composite foreign key does not prove Department ownership.
- `OfflineRestricted` is not an approved visibility value.
- Candidate-evaluation tables are not required; evaluations belong in an immutable approval-cycle snapshot.

## 3. Scope and Non-Negotiable Requirements

- Windows desktop application using WPF.
- ASP.NET Core Web API controller architecture.
- Desktop clients communicate over HTTPS.
- SQL Server is the authoritative central database.
- Desktop clients never contain SQL Server credentials or direct SQL access.
- Exactly five roles:
  - Super Admin
  - Department Admin
  - Department User
  - Approver
  - Records Manager
- The database never contains a `BRANCHES` table.
- Department-scoped operations are isolated by server-derived Department and membership context.
- NULL does not grant authorization.
- `OfflineRestricted` is not valid.
- Valid document visibility values are `Private`, `Department`, and `ManagersOnly`.
- `offline_allowed` is a separate `bit` permission with default `false`.
- Offline functionality is required for the final product.
- SQLite implementation remains deferred.
- The protected original project and database are not to be modified.

## 4. Owner-Approved Decisions

The following are established:

- The original 12-table baseline.
- Five seeded roles.
- Document approval modes PrimaryBackup, ParallelAny, ParallelAll, and Sequential.
- One active approval cycle per document.
- A new GUID on each submission/resubmission.
- Preservation of rejected and withdrawn cycles.
- No automatic reassignment to Backup after submission.
- No Sequential stage skipping.
- `APPROVAL_CYCLES` as an approved design direction.
- `DOCUMENT_ACCESS_REQUESTS` as an approved design direction.
- Document visibility fields and offline permission as approved design directions.
- Online-only access-policy changes.
- Maximum 72-hour signed offline lease.
- Offline approval, rejection, archive, routing, role administration, and access-policy changes prohibited.

## 5. Proposed Designs Requiring Approval

The following are not approved:

- `USER_DEPARTMENT_MEMBERSHIPS`.
- `DEPARTMENT_TRANSFERS`.
- `USER_DEVICES`.
- `SYNC_OPERATION_RECEIPTS`.
- Department transfer authorization and cancellation semantics.
- Access-request approver resolver.
- Access-request cancellation actors.
- Offline synchronization device registry.

No proposed table or column is to be described as present in the database until approved and implemented.

## 6. Original 12-Table Baseline

The inspected migration `20261202040656_InitialCreate.cs` creates:

1. `DEPARTMENTS`
2. `ROLES`
3. `USERS`
4. `ACTIVITY_LOGS`
5. `CATEGORIES`
6. `USER_ROLE_ASSIGNMENTS`
7. `APPROVAL_ROUTING_RULES`
8. `DOCUMENTS`
9. `DOCUMENT_VERSIONS`
10. `APPROVAL_REQUESTS`
11. `ARCHIVE_RECORDS`
12. `APPROVAL_ACTIONS`

The migration also seeds exactly five roles.

## 7. Complete Table Inventory

| Table | Classification | Status |
|---|---|---|
| `DEPARTMENTS` | Original baseline | Existing migration |
| `USERS` | Original baseline | Existing model; EF alternate-key defect |
| `ROLES` | Original baseline | Existing migration |
| `USER_ROLE_ASSIGNMENTS` | Original baseline | Needs revocation/history correction |
| `CATEGORIES` | Original baseline | Existing migration |
| `APPROVAL_ROUTING_RULES` | Original baseline | Needs explicit ordering/history correction |
| `DOCUMENTS` | Original baseline | Visibility/offline columns proposed |
| `DOCUMENT_VERSIONS` | Original baseline | Preserve |
| `APPROVAL_REQUESTS` | Original baseline | Cycle and snapshot relationships proposed |
| `APPROVAL_ACTIONS` | Original baseline | Cycle and actor classification proposed |
| `ARCHIVE_RECORDS` | Original baseline | Actor relationship proposed |
| `ACTIVITY_LOGS` | Original baseline | Actor attribution proposed |
| `APPROVAL_CYCLES` | Approved design addition | Physical design pending |
| `DOCUMENT_ACCESS_REQUESTS` | Approved design addition | Physical design/policy pending |
| `USER_DEPARTMENT_MEMBERSHIPS` | Proposed addition | Owner approval required |
| `DEPARTMENT_TRANSFERS` | Proposed addition | Owner approval required |
| `USER_DEVICES` | Proposed addition | Owner approval required |
| `SYNC_OPERATION_RECEIPTS` | Proposed addition | Owner approval required |

No additional table is proposed in this specification.

## 8. Department Model Comparison and Unresolved Selection

### Option A — Approved baseline

Preserve:

```text
USERS.department_id
```

Rules:

- System account: `department_id IS NULL`.
- Department account: `department_id` is a positive Department ID.
- Department role assignments must match `USERS.department_id`.
- Routing-rule approvers must match the rule Department.
- A department transfer changes the current Department field only in an explicitly authorized operation.
- Historical documents and approval actions must retain Department context separately.

Advantages:

- Compatible with the existing 12-table migration.
- Smaller implementation surface.
- Simpler current authorization.
- No membership-table foreign-key complexity.

Disadvantages:

- Transfer history cannot be represented as stable membership periods.
- Existing documents/approvals need immutable Department snapshots or they can lose original context.
- Role assignments require separate revocation/history to avoid silently carrying permissions.
- Reactivation and transfer behavior require explicit application procedures.

### Historical-membership alternative

**PROPOSED — OWNER APPROVAL REQUIRED**

Represent Department relationship through `USER_DEPARTMENT_MEMBERSHIPS`:

- Permanent stable `membership_id`.
- Required user and Department.
- `valid_from`.
- Nullable `valid_to`.
- One open membership maximum per user.
- `valid_to` closes the membership one-way.

Advantages:

- Stable historical Department/member attribution.
- Transfer cannot rewrite old documents or approvals.
- Old role grants remain attributable to old membership.
- Historical reporting is more accurate.

Disadvantages:

- Requires schema migration and EF redesign.
- Requires composite keys and procedures.
- Changes authentication, authorization, role assignment, routing, approval, transfer, and migration logic.
- Open-membership and overlap invariants require SQL Server procedures/triggers.

The historical model must not be implemented as a hybrid where `USERS.department_id` remains authoritative and membership is only advisory.

## 9. Complete SQL Server Schema

### 9.1 Existing baseline: `DEPARTMENTS`

```sql
CREATE TABLE dbo.DEPARTMENTS (
    department_id     int           NOT NULL
        CONSTRAINT PK_DEPARTMENTS PRIMARY KEY
        IDENTITY(1,1),
    department_name   nvarchar(70)  NOT NULL,
    description       nvarchar(255) NULL,
    department_status nvarchar(20)  NOT NULL,
    CONSTRAINT CK_DEPARTMENTS_status
        CHECK ([department_status] IN (N'Active', N'Inactive'))
);

CREATE UNIQUE INDEX UQ_DEPARTMENTS_department_name
    ON dbo.DEPARTMENTS(department_name);
```

No Department code is added to the baseline without approval.

### 9.2 Existing baseline: `USERS`

```sql
CREATE TABLE dbo.USERS (
    user_id        int           NOT NULL
        CONSTRAINT PK_USERS PRIMARY KEY
        IDENTITY(1,1),
    department_id  int           NULL,
    account_scope  nvarchar(20)  NOT NULL,
    full_name      nvarchar(70)  NOT NULL,
    email          nvarchar(100) NOT NULL,
    normalized_email nvarchar(320) NULL,
    password_hash  nvarchar(255) NOT NULL,
    account_status nvarchar(20)  NOT NULL,
    created_at     datetime2(7)  NOT NULL
        CONSTRAINT DF_USERS_created_at DEFAULT SYSUTCDATETIME(),
    updated_at     datetime2(7)  NOT NULL
        CONSTRAINT DF_USERS_updated_at DEFAULT SYSUTCDATETIME(),
    rowversion     rowversion    NOT NULL,
    CONSTRAINT CK_USERS_account_status
        CHECK ([account_status] IN
            (N'Active', N'Inactive', N'Locked', N'Offboarded')),
    CONSTRAINT CK_USERS_account_scope
        CHECK ([account_scope] IN (N'System', N'Department')),
    CONSTRAINT CK_USERS_scope_department
        CHECK (
            ([account_scope] = N'System' AND [department_id] IS NULL)
            OR
            ([account_scope] = N'Department' AND [department_id] IS NOT NULL)
        ),
    CONSTRAINT FK_USERS_departments
        FOREIGN KEY (department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UQ_USERS_email
    ON dbo.USERS(normalized_email);

CREATE INDEX IX_USERS_department_status
    ON dbo.USERS(department_id, account_status);
```

`account_scope` and `normalized_email` are proposed corrections. They were not present in `InitialCreate.cs`.

EF must not configure `(user_id, department_id)` as an alternate key. It is nullable and therefore unsuitable.

Under Option A, a Department role assignment should reference a required alternate key `(user_id, department_id)` created only as a valid non-null key by application/database rules, not by EF as a nullable alternate key.

Under the historical-membership model:

- Remove `USERS.department_id` as authoritative.
- Retain `account_scope`.
- Use the open membership to derive current Department.

### 9.3 `ROLES`

```sql
CREATE TABLE dbo.ROLES (
    role_id      int           NOT NULL
        CONSTRAINT PK_ROLES PRIMARY KEY
        IDENTITY(1,1),
    role_name    nvarchar(50)  NOT NULL,
    role_scope   nvarchar(30)  NOT NULL,
    description  nvarchar(255) NULL,
    rowversion   rowversion    NOT NULL,
    CONSTRAINT CK_ROLES_role_scope
        CHECK ([role_scope] IN (N'System', N'Department'))
);

CREATE UNIQUE INDEX UQ_ROLES_role_name
    ON dbo.ROLES(role_name);

CREATE UNIQUE INDEX AK_ROLES_role_scope
    ON dbo.ROLES(role_id, role_scope);
```

Exactly five role rows are seeded; no extra role is introduced.

### 9.4 `USER_ROLE_ASSIGNMENTS`

```sql
CREATE TABLE dbo.USER_ROLE_ASSIGNMENTS (
    assignment_id          int           NOT NULL
        CONSTRAINT PK_USER_ROLE_ASSIGNMENTS PRIMARY KEY
        IDENTITY(1,1),
    user_id                int           NOT NULL,
    role_id                int           NOT NULL,
    role_scope             nvarchar(20)  NOT NULL,
    department_id          int           NULL,
    membership_id          bigint        NULL,
    assigned_by            int           NULL,
    revoked_by             int           NULL,
    assigned_at            datetime2(7)  NOT NULL
        CONSTRAINT DF_URA_assigned_at DEFAULT SYSUTCDATETIME(),
    revoked_at             datetime2(7)  NULL,
    revocation_reason      nvarchar(500) NULL,
    rowversion             rowversion    NOT NULL,
    CONSTRAINT CK_URA_revocation
        CHECK (
            ([revoked_at] IS NULL
             AND [revoked_by] IS NULL
             AND [revocation_reason] IS NULL)
            OR
            ([revoked_at] IS NOT NULL
             AND [revoked_by] IS NOT NULL
             AND [revoked_at] >= [assigned_at])
        ),
    CONSTRAINT CK_URA_scope
        CHECK (
            ([role_scope] = N'System'
             AND [department_id] IS NULL
             AND [membership_id] IS NULL)
            OR
            ([role_scope] = N'Department'
             AND [department_id] IS NOT NULL
             AND (
                 [membership_id] IS NULL
                 OR [membership_id] IS NOT NULL
             ))
        ),
    CONSTRAINT FK_URA_user
        FOREIGN KEY (user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_URA_role
        FOREIGN KEY (role_id, role_scope)
        REFERENCES dbo.ROLES(role_id, role_scope)
        ON DELETE NO ACTION,
    CONSTRAINT FK_URA_department
        FOREIGN KEY (department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_URA_assigned_by
        FOREIGN KEY (assigned_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_URA_revoked_by
        FOREIGN KEY (revoked_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);
```

The last scope check is intentionally incomplete in Option A and must be replaced by a model-specific check:

System:

```sql
[department_id] IS NULL AND [membership_id] IS NULL
```

Option A Department:

```sql
[department_id] IS NOT NULL
AND [membership_id] IS NULL
AND user.department_id = department_id
```

Historical membership model:

```sql
[department_id] IS NOT NULL
AND [membership_id] IS NOT NULL
AND membership.user_id = user_id
AND membership.department_id = department_id
```

Indexes:

```sql
CREATE UNIQUE INDEX UX_URA_system_role
    ON dbo.USER_ROLE_ASSIGNMENTS(user_id, role_id)
    WHERE department_id IS NULL AND revoked_at IS NULL;

CREATE UNIQUE INDEX UX_URA_department_role
    ON dbo.USER_ROLE_ASSIGNMENTS(user_id, role_id, department_id)
    WHERE department_id IS NOT NULL AND revoked_at IS NULL;

CREATE INDEX IX_URA_department_role
    ON dbo.USER_ROLE_ASSIGNMENTS(department_id, role_id);

CREATE INDEX IX_URA_assigned_by
    ON dbo.USER_ROLE_ASSIGNMENTS(assigned_by);
```

In the historical model replace the Department unique index with:

```sql
CREATE UNIQUE INDEX UX_URA_membership_role
    ON dbo.USER_ROLE_ASSIGNMENTS(membership_id, role_id)
    WHERE membership_id IS NOT NULL AND revoked_at IS NULL;
```

Do not reuse old Department assignments after transfer.

### 9.5 `CATEGORIES`

```sql
CREATE TABLE dbo.CATEGORIES (
    category_id    int            NOT NULL
        CONSTRAINT PK_CATEGORIES PRIMARY KEY
        IDENTITY(1,1),
    department_id  int            NOT NULL,
    category_name  nvarchar(70)   NOT NULL,
    description    nvarchar(255)  NULL,
    created_by     int            NOT NULL,
    created_at     datetime2(7)   NOT NULL
        CONSTRAINT DF_CATEGORIES_created_at DEFAULT SYSUTCDATETIME(),
    rowversion     rowversion     NOT NULL,
    CONSTRAINT AK_CATEGORIES_category_department
        UNIQUE (category_id, department_id),
    CONSTRAINT FK_CATEGORIES_departments
        FOREIGN KEY (department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_CATEGORIES_creator
        FOREIGN KEY (created_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UQ_CATEGORIES_dept_name
    ON dbo.CATEGORIES(department_id, category_name);
```

### 9.6 `APPROVAL_ROUTING_RULES`

```sql
CREATE TABLE dbo.APPROVAL_ROUTING_RULES (
    rule_id             int           NOT NULL
        CONSTRAINT PK_APPROVAL_ROUTING_RULES PRIMARY KEY
        IDENTITY(1,1),
    department_id       int           NOT NULL,
    category_id         int           NOT NULL,
    approver_user_id    int           NOT NULL,
    approver_membership_id bigint      NULL,
    created_by          int           NOT NULL,
    creator_membership_id bigint      NULL,
    rule_type           nvarchar(30)  NOT NULL,
    priority            int           NULL,
    sequence_order      int           NULL,
    parallel_group      nvarchar(50)  NULL,
    is_active           bit           NOT NULL
        CONSTRAINT DF_ARR_is_active DEFAULT 1,
    closed_at           datetime2(7)  NULL,
    closed_reason       nvarchar(500) NULL,
    created_at          datetime2(7)  NOT NULL
        CONSTRAINT DF_ARR_created_at DEFAULT SYSUTCDATETIME(),
    rowversion          rowversion    NOT NULL,
    CONSTRAINT CK_ARR_rule_type
        CHECK ([rule_type] IN
            (N'Primary', N'Backup', N'Sequential',
             N'ParallelAny', N'ParallelAll')),
    CONSTRAINT CK_ARR_order
        CHECK (
            ([rule_type] IN (N'Primary', N'Backup')
             AND [priority] IS NOT NULL
             AND [priority] > 0
             AND [sequence_order] IS NULL
             AND [parallel_group] IS NULL)
            OR
            ([rule_type] = N'Sequential'
             AND [sequence_order] IS NOT NULL
             AND [sequence_order] > 0
             AND [priority] IS NULL
             AND [parallel_group] IS NULL)
            OR
            ([rule_type] IN (N'ParallelAny', N'ParallelAll')
             AND [parallel_group] IS NOT NULL
             AND [priority] IS NULL
             AND [sequence_order] IS NULL)
        ),
    CONSTRAINT CK_ARR_lifecycle
        CHECK (
            ([is_active] = 1
             AND [closed_at] IS NULL
             AND [closed_reason] IS NULL)
            OR
            ([is_active] = 0
             AND [closed_at] IS NOT NULL
             AND [closed_reason] IS NOT NULL)
        ),
    CONSTRAINT FK_ARR_department
        FOREIGN KEY (department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_ARR_category_department
        FOREIGN KEY (category_id, department_id)
        REFERENCES dbo.CATEGORIES(category_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_ARR_approver
        FOREIGN KEY (approver_user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_ARR_created_by
        FOREIGN KEY (created_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_ARR_primary_priority
    ON dbo.APPROVAL_ROUTING_RULES(department_id, category_id, rule_type, priority)
    WHERE [is_active] = 1
      AND [rule_type] IN (N'Primary', N'Backup');

CREATE UNIQUE INDEX UX_ARR_sequential_stage
    ON dbo.APPROVAL_ROUTING_RULES(department_id, category_id, sequence_order)
    WHERE [is_active] = 1
      AND [rule_type] = N'Sequential';

CREATE INDEX IX_ARR_parallel_group
    ON dbo.APPROVAL_ROUTING_RULES(department_id, category_id, parallel_group, rule_id)
    WHERE [is_active] = 1;
```

The routing table identifies live configuration. Submission snapshots identify historical routing decisions.

### 9.7 `DOCUMENTS`

```sql
CREATE TABLE dbo.DOCUMENTS (
    document_id       int           NOT NULL
        CONSTRAINT PK_DOCUMENTS PRIMARY KEY
        IDENTITY(1,1),
    department_id     int           NOT NULL,
    category_id       int           NOT NULL,
    created_by        int           NOT NULL,
    title             nvarchar(200) NOT NULL,
    description       nvarchar(500) NULL,
    reference_no      nvarchar(50)  NOT NULL,
    document_date     date          NOT NULL,
    status            nvarchar(30)  NOT NULL,
    visibility_scope  nvarchar(20)  NOT NULL
        CONSTRAINT DF_DOCUMENTS_visibility DEFAULT N'Private',
    offline_allowed   bit           NOT NULL
        CONSTRAINT DF_DOCUMENTS_offline_allowed DEFAULT 0,
    created_at        datetime2(7)  NOT NULL
        CONSTRAINT DF_DOCUMENTS_created_at DEFAULT SYSUTCDATETIME(),
    updated_at        datetime2(7)  NOT NULL
        CONSTRAINT DF_DOCUMENTS_updated_at DEFAULT SYSUTCDATETIME(),
    rowversion        rowversion    NOT NULL,
    CONSTRAINT CK_DOCUMENTS_status
        CHECK ([status] IN
            (N'Draft', N'PendingApproval',
             N'Approved', N'Rejected', N'Archived')),
    CONSTRAINT CK_DOCUMENTS_visibility
        CHECK ([visibility_scope] IN
            (N'Private', N'Department', N'ManagersOnly')),
    CONSTRAINT AK_DOCUMENTS_department
        UNIQUE (document_id, department_id),
    CONSTRAINT AK_DOCUMENTS_category
        UNIQUE (document_id, department_id, category_id)
    ,
    CONSTRAINT FK_DOCUMENTS_department
        FOREIGN KEY (department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DOCUMENTS_category_department
        FOREIGN KEY (category_id, department_id)
        REFERENCES dbo.CATEGORIES(category_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DOCUMENTS_created_by
        FOREIGN KEY (created_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UQ_DOCUMENTS_department_reference
    ON dbo.DOCUMENTS(department_id, reference_no);
```

Visibility and offline permission additions require migration approval and additive migration.

### 9.8 `DOCUMENT_VERSIONS`

```sql
CREATE TABLE dbo.DOCUMENT_VERSIONS (
    version_id         int           NOT NULL
        CONSTRAINT PK_DOCUMENT_VERSIONS PRIMARY KEY
        IDENTITY(1,1),
    document_id        int           NOT NULL,
    department_id      int           NOT NULL,
    uploaded_by        int           NOT NULL,
    version_number     int           NOT NULL,
    file_name          nvarchar(255) NOT NULL,
    file_path          nvarchar(500) NOT NULL,
    change_description nvarchar(500) NULL,
    uploaded_at        datetime2(7)  NOT NULL
        CONSTRAINT DF_DV_uploaded_at DEFAULT SYSUTCDATETIME(),
    rowversion         rowversion    NOT NULL,
    CONSTRAINT CK_DV_version_positive
        CHECK ([version_number] >= 1),
    CONSTRAINT AK_DV_document
        UNIQUE (version_id, document_id, department_id)
    ,
    CONSTRAINT FK_DV_document_department
        FOREIGN KEY (document_id, department_id)
        REFERENCES dbo.DOCUMENTS(document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DV_uploaded_by
        FOREIGN KEY (uploaded_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UQ_DV_document_version
    ON dbo.DOCUMENT_VERSIONS(document_id, version_number);
```

`file_path` is a server storage key, never a desktop local path.

### 9.9 `APPROVAL_CYCLES`

```sql
CREATE TABLE dbo.APPROVAL_CYCLES (
    cycle_id             uniqueidentifier NOT NULL
        CONSTRAINT PK_APPROVAL_CYCLES PRIMARY KEY
        CONSTRAINT DF_APPROVAL_CYCLES_id DEFAULT NEWSEQUENTIALID(),
    document_id          int             NOT NULL,
    version_id           int             NOT NULL,
    department_id        int             NOT NULL,
    submitted_by         int             NOT NULL,
    submitter_membership_id bigint       NULL,
    workflow_mode        nvarchar(30)    NOT NULL,
    status               nvarchar(30)    NOT NULL,
    submission_snapshot  nvarchar(max)   NOT NULL,
    snapshot_version     int             NOT NULL,
    snapshot_hash        varbinary(32)   NOT NULL,
    created_at           datetime2(7)    NOT NULL
        CONSTRAINT DF_APPROVAL_CYCLES_created
        DEFAULT SYSUTCDATETIME(),
    completed_at         datetime2(7)    NULL,
    withdrawn_at         datetime2(7)    NULL,
    withdrawal_reason    nvarchar(500)   NULL,
    rowversion           rowversion      NOT NULL,
    CONSTRAINT AK_APPROVAL_CYCLES_document_version
        UNIQUE (
            cycle_id,
            document_id,
            version_id,
            department_id
        ),
    CONSTRAINT CK_APPROVAL_CYCLES_workflow
        CHECK ([workflow_mode] IN
            (N'PrimaryBackup', N'ParallelAny',
             N'ParallelAll', N'Sequential')),
    CONSTRAINT CK_APPROVAL_CYCLES_snapshot
        CHECK ([snapshot_version] >= 1),
    CONSTRAINT CK_APPROVAL_CYCLES_status
        CHECK (
            ([status] = N'Active'
             AND [completed_at] IS NULL
             AND [withdrawn_at] IS NULL
             AND [withdrawal_reason] IS NULL)
            OR
            ([status] = N'Approved'
             AND [completed_at] IS NOT NULL
             AND [withdrawn_at] IS NULL
             AND [withdrawal_reason] IS NULL)
            OR
            ([status] = N'Rejected'
             AND [completed_at] IS NOT NULL
             AND [withdrawn_at] IS NULL
             AND [withdrawal_reason] IS NULL)
            OR
            ([status] = N'Withdrawn'
             AND [withdrawn_at] IS NOT NULL
             AND [withdrawal_reason] IS NOT NULL
             AND [completed_at] IS NULL)
            OR
            ([status] = N'Cancelled'
             AND [completed_at] IS NOT NULL
             AND [withdrawn_at] IS NULL
             AND [withdrawal_reason] IS NULL)
        ),
    CONSTRAINT FK_APPROVAL_CYCLES_document_department
        FOREIGN KEY (document_id, department_id)
        REFERENCES dbo.DOCUMENTS(document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_APPROVAL_CYCLES_version
        FOREIGN KEY (version_id, document_id, department_id)
        REFERENCES dbo.DOCUMENT_VERSIONS(version_id, document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_APPROVAL_CYCLES_submitter
        FOREIGN KEY (submitted_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_APPROVAL_CYCLES_active_document
    ON dbo.APPROVAL_CYCLES(document_id)
    WHERE [status] = N'Active';
```

Canonical alternate-key and foreign-key order:

```text
(cycle_id, document_id, version_id, department_id)
```

The snapshot JSON contract must include:

- `snapshotVersion`
- Submission UTC timestamp
- Document ID
- Version ID
- Department ID
- Category ID
- Submitter user and membership
- Workflow mode
- Routing configuration values
- Candidate user and membership
- Routing rule ID and type
- Primary/Backup classification
- Eligibility results
- Stage order
- Selection or rejection reason
- Evaluation timestamp

The snapshot is restricted from normal updates and protected with a SHA-256 canonical JSON hash. A SHA-256 value detects accidental or application-level modification but is not a cryptographic signature; protected audit storage or signing is required if independent tamper proof is mandated.

### 9.10 `APPROVAL_REQUESTS`

```sql
CREATE TABLE dbo.APPROVAL_REQUESTS (
    request_id        int             NOT NULL
        CONSTRAINT PK_APPROVAL_REQUESTS PRIMARY KEY
        IDENTITY(1,1),
    cycle_id          uniqueidentifier NOT NULL,
    document_id       int             NOT NULL,
    version_id        int             NOT NULL,
    department_id     int             NOT NULL,
    submitted_by      int             NOT NULL,
    submitted_by_membership_id bigint NULL,
    assigned_approver int            NOT NULL,
    assigned_approver_membership_id bigint NULL,
    routing_rule_id   int             NULL,
    submission_date   datetime2(7)    NOT NULL
        CONSTRAINT DF_ARQ_submission_date DEFAULT SYSUTCDATETIME(),
    approval_status   nvarchar(30)    NOT NULL,
    workflow_mode     nvarchar(30)    NOT NULL,
    sequence_order    int             NULL,
    approved_at       datetime2(7)    NULL,
    rejected_at       datetime2(7)    NULL,
    cancelled_at      datetime2(7)    NULL,
    cancellation_reason nvarchar(500) NULL,
    rowversion        rowversion      NOT NULL,
    CONSTRAINT AK_APPROVAL_REQUESTS_cycle
        UNIQUE (request_id, cycle_id),
    CONSTRAINT FK_APPROVAL_REQUESTS_cycle
        FOREIGN KEY (
            cycle_id,
            document_id,
            version_id,
            department_id
        )
        REFERENCES dbo.APPROVAL_CYCLES(
            cycle_id,
            document_id,
            version_id,
            department_id
        )
        ON DELETE NO ACTION,
    CONSTRAINT CK_APPROVAL_REQUESTS_status
        CHECK (
            ([approval_status] IN (N'Pending', N'Queued')
             AND [approved_at] IS NULL
             AND [rejected_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [cancellation_reason] IS NULL)
            OR
            ([approval_status] = N'Approved'
             AND [approved_at] IS NOT NULL
             AND [rejected_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [cancellation_reason] IS NULL)
            OR
            ([approval_status] = N'Rejected'
             AND [rejected_at] IS NOT NULL
             AND [approved_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [cancellation_reason] IS NULL)
            OR
            ([approval_status] = N'Cancelled'
             AND [cancelled_at] IS NOT NULL
             AND [cancellation_reason] IS NOT NULL
             AND [approved_at] IS NULL
             AND [rejected_at] IS NULL)
        ),
    CONSTRAINT CK_APPROVAL_REQUESTS_workflow
        CHECK (
            ([workflow_mode] = N'Sequential'
             AND [sequence_order] IS NOT NULL
             AND [sequence_order] > 0)
            OR
            ([workflow_mode] IN
             (N'PrimaryBackup', N'ParallelAny', N'ParallelAll')
             AND [sequence_order] IS NULL)
        ),
    CONSTRAINT FK_APPROVAL_REQUESTS_document_department
        FOREIGN KEY (document_id, department_id)
        REFERENCES dbo.DOCUMENTS(document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_APPROVAL_REQUESTS_version
        FOREIGN KEY (version_id, document_id, department_id)
        REFERENCES dbo.DOCUMENT_VERSIONS(version_id, document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_APPROVAL_REQUESTS_submitted_by
        FOREIGN KEY (submitted_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_APPROVAL_REQUESTS_assigned_approver
        FOREIGN KEY (assigned_approver)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_ARQ_sequential_stage
    ON dbo.APPROVAL_REQUESTS(cycle_id, sequence_order)
    WHERE [workflow_mode] = N'Sequential';

CREATE INDEX IX_ARQ_cycle_status
    ON dbo.APPROVAL_REQUESTS(cycle_id, approval_status);

CREATE INDEX IX_ARQ_assigned_status
    ON dbo.APPROVAL_REQUESTS(
        assigned_approver,
        approval_status,
        submission_date);
```

The existing `UX_ARQ_active_doc_approver` index is unsafe for ParallelAny and ParallelAll if it means only one active approver per document. It must be removed or replaced with workflow-specific constraints.

### 9.11 `APPROVAL_ACTIONS`

```sql
CREATE TABLE dbo.APPROVAL_ACTIONS (
    action_id          int             NOT NULL
        CONSTRAINT PK_APPROVAL_ACTIONS PRIMARY KEY
        IDENTITY(1,1),
    cycle_id           uniqueidentifier NOT NULL,
    request_id         int             NOT NULL,
    acted_by           int             NULL,
    actor_type         nvarchar(30)    NOT NULL,
    actor_membership_id bigint          NULL,
    department_id      int             NULL,
    action_type        nvarchar(30)    NOT NULL,
    comments           nvarchar(500)   NULL,
    action_date        datetime2(7)    NOT NULL
        CONSTRAINT DF_AA_action_date DEFAULT SYSUTCDATETIME(),
    rowversion         rowversion      NOT NULL,
    CONSTRAINT AK_APPROVAL_ACTIONS_request_cycle
        UNIQUE (action_id, request_id, cycle_id),
    CONSTRAINT FK_APPROVAL_ACTIONS_request_cycle
        FOREIGN KEY (request_id, cycle_id)
        REFERENCES dbo.APPROVAL_REQUESTS(request_id, cycle_id)
        ON DELETE NO ACTION,
    CONSTRAINT CK_APPROVAL_ACTIONS_action_type
        CHECK ([action_type] IN
            (N'Submitted', N'Approved', N'Rejected',
             N'Cancelled', N'AutoCancelled')),
    CONSTRAINT CK_APPROVAL_ACTIONS_actor
        CHECK (
            ([actor_type] = N'DepartmentHuman'
             AND [acted_by] IS NOT NULL
             AND [actor_membership_id] IS NOT NULL
             AND [department_id] IS NOT NULL)
            OR
            ([actor_type] = N'SystemHuman'
             AND [acted_by] IS NOT NULL
             AND [actor_membership_id] IS NULL
             AND [department_id] IS NULL)
            OR
            ([actor_type] = N'Automated'
             AND [acted_by] IS NULL
             AND [actor_membership_id] IS NULL
             AND [department_id] IS NULL)
            OR
            ([actor_type] = N'UnknownOrUnauthenticated'
             AND [acted_by] IS NULL
             AND [actor_membership_id] IS NULL
             AND [department_id] IS NULL)
        ),
    CONSTRAINT CK_APPROVAL_ACTIONS_auto_cancel
        CHECK (
            ([action_type] <> N'AutoCancelled')
            OR
            ([action_type] = N'AutoCancelled'
             AND [actor_type] = N'Automated')
        ),
    CONSTRAINT FK_APPROVAL_ACTIONS_acted_by
        FOREIGN KEY (acted_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);
```

The foreign key correctly requires `APPROVAL_REQUESTS(request_id, cycle_id)` to be a candidate key.

### 9.12 `ARCHIVE_RECORDS`

```sql
CREATE TABLE dbo.ARCHIVE_RECORDS (
    archive_id       int           NOT NULL
        CONSTRAINT PK_ARCHIVE_RECORDS PRIMARY KEY
        IDENTITY(1,1),
    document_id      int           NOT NULL,
    version_id       int           NOT NULL,
    department_id    int           NOT NULL,
    archived_by      int           NOT NULL,
    archived_by_actor_type nvarchar(30) NOT NULL,
    archived_by_membership_id bigint NULL,
    archive_date     datetime2(7)  NOT NULL
        CONSTRAINT DF_AR_archive_date DEFAULT SYSUTCDATETIME(),
    archive_reason   nvarchar(255) NOT NULL,
    remarks          nvarchar(500) NULL,
    rowversion       rowversion    NOT NULL,
    CONSTRAINT CK_ARCHIVE_RECORDS_actor
        CHECK (
            ([archived_by_actor_type] = N'DepartmentHuman'
             AND [archived_by_membership_id] IS NOT NULL)
            OR
            ([archived_by_actor_type] = N'SystemHuman'
             AND [archived_by_membership_id] IS NULL)
        ),
    CONSTRAINT FK_ARCHIVE_DOCUMENT
        FOREIGN KEY (document_id, department_id)
        REFERENCES dbo.DOCUMENTS(document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_ARCHIVE_VERSION
        FOREIGN KEY (version_id, document_id, department_id)
        REFERENCES dbo.DOCUMENT_VERSIONS(version_id, document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_ARCHIVE_archived_by
        FOREIGN KEY (archived_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);
```

### 9.13 `ACTIVITY_LOGS`

```sql
CREATE TABLE dbo.ACTIVITY_LOGS (
    log_id            int            NOT NULL
        CONSTRAINT PK_ACTIVITY_LOGS PRIMARY KEY
        IDENTITY(1,1),
    user_id           int            NULL,
    actor_type        nvarchar(30)   NOT NULL,
    actor_membership_id bigint        NULL,
    department_id     int            NULL,
    activity_type     nvarchar(100)  NOT NULL,
    activity_details  nvarchar(500)  NULL,
    activity_date     datetime2(7)   NOT NULL
        CONSTRAINT DF_AL_activity_date DEFAULT SYSUTCDATETIME(),
    rowversion        rowversion     NULL,
    CONSTRAINT CK_ACTIVITY_LOGS_actor
        CHECK (
            ([actor_type] = N'DepartmentHuman'
             AND [user_id] IS NOT NULL
             AND [actor_membership_id] IS NOT NULL
             AND [department_id] IS NOT NULL)
            OR
            ([actor_type] = N'SystemHuman'
             AND [user_id] IS NOT NULL
             AND [actor_membership_id] IS NULL
             AND [department_id] IS NULL)
            OR
            ([actor_type] IN
             (N'Automated', N'UnknownOrUnauthenticated')
             AND [user_id] IS NULL
             AND [actor_membership_id] IS NULL
             AND [department_id] IS NULL)
        ),
    CONSTRAINT FK_ACTIVITY_USER
        FOREIGN KEY (user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);
```

### 9.14 `DOCUMENT_ACCESS_REQUESTS`

**Approved design direction; physical design proposed**

```sql
CREATE TABLE dbo.DOCUMENT_ACCESS_REQUESTS (
    access_request_id          uniqueidentifier NOT NULL
        CONSTRAINT PK_DOCUMENT_ACCESS_REQUESTS PRIMARY KEY
        CONSTRAINT DF_DAR_id DEFAULT NEWSEQUENTIALID(),
    document_id                int             NOT NULL,
    department_id              int             NOT NULL,
    requested_by               int             NOT NULL,
    requester_membership_id    bigint          NULL,
    assigned_approver          int             NOT NULL,
    approver_membership_id     bigint          NULL,
    requested_visibility_scope nvarchar(20)    NULL,
    requested_offline_allowed  bit             NULL,
    request_status             nvarchar(30)    NOT NULL,
    requested_at               datetime2(7)    NOT NULL
        CONSTRAINT DF_DAR_requested_at DEFAULT SYSUTCDATETIME(),
    decided_by                 int             NULL,
    decider_membership_id      bigint          NULL,
    decided_at                 datetime2(7)    NULL,
    decision_reason            nvarchar(500)   NULL,
    cancelled_by               int             NULL,
    cancellation_actor_type    nvarchar(30)    NULL,
    cancellation_membership_id bigint          NULL,
    cancelled_at               datetime2(7)    NULL,
    cancellation_reason        nvarchar(500)   NULL,
    row_version                rowversion      NOT NULL,
    CONSTRAINT CK_DAR_requested_change
        CHECK (
            [requested_visibility_scope] IS NOT NULL
            OR [requested_offline_allowed] IS NOT NULL
        ),
    CONSTRAINT CK_DAR_visibility
        CHECK (
            [requested_visibility_scope] IS NULL
            OR [requested_visibility_scope] IN
                (N'Private', N'Department', N'ManagersOnly')
        ),
    CONSTRAINT CK_DAR_status_actor
        CHECK (
            ([request_status] = N'Pending'
             AND [decided_by] IS NULL
             AND [decider_membership_id] IS NULL
             AND [decided_at] IS NULL
             AND [decision_reason] IS NULL
             AND [cancelled_by] IS NULL
             AND [cancellation_actor_type] IS NULL
             AND [cancelled_at] IS NULL)
            OR
            ([request_status] = N'Approved'
             AND [decided_by] IS NOT NULL
             AND [decider_membership_id] IS NOT NULL
             AND [decided_at] IS NOT NULL
             AND [cancelled_by] IS NULL
             AND [cancelled_at] IS NULL)
            OR
            ([request_status] = N'Rejected'
             AND [decided_by] IS NOT NULL
             AND [decider_membership_id] IS NOT NULL
             AND [decided_at] IS NOT NULL
             AND [decision_reason] IS NOT NULL
             AND [cancelled_by] IS NULL
             AND [cancelled_at] IS NULL)
            OR
            ([request_status] = N'Cancelled'
             AND [cancelled_by] IS NOT NULL
             AND [cancelled_at] IS NOT NULL
             AND [cancellation_reason] IS NOT NULL
             AND [cancellation_actor_type] IN
                (N'DepartmentHuman', N'SystemHuman', N'Automated')
             AND [decided_by] IS NULL
             AND [decided_at] IS NULL
             AND [decision_reason] IS NULL)
        ),
    CONSTRAINT CK_DAR_no_self_approval
        CHECK ([requested_by] <> [assigned_approver]),
    CONSTRAINT FK_DAR_document_department
        FOREIGN KEY (document_id, department_id)
        REFERENCES dbo.DOCUMENTS(document_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DAR_requested_by
        FOREIGN KEY (requested_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DAR_assigned_approver
        FOREIGN KEY (assigned_approver)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DAR_decided_by
        FOREIGN KEY (decided_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DAR_cancelled_by
        FOREIGN KEY (cancelled_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_DAR_pending_document
    ON dbo.DOCUMENT_ACCESS_REQUESTS(document_id)
    WHERE [request_status] = N'Pending';

CREATE INDEX IX_DAR_pending_approver
    ON dbo.DOCUMENT_ACCESS_REQUESTS(
        assigned_approver,
        request_status,
        requested_at);
```

The one-pending-request-per-document rule is consistent with the existing offline architecture direction but remains a business decision for owner confirmation.

### 9.15 `USER_DEPARTMENT_MEMBERSHIPS`

**PROPOSED — OWNER APPROVAL REQUIRED**

```sql
CREATE TABLE dbo.USER_DEPARTMENT_MEMBERSHIPS (
    membership_id             bigint        NOT NULL
        CONSTRAINT PK_USER_DEPARTMENT_MEMBERSHIPS PRIMARY KEY
        IDENTITY(1,1),
    user_id                   int           NOT NULL,
    department_id             int           NOT NULL,
    valid_from                datetime2(7)  NOT NULL,
    valid_to                  datetime2(7)  NULL,
    created_by                int           NOT NULL,
    created_by_actor_type     nvarchar(30)  NOT NULL,
    created_by_membership_id  bigint        NULL,
    created_at                datetime2(7)  NOT NULL
        CONSTRAINT DF_UDM_created_at DEFAULT SYSUTCDATETIME(),
    closed_by                 int           NULL,
    closed_by_actor_type      nvarchar(30)  NULL,
    closed_by_membership_id   bigint        NULL,
    closed_at                 datetime2(7)  NULL,
    closure_reason            nvarchar(500) NULL,
    legacy_attribution_status nvarchar(30)  NOT NULL,
    rowversion                rowversion    NOT NULL,
    CONSTRAINT AK_UDM_membership_user
        UNIQUE (membership_id, user_id),
    CONSTRAINT AK_UDM_membership_department
        UNIQUE (membership_id, department_id),
    CONSTRAINT AK_UDM_full
        UNIQUE (membership_id, user_id, department_id),
    CONSTRAINT CK_UDM_interval
        CHECK ([valid_to] IS NULL OR [valid_to] > [valid_from]),
    CONSTRAINT CK_UDM_closed_state
        CHECK (
            ([valid_to] IS NULL
             AND [closed_by] IS NULL
             AND [closed_by_actor_type] IS NULL
             AND [closed_by_membership_id] IS NULL
             AND [closed_at] IS NULL
             AND [closure_reason] IS NULL)
            OR
            ([valid_to] IS NOT NULL
             AND [closed_by] IS NOT NULL
             AND [closed_by_actor_type] IN
                (N'DepartmentHuman', N'SystemHuman')
             AND [closed_at] IS NOT NULL
             AND [closure_reason] IS NOT NULL)
        ),
    CONSTRAINT CK_UDM_creator
        CHECK (
            ([created_by_actor_type] = N'DepartmentHuman'
             AND [created_by_membership_id] IS NOT NULL)
            OR
            ([created_by_actor_type] = N'SystemHuman'
             AND [created_by_membership_id] IS NULL)
        ),
    CONSTRAINT CK_UDM_legacy_status
        CHECK ([legacy_attribution_status] IN
            (N'Mapped', N'CutoverBaseline', N'UnmappedLegacy')),
    CONSTRAINT FK_UDM_user
        FOREIGN KEY (user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_UDM_department
        FOREIGN KEY (department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_UDM_created_by
        FOREIGN KEY (created_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_UDM_closed_by
        FOREIGN KEY (closed_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_UDM_open_membership
    ON dbo.USER_DEPARTMENT_MEMBERSHIPS(user_id)
    WHERE valid_to IS NULL;

CREATE INDEX IX_UDM_user_interval
    ON dbo.USER_DEPARTMENT_MEMBERSHIPS(user_id, valid_from, valid_to);

CREATE INDEX IX_UDM_department_interval
    ON dbo.USER_DEPARTMENT_MEMBERSHIPS(department_id, valid_from, valid_to);
```

The filtered index prevents two open memberships but does not prove exact-one-active membership or prevent overlapping closed intervals.

### 9.16 `DEPARTMENT_TRANSFERS`

**PROPOSED — OWNER APPROVAL REQUIRED**

```sql
CREATE TABLE dbo.DEPARTMENT_TRANSFERS (
    transfer_id               bigint         NOT NULL
        CONSTRAINT PK_DEPARTMENT_TRANSFERS PRIMARY KEY
        IDENTITY(1,1),
    target_user_id            int            NOT NULL,
    source_membership_id      bigint         NOT NULL,
    source_department_id      int            NOT NULL,
    destination_department_id int            NOT NULL,
    resulting_membership_id   bigint         NULL,
    requester_user_id         int            NOT NULL,
    requester_membership_id   bigint         NULL,
    authorizer_user_id        int            NULL,
    reason                    nvarchar(1000) NOT NULL,
    status                    nvarchar(30)   NOT NULL,
    requested_at              datetime2(7)   NOT NULL,
    authorized_at             datetime2(7)   NULL,
    effective_at              datetime2(7)   NULL,
    completed_at              datetime2(7)   NULL,
    rejected_at               datetime2(7)   NULL,
    rejection_reason          nvarchar(500)  NULL,
    cancelled_at              datetime2(7)   NULL,
    cancelled_by              int            NULL,
    cancellation_actor_type   nvarchar(30)   NULL,
    cancellation_membership_id bigint         NULL,
    cancellation_reason       nvarchar(500)  NULL,
    rowversion                rowversion     NOT NULL,
    CONSTRAINT CK_DPT_departments
        CHECK ([source_department_id] <> [destination_department_id]),
    CONSTRAINT CK_DPT_status
        CHECK (
            ([status] = N'Requested'
             AND [authorizer_user_id] IS NULL
             AND [authorized_at] IS NULL
             AND [effective_at] IS NULL
             AND [completed_at] IS NULL
             AND [rejected_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [resulting_membership_id] IS NULL)
            OR
            ([status] = N'Authorized'
             AND [authorizer_user_id] IS NOT NULL
             AND [authorized_at] IS NOT NULL
             AND [effective_at] IS NULL
             AND [completed_at] IS NULL
             AND [rejected_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [resulting_membership_id] IS NULL)
            OR
            ([status] = N'Rejected'
             AND [authorizer_user_id] IS NOT NULL
             AND [rejected_at] IS NOT NULL
             AND [rejection_reason] IS NOT NULL
             AND [effective_at] IS NULL
             AND [completed_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [resulting_membership_id] IS NULL)
            OR
            ([status] = N'Cancelled'
             AND [cancelled_at] IS NOT NULL
             AND [cancelled_by] IS NOT NULL
             AND [cancellation_actor_type] IN
                (N'DepartmentHuman', N'SystemHuman', N'Automated')
             AND [cancellation_reason] IS NOT NULL
             AND [effective_at] IS NULL
             AND [completed_at] IS NULL
             AND [rejected_at] IS NULL
             AND [resulting_membership_id] IS NULL)
            OR
            ([status] = N'Completed'
             AND [authorizer_user_id] IS NOT NULL
             AND [authorized_at] IS NOT NULL
             AND [effective_at] IS NOT NULL
             AND [completed_at] IS NOT NULL
             AND [rejected_at] IS NULL
             AND [cancelled_at] IS NULL
             AND [resulting_membership_id] IS NOT NULL)
        ),
    CONSTRAINT CK_DPT_timestamps
        CHECK (
            ([authorized_at] IS NULL
             OR [authorized_at] >= [requested_at])
            AND ([effective_at] IS NULL
             OR [effective_at] >= [authorized_at])
            AND ([completed_at] IS NULL
             OR [completed_at] >= [effective_at])
            AND ([rejected_at] IS NULL
             OR [rejected_at] >= [requested_at])
            AND ([cancelled_at] IS NULL
             OR [cancelled_at] >= [requested_at])
        ),
    CONSTRAINT FK_DPT_target_user
        FOREIGN KEY (target_user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_source_membership
        FOREIGN KEY (source_membership_id, target_user_id, source_department_id)
        REFERENCES dbo.USER_DEPARTMENT_MEMBERSHIPS(
            membership_id, user_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_result_membership
        FOREIGN KEY (resulting_membership_id, target_user_id, destination_department_id)
        REFERENCES dbo.USER_DEPARTMENT_MEMBERSHIPS(
            membership_id, user_id, department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_requester
        FOREIGN KEY (requester_user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_authorizer
        FOREIGN KEY (authorizer_user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_source_department
        FOREIGN KEY (source_department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_destination_department
        FOREIGN KEY (destination_department_id)
        REFERENCES dbo.DEPARTMENTS(department_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_DPT_cancelled_by
        FOREIGN KEY (cancelled_by)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_DPT_open_request
    ON dbo.DEPARTMENT_TRANSFERS(target_user_id)
    WHERE [status] IN (N'Requested', N'Authorized');
```

### 9.17 `USER_DEVICES`

**PROPOSED — OWNER APPROVAL REQUIRED**

```sql
CREATE TABLE dbo.USER_DEVICES (
    device_id             uniqueidentifier NOT NULL
        CONSTRAINT PK_USER_DEVICES PRIMARY KEY,
    user_id               int              NOT NULL,
    public_key_thumbprint nvarchar(128)    NOT NULL,
    device_name           nvarchar(200)    NULL,
    status                nvarchar(30)     NOT NULL,
    registered_at         datetime2(7)     NOT NULL,
    revoked_at            datetime2(7)     NULL,
    revocation_reason     nvarchar(500)    NULL,
    last_seen_at          datetime2(7)     NULL,
    rowversion            rowversion       NOT NULL,
    CONSTRAINT CK_USER_DEVICES_status
        CHECK ([status] IN (N'Active', N'Revoked', N'Retired')),
    CONSTRAINT CK_USER_DEVICES_revocation
        CHECK (
            ([status] <> N'Revoked'
             AND [revoked_at] IS NULL
             AND [revocation_reason] IS NULL)
            OR
            ([status] = N'Revoked'
             AND [revoked_at] IS NOT NULL
             AND [revocation_reason] IS NOT NULL)
        ),
    CONSTRAINT AK_USER_DEVICES_user_device
        UNIQUE (device_id, user_id),
    CONSTRAINT FK_USER_DEVICES_user
        FOREIGN KEY (user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_USER_DEVICES_public_key
    ON dbo.USER_DEVICES(public_key_thumbprint);

CREATE INDEX IX_USER_DEVICES_user_status
    ON dbo.USER_DEVICES(user_id, status);
```

### 9.18 `SYNC_OPERATION_RECEIPTS`

**PROPOSED — OWNER APPROVAL REQUIRED**

```sql
CREATE TABLE dbo.SYNC_OPERATION_RECEIPTS (
    receipt_id          bigint             NOT NULL
        CONSTRAINT PK_SYNC_OPERATION_RECEIPTS PRIMARY KEY
        IDENTITY(1,1),
    operation_id        uniqueidentifier   NOT NULL,
    user_id             int                NOT NULL,
    device_id           uniqueidentifier   NOT NULL,
    operation_type      nvarchar(100)      NOT NULL,
    payload_hash        varbinary(32)      NOT NULL,
    base_server_version bigint             NULL,
    dependencies_json   nvarchar(max)      NULL,
    accepted_at         datetime2(7)       NOT NULL,
    outcome_status      nvarchar(30)       NOT NULL,
    outcome_payload     nvarchar(max)      NULL,
    rowversion          rowversion         NOT NULL,
    CONSTRAINT CK_SYNC_RECEIPTS_status
        CHECK ([outcome_status] IN
            (N'Synchronized', N'Conflict',
             N'Rejected', N'NeedsReauth')),
    CONSTRAINT FK_SYNC_RECEIPTS_user
        FOREIGN KEY (user_id)
        REFERENCES dbo.USERS(user_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_SYNC_RECEIPTS_device
        FOREIGN KEY (device_id)
        REFERENCES dbo.USER_DEVICES(device_id)
        ON DELETE NO ACTION,
    CONSTRAINT FK_SYNC_RECEIPTS_user_device
        FOREIGN KEY (device_id, user_id)
        REFERENCES dbo.USER_DEVICES(device_id, user_id)
        ON DELETE NO ACTION
);

CREATE UNIQUE INDEX UX_SYNC_RECEIPTS_operation_user_device
    ON dbo.SYNC_OPERATION_RECEIPTS(operation_id, user_id, device_id);

CREATE INDEX IX_SYNC_RECEIPTS_user_status
    ON dbo.SYNC_OPERATION_RECEIPTS(user_id, outcome_status);

CREATE INDEX IX_SYNC_RECEIPTS_device_accepted
    ON dbo.SYNC_OPERATION_RECEIPTS(device_id, accepted_at DESC);
```

The receipt must establish that `device_id` belongs to `user_id` in application transaction logic and through a composite/unique user-device key if future SQL DDL requires it.

## 10. Complete Primary and Alternate Key Register

| Table | Primary key | Required alternate/candidate keys |
|---|---|---|
| `DEPARTMENTS` | `department_id` | `department_name` |
| `USERS` | `user_id` | `(user_id,department_id)` only Option A after required Department scope correction; historical model uses `(user_id,account_scope)` |
| `ROLES` | `role_id` | `role_name`; `(role_id,role_scope)` |
| `USER_ROLE_ASSIGNMENTS` | `assignment_id` | Historical membership/role active uniqueness |
| `CATEGORIES` | `category_id` | `(category_id,department_id)` |
| `APPROVAL_ROUTING_RULES` | `rule_id` | `(department_id,category_id,rule_type,priority)` or mode-specific keys |
| `DOCUMENTS` | `document_id` | `(document_id,department_id)`; `(document_id,department_id,category_id)` |
| `DOCUMENT_VERSIONS` | `version_id` | `(version_id,document_id,department_id)`; `(document_id,version_number)` |
| `APPROVAL_CYCLES` | `cycle_id` | `(cycle_id,document_id,version_id,department_id)` |
| `APPROVAL_REQUESTS` | `request_id` | `(request_id,cycle_id)` |
| `APPROVAL_ACTIONS` | `action_id` | `(action_id,request_id,cycle_id)` |
| `ARCHIVE_RECORDS` | `archive_id` | `(document_id,version_id)` through composite historical mapping |
| `ACTIVITY_LOGS` | `log_id` | None |
| `DOCUMENT_ACCESS_REQUESTS` | `access_request_id` | `(access_request_id,document_id,department_id)` |
| `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id` | `(membership_id,user_id)`; `(membership_id,department_id)`; `(membership_id,user_id,department_id)` |
| `DEPARTMENT_TRANSFERS` | `transfer_id` | Source/result membership candidate keys |
| `USER_DEVICES` | `device_id` | Public-key thumbprint |
| `SYNC_OPERATION_RECEIPTS` | `receipt_id` | `(operation_id,user_id,device_id)` |

## 11. Complete Foreign-Key Matrix

| Child | Dependent columns | Parent | Principal columns | Required/nullable | Delete/update |
|---|---|---|---|---|---|
| `USERS` | `department_id` | `DEPARTMENTS` | `department_id` | Option A nullable; System null | NO ACTION |
| `USER_ROLE_ASSIGNMENTS` | `user_id` | `USERS` | `user_id` | Required | NO ACTION |
| `USER_ROLE_ASSIGNMENTS` | `role_id` | `ROLES` | `role_id` | Required | NO ACTION |
| `USER_ROLE_ASSIGNMENTS` | `department_id` | `DEPARTMENTS` | `department_id` | Department only; proposed historical null rules | NO ACTION |
| `USER_ROLE_ASSIGNMENTS` | `assigned_by,revoked_by` | `USERS` | `user_id` | Optional actor | NO ACTION |
| `USER_ROLE_ASSIGNMENTS` | `membership_id,user_id,department_id` | `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id,user_id,department_id` | Historical model only | NO ACTION |
| `CATEGORIES` | `department_id` | `DEPARTMENTS` | `department_id` | Required | NO ACTION |
| `CATEGORIES` | `created_by` | `USERS` | `user_id` | Required | NO ACTION |
| `APPROVAL_ROUTING_RULES` | `department_id` | `DEPARTMENTS` | `department_id` | Required | NO ACTION |
| `APPROVAL_ROUTING_RULES` | `category_id,department_id` | `CATEGORIES` | `category_id,department_id` | Required | NO ACTION |
| `APPROVAL_ROUTING_RULES` | `approver_user_id` | `USERS` | `user_id` | Required | NO ACTION |
| `APPROVAL_ROUTING_RULES` | `approver_membership_id,approver_user_id,department_id` | `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id,user_id,department_id` | Historical model | NO ACTION |
| `DOCUMENTS` | `department_id` | `DEPARTMENTS` | `department_id` | Required | NO ACTION |
| `DOCUMENTS` | `category_id,department_id` | `CATEGORIES` | `category_id,department_id` | Required | NO ACTION |
| `DOCUMENTS` | `created_by` | `USERS` | `user_id` | Required | NO ACTION |
| `DOCUMENT_VERSIONS` | `document_id,department_id` | `DOCUMENTS` | `document_id,department_id` | Required | NO ACTION |
| `DOCUMENT_VERSIONS` | `uploaded_by` | `USERS` | `user_id` | Required | NO ACTION |
| `APPROVAL_CYCLES` | `document_id,department_id` | `DOCUMENTS` | `document_id,department_id` | Required | NO ACTION |
| `APPROVAL_CYCLES` | `version_id,document_id,department_id` | `DOCUMENT_VERSIONS` | `version_id,document_id,department_id` | Required | NO ACTION |
| `APPROVAL_CYCLES` | `submitted_by` | `USERS` | `user_id` | Required | NO ACTION |
| `APPROVAL_REQUESTS` | `cycle_id,document_id,version_id,department_id` | `APPROVAL_CYCLES` | `cycle_id,document_id,version_id,department_id` | Required | NO ACTION |
| `APPROVAL_REQUESTS` | `document_id,department_id` | `DOCUMENTS` | `document_id,department_id` | Required | NO ACTION |
| `APPROVAL_REQUESTS` | `version_id,document_id,department_id` | `DOCUMENT_VERSIONS` | `version_id,document_id,department_id` | Required | NO ACTION |
| `APPROVAL_REQUESTS` | `submitted_by` | `USERS` | `user_id` | Required | NO ACTION |
| `APPROVAL_REQUESTS` | `assigned_approver` | `USERS` | `user_id` | Required | NO ACTION |
| `APPROVAL_ACTIONS` | `request_id,cycle_id` | `APPROVAL_REQUESTS` | `request_id,cycle_id` | Required | NO ACTION |
| `APPROVAL_ACTIONS` | `acted_by` | `USERS` | `user_id` | Null allowed for automated/unknown only | NO ACTION |
| `ARCHIVE_RECORDS` | `document_id,department_id` | `DOCUMENTS` | `document_id,department_id` | Required | NO ACTION |
| `ARCHIVE_RECORDS` | `version_id,document_id,department_id` | `DOCUMENT_VERSIONS` | `version_id,document_id,department_id` | Required | NO ACTION |
| `ARCHIVE_RECORDS` | `archived_by` | `USERS` | `user_id` | Required human/system operation | NO ACTION |
| `ACTIVITY_LOGS` | `user_id` | `USERS` | `user_id` | Optional; null permitted only automated/unknown | NO ACTION |
| `DOCUMENT_ACCESS_REQUESTS` | `document_id,department_id` | `DOCUMENTS` | `document_id,department_id` | Required | NO ACTION |
| `DOCUMENT_ACCESS_REQUESTS` | `requested_by,department_id` | `USERS` | `user_id,department_id` | Option A | NO ACTION |
| `DOCUMENT_ACCESS_REQUESTS` | `assigned_approver,department_id` | `USERS` | `user_id,department_id` | Option A | NO ACTION |
| `DOCUMENT_ACCESS_REQUESTS` | `requester_membership_id,requested_by,department_id` | `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id,user_id,department_id` | Historical model | NO ACTION |
| `DOCUMENT_ACCESS_REQUESTS` | `approver_membership_id,assigned_approver,department_id` | `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id,user_id,department_id` | Historical model | NO ACTION |
| `USER_DEPARTMENT_MEMBERSHIPS` | `user_id` | `USERS` | `user_id` | Required, proposed | NO ACTION |
| `USER_DEPARTMENT_MEMBERSHIPS` | `department_id` | `DEPARTMENTS` | `department_id` | Required, proposed | NO ACTION |
| `DEPARTMENT_TRANSFERS` | `target_user_id` | `USERS` | `user_id` | Required, proposed | NO ACTION |
| `DEPARTMENT_TRANSFERS` | `source_membership_id,target_user_id,source_department_id` | `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id,user_id,department_id` | Required, proposed | NO ACTION |
| `DEPARTMENT_TRANSFERS` | `resulting_membership_id,target_user_id,destination_department_id` | `USER_DEPARTMENT_MEMBERSHIPS` | `membership_id,user_id,department_id` | Completed only, proposed | NO ACTION |
| `DEPARTMENT_TRANSFERS` | `requester_user_id` | `USERS` | `user_id` | Required, proposed | NO ACTION |
| `DEPARTMENT_TRANSFERS` | `authorizer_user_id` | `USERS` | `user_id` | Required on authorization, proposed | NO ACTION |
| `USER_DEVICES` | `user_id` | `USERS` | `user_id` | Required, proposed | NO ACTION |
| `SYNC_OPERATION_RECEIPTS` | `user_id` | `USERS` | `user_id` | Required, proposed | NO ACTION |
| `SYNC_OPERATION_RECEIPTS` | `device_id` | `USER_DEVICES` | `device_id` | Required, proposed | NO ACTION |

All composite FK column orders in the DDL and matrix match positionally.

## 12. Actor and Membership Attribution Matrix

| Record | Actor type | User identity | Department | Membership | Enforcement |
|---|---|---|---|---|---|
| Category creator | Department or system | Required | Department for Department actor | Required historical membership; system null | FK + transaction |
| Routing creator | Department or system | Required | Department for Department actor | Historical membership optional/required by model | FK + transaction |
| Routing approver | Department human | Required | Rule Department | Historical membership in proposed model | Composite FK |
| Document creator | Department or system | Required | Document Department | Historical membership; system null | Composite FK/application |
| Document uploader | Department or system | Required | Document Department | Historical membership; system null | Composite FK/application |
| Approval cycle submitter | Department or system | Required | Cycle Department | Historical membership; system null | Composite FK/application |
| Approval request submitter | Department or system | Required | Request Department | Historical membership; system null | Composite FK/application |
| Approval assigned approver | Department human | Required | Request Department | Historical membership required | Composite FK/application |
| Approval action | Human/system/automated/unknown | Conditional | Department for Department human | Historical membership; automated null | CHECK + composite FK/application |
| Archive actor | Department or system | Required | Document Department | Historical membership; system null | CHECK + transaction |
| Activity actor | All categories | Conditional | Department for Department human | Conditional | CHECK + transaction |
| Access requester | Department human | Required | Document Department | Option A Department or historical membership | Composite FK/application |
| Access approver/decider | Department human | Required | Document Department | Option A Department or historical membership | Composite FK/application |
| Access canceller | Human/system/automated | Conditional | Department human Department only | Historical membership if approved | CHECK + application policy |
| Transfer requester | Department/System according to policy | Required | Source/current department for Department actor | Historical membership | Composite FK/application |
| Transfer authorizer | System human | Required | No Department membership | Null | Live role transaction |
| Transfer canceller | Department/System/automated as approved | Conditional | Conditional | Historical membership for Department actor | CHECK + transaction |
| Membership creator/closer | Department/System | Required | Department for membership event | Department creator may carry membership; system null | Composite FK/application |
| Role assigner/revoker | Department/System | Required | Department/none | Historical membership if approved | Composite FK/application |

No SQL foreign key alone proves that a `DepartmentHuman` membership is currently open or that the live role remains valid. Transactional application authorization must revalidate those facts.

## 13. Approval Workflow State and Transaction Specification

### Cycle states

| State | Allowed next states | Required fields |
|---|---|---|
| `Active` | `Approved`, `Rejected`, `Withdrawn`, `Cancelled` | Snapshot, document, version, Department |
| `Approved` | None | `completed_at` |
| `Rejected` | None | `completed_at` |
| `Withdrawn` | Resubmission creates new cycle | `withdrawn_at`, `withdrawal_reason` |
| `Cancelled` | None | `completed_at` |

Only one `Active` cycle per document.

### Request states

| State | Allowed next states |
|---|---|
| `Pending` | `Approved`, `Rejected`, `Cancelled` |
| `Queued` | `Pending`, `Rejected`, `Cancelled` |
| `Approved` | None |
| `Rejected` | None |
| `Cancelled` | None |

### PrimaryBackup

- Evaluate live routing rules at submission.
- Eligible Primary first by positive priority.
- Exclude submitter, document creator, and version uploader where the approved workflow requires it.
- Select Backup only if no eligible Primary exists.
- Do not reassign an existing request after submission.
- Withdrawal and resubmission are required.

### ParallelAny

- Create sibling assignments.
- First valid decision wins.
- Approval or rejection ends the cycle.
- Remaining requests become `Cancelled`.
- Remaining actions use `AutoCancelled` and `Automated`.

### ParallelAll

- Every mandatory approver must approve.
- A rejection immediately rejects the cycle.
- Remaining requests become `Cancelled`.
- The cycle becomes Approved only after all required requests are Approved.

### Sequential

- Assign stage 1 `Pending`.
- Assign later stages `Queued`.
- Use positive unique `sequence_order`.
- Promote exactly the next stage.
- Before promotion, revalidate live approver account, membership, Department, and role.
- If the next approver is ineligible, rollback promotion and return HTTP 422.
- Never skip or replace the approver.

### Approval transaction

Every human decision must:

1. Lock cycle and request.
2. Verify cycle status and request status.
3. Verify assigned approver.
4. Verify live account, Department, membership, and role.
5. Verify rowversion.
6. Insert action.
7. Update request.
8. Update cycle/sibling requests in one transaction.
9. Commit or rollback completely.

A stale or duplicate decision must affect zero new rows and return a conflict.

## 14. Document Access Request Specification

### Approved behavior

- Online-only.
- Requester excluded from assignment.
- Assigned approver active in the target Department.
- Effective document policy unchanged until approval.
- Approval atomically changes:
  - Request status.
  - Requested document policy fields.
  - Audit/activity record.
- Rejection changes no document policy.
- Department Admin may revoke `offline_allowed` online.

### Proposed approver resolver

Owner approval is required.

Recommended engineering baseline:

- Active account.
- Active Approver role.
- Current Department match.
- Open membership if historical membership model is approved.
- Requester exclusion.
- Deterministic selection:
  - Existing Primary rules, in priority order.
  - Backup rules only if no eligible Primary exists.
- If zero eligible approvers exist, reject request creation.
- Snapshot exact assigned approver and evaluation.
- Never silently reassign a pending request.

### Cancellation policy

The exact owner policy is unresolved.

Technical options:

- Requester may cancel own Pending request.
- Department Admin may cancel own-Department Pending request.
- Super Admin may cancel with explicit audit.
- Automated cancellation may be supported only for an approved system operation.
- Assigned Approver may cancel only if separately approved.

No cancellation may alter effective document policy.

## 15. Membership and Transfer Specification

The historical membership model is proposed and not approved.

### Membership lifecycle

- System account: no membership.
- Department account: zero or one open membership.
- Active Department account: exactly one open membership should be enforced by controlled procedures.
- Membership closure is one-way.
- Closed membership intervals remain historical.
- Permanent offboarding closes membership and revokes Department roles.
- Reactivation creates a new membership and requires explicit role grants.
- Transfer closes source membership and creates destination membership with one server UTC timestamp.

### Concurrency strategy

- Begin `SERIALIZABLE` or equivalent transaction.
- Lock target user first.
- Lock source membership.
- Lock destination department.
- Lock active roles and routing rules.
- Revalidate pending work.
- Use rowversion.
- Recheck interval and open-membership state.
- Commit all transfer changes atomically.
- Retry only bounded transient deadlocks/serialization failures.

The one-open-index is not an overlap/exactly-one invariant.

### Transfer states

| State | Next states | Required action |
|---|---|---|
| `Requested` | `Authorized`, `Rejected`, `Cancelled` | Requester identity, source, destination, reason |
| `Authorized` | `Completed`, `Rejected`, `Cancelled` | Live Super Admin authorizer evidence |
| `Rejected` | None | Rejection timestamp/reason |
| `Cancelled` | None | Actor, timestamp, reason |
| `Completed` | None | Effective/completion timestamps, resulting membership |

The authorizer ID alone is insufficient. The transaction must verify live Super Admin status and role.

No transfer completes while unresolved assigned or submitted approval responsibilities block the transfer.

## 16. Offline Device and Synchronization Specification

Offline is required for the final product.

SQLite remains deferred until the offline implementation milestone.

### Device table

`USER_DEVICES` is proposed.

It must establish:

- User ownership.
- Public-key thumbprint uniqueness.
- Active/revoked/retired status.
- Registration and revocation timestamps.
- Last-seen state.
- Optimistic concurrency.

A disconnected device cannot receive immediate revocation. A signed lease expires or requires server revalidation according to 72-hour lease rules.

### Synchronization receipts

`SYNC_OPERATION_RECEIPTS` is proposed.

It must establish:

- Unique operation ID scoped to user and device.
- Payload SHA-256.
- Operation type.
- Base server version.
- Dependencies.
- Accepted timestamp.
- Outcome.

Same operation ID, user, device, and matching payload returns the original outcome.

Same operation ID with different payload returns a conflict.

### Complete synchronization process

- Local encrypted outbox stores operations.
- A per-device worker processes dependencies.
- Retry uses bounded exponential backoff and jitter.
- Server revalidates account, role, Department, membership, document policy, and lease.
- Server verifies payload hash and operation ID.
- Server verifies document and approval state conflicts.
- Server commits accepted operation and receipt atomically.
- Offline approval/rejection and archive remain prohibited.
- Offline-prepared submissions remain drafts until online acceptance.

## 17. EF Core 9 Mapping Specification

### Correct baseline

Remove the existing nullable alternate key:

```csharp
builder.HasAlternateKey(u => new { u.UserId, u.DepartmentId });
```

This configuration must not exist under any implementation.

### Option A

- Keep `DepartmentId?`.
- Configure a normal required `DepartmentId` FK only for Department accounts.
- Do not configure nullable `(UserId,DepartmentId)` as an EF alternate key.
- Map scope relationships through explicit application validation and SQL constraints.
- System and Department role assignments use separate DDL/configuration rules.

### Historical membership model

- Remove `User.DepartmentId` as an authoritative property/navigation.
- Configure membership `HasKey(membership_id)`.
- Configure `(membership_id,user_id,department_id)` as a required alternate key.
- Configure all composite FKs in matching position order.
- Define navigation ambiguity explicitly.
- Configure historical actor relationships with separate navigation names.

### Common requirements

- `rowversion` properties use `.IsRowVersion()` and non-nullable `byte[]`.
- Delete behavior is `Restrict`.
- Filtered indexes require SQL Server-specific configuration.
- EF InMemory cannot prove SQL temporal, filtered-index, transaction, or trigger behavior.

## 18. Security and Authorization Enforcement

Authorization must be enforced:

- In policies and authorization handlers.
- In application services.
- At database transaction boundaries for sensitive operations.

No UI-only authorization is acceptable.

### Password and login

- Secure password hashing.
- Generic login errors.
- Account status checks.
- Login throttling distributed across backend instances.
- Lockout behavior consistent with account security policy.

### JWT

- Validate issuer, audience, signing key, expiry, subject, JTI, and credential stamp.
- Server reload current account, Department, membership, and roles.

### Secrets

- No hard-coded production secrets.
- Development Super Admin bootstrap must remain environment/User-Secrets-only.
- Production bootstrap/reset prohibited.

### File storage

- Server storage key.
- Restricted storage location.
- File hash/size verification.
- Backup and coordinated restore.
- No desktop local path in SQL Server.

## 19. Migration Mapping and Data Preservation

### Existing migration columns

The existing migration is the source of truth for original column lengths and types.

### Proposed migration categories

#### Additive approved-design migration

- Document visibility fields.
- Offline permission field.
- `APPROVAL_CYCLES`.
- `DOCUMENT_ACCESS_REQUESTS`.

These require separate owner implementation authorization.

#### Proposed owner-approved migration

- `USER_DEPARTMENT_MEMBERSHIPS`.
- `DEPARTMENT_TRANSFERS`.
- `USER_DEVICES`.
- `SYNC_OPERATION_RECEIPTS`.

#### Historical membership cutover

- Existing non-null `USERS.department_id` may become a current cutover snapshot.
- Create a baseline membership with the actual migration cutover timestamp.
- Mark it `CutoverBaseline`.
- Do not invent an earlier membership start.

#### Legacy role assignments

- Preserve original timestamps.
- Mark unknown membership attribution `UnmappedLegacy`.
- Recertify current active Department roles.
- Do not make unmapped rows active authorization.

#### Legacy approval records

- Preserve existing records.
- Do not fabricate cycles.
- Only group legacy records into approved cycles when evidence is deterministic.

### Migration stop conditions

- Ambiguous account scope.
- Ambiguous Department.
- Active Department account cannot receive exactly one valid baseline membership.
- Required relationship would be fabricated.
- Pending approval responsibility cannot be safely reconciled.
- Migration metadata contradicts source migration.

## 20. Database Deployment and Rollback

Deployment requires:

1. Environment validation.
2. Separate database backup.
3. Document-storage backup.
4. Migration SQL review.
5. Schema comparison.
6. Separate rehearsal database.
7. Data reconciliation.
8. Constraint validation.
9. Index validation.
10. Application compatibility verification.
11. Rollback/restore procedure.
12. Explicit production approval.

No migration may contain:

- `DROP TABLE`.
- `DROP COLUMN`.
- Destructive identity reset.
- `EnsureDeleted`.
- `Database.Delete`.
- Unreviewed record deletion.

## 21. MVC Architecture

### WPF

- Views.
- ViewModels.
- Typed HTTP client.
- Local UI state.
- Offline queue integration in the offline milestone.

### ASP.NET Core backend

- Controllers.
- Request DTO validation.
- Authentication middleware.
- Authorization policies.
- API exception mapping.

### Application

- Business services.
- Approval state machines.
- Department guards.
- Transfer transaction services.
- Access-request policy services.
- Report and analytics services.

### Infrastructure

- EF Core SQL Server.
- Authentication persistence.
- Password hashing.
- JWT.
- File storage.
- Sync receipt persistence.
- Backup integration.

## 22. Report Generation

Required reports:

- Document inventory.
- Document status.
- Approval history.
- Pending approval workload.
- Department activity.
- Archived records.
- User activity.
- Access and offline permission changes.
- Synchronization health.
- Transfer history if approved.

Report filters:

- Department.
- Category.
- Document status.
- User/role.
- Date range.
- Workflow mode.
- Approval stage.
- Archive date.

Export formats:

- PDF.
- CSV.
- Excel-compatible XLSX.

Department-scoped users cannot export cross-department report data.

## 23. Data Analytics and Graphs

All analytics must derive from persisted records.

Required metrics:

- Documents created over time.
- Documents by Department.
- Documents by category.
- Documents by status.
- Approval approval/rejection trend.
- Average cycle processing time.
- Pending approval workload.
- Archive activity.
- Access-policy changes.
- Sync success/failure/conflict rates.
- Transfer activity if approved.

Department-scoped analytics are restricted by Department.
Super Admin system analytics require explicit system policy.

## 24. Backup and Restoration

Back up:

- SQL Server database.
- Document file storage.
- Synchronization metadata as applicable.
- Configuration without secrets.
- Audit/export retention records.

Coordinate database and file-storage restore.

Restore testing must verify:

- Database consistency.
- Foreign keys.
- Document file availability.
- Audit continuity.
- Offline metadata state.
- Synchronization operation recovery.

## 25. Testing and Acceptance Criteria

### Unit tests

Pass when:

- Password and JWT behavior is correct.
- State transition helpers reject invalid states.
- Snapshot JSON and hash are reproducible.
- Actor-kind checks reject invalid combinations.

### SQL Server integration tests

Pass when:

- Composite foreign keys reject mismatched Department/User/Membership.
- Filtered indexes enforce active uniqueness.
- CHECK constraints reject invalid statuses.
- Historical rows remain after account changes.

### Authorization tests

Pass when:

- Cross-department access is denied.
- Super Admin cannot gain Department operational access implicitly.
- Department Admin cannot assign Super Admin.
- Approver can act only on assigned requests.
- Records Manager can manage only eligible records.

### Concurrency tests

Pass when:

- Duplicate approval decision is prevented.
- Parallel sibling cancellation is atomic.
- Duplicate transfer cannot create multiple open memberships.
- Access-request double approval does not apply policy twice.
- Stale rowversion writes are rejected.

### Migration tests

Pass when:

- Original IDs remain valid.
- Ambiguous legacy data stops migration.
- No membership or cycle is fabricated.
- Rollback restores the pre-migration state.

### Offline tests

Pass when:

- Duplicate operation retries return original outcome.
- Payload mismatch returns conflict.
- Replayed operations revalidate authorization.
- Revoked/expired leases fail closed.
- Offline approval and archive remain unavailable.

### Report tests

Pass when:

- All totals derive from persisted SQL records.
- Department filters are enforced.
- Date ranges and statuses are accurate.

No test is considered passed unless actually executed.

## 26. Unresolved Owner Decisions

1. Option A current Department model or historical membership model.
2. Whether Department transfers are approved.
3. Super Admin self-authorization prohibition or exceptional procedure.
4. Pending approval responsibility transfer blocking.
5. Transfer cancellation actors and permissions.
6. Access-request approver resolver.
7. Access-request cancellation actors.
8. One-pending-request-per-document rule.
9. `USER_DEVICES`.
10. `SYNC_OPERATION_RECEIPTS`.
11. Offline sensitivity classification.
12. Cross-device synchronization conflict policy.

## 27. Technical Defect Register

| Defect | Consequence | Required correction | Approval |
|---|---|---|---|
| Nullable EF alternate key | EF model construction defect | Remove `(UserId,DepartmentId)` alternate key | Technical |
| Approval-cycle key order mismatch | Composite FK mismatch | Canonical `(cycle_id,document_id,version_id,department_id)` order | Technical |
| Approval-action missing cycle | Cycle/action consistency gap | Composite `(request_id,cycle_id)` candidate/foreign key | Technical |
| `UX_ARQ_active_doc_approver` | Parallel workflows may be blocked | Replace workflow-specific uniqueness rules | Technical |
| Department membership unresolved | Current/historical authorization ambiguous | Owner model selection | Required |
| Transfer actor integrity incomplete | Unauthorized transfer risk | Stored procedure/live role validation | Required |
| Access cancellation incomplete | Invalid actor/status combinations | Complete cancellation policy | Required |
| Open-membership index only | Exact-one/overlap not proven | Procedure/trigger/transaction | Technical |
| Snapshot not protected | Privileged modification risk | Restricted DML/hash/audit protection | Technical |
| Sync tables insufficient alone | Queue/device/security incomplete | Full sync application and local storage design | Required |
| Legacy approval grouping unknown | Fabricated cycles | Preserve unmapped history | Technical |

## 28. Implementation Readiness Assessment

**CONDITIONALLY READY — OWNER DECISIONS REQUIRED**

Implementation should not begin until the owner resolves:

- Option A versus historical membership.
- Historical transfer and reactivation behavior.
- Access-request resolver.
- Access-request cancellation.
- Device and synchronization receipt approvals.
- Migration cutover and legacy reconciliation.

## 29. Source Evidence and Verification Notes

The following files were inspected in the working copy:

- `Documentation\DOCTRACK_FINAL_ARCHITECTURE_DECISIONS.md`
- `Documentation\OFFLINE_SECURITY_AND_VISIBILITY_ARCHITECTURE_DECISIONS.md`
- `Documentation\APPROVAL_WORKFLOW_RULES.md`
- `Backend\DocuTrack.Infrastructure\Persistence\Migrations\20261202040656_InitialCreate.cs`
- `Backend\DocuTrack.Infrastructure\Persistence\Configurations\UserConfiguration.cs`
- `Backend\DocuTrack.Infrastructure\Persistence\Configurations\UserRoleAssignmentConfiguration.cs`
- `Backend\DocuTrack.Infrastructure\Persistence\Configurations\ApprovalRequestConfiguration.cs`
- `Backend\DocuTrack.Infrastructure\Persistence\Configurations\ApprovalActionConfiguration.cs`
- `Backend\DocuTrack.Domain\Entities\User.cs`
- `Backend\DocuTrack.Domain\Entities\UserRoleAssignment.cs`
- `Backend\DocuTrack.Domain\Entities\ApprovalRequest.cs`
- `Backend\DocuTrack.Domain\Entities\ApprovalAction.cs`
- `Backend\DocuTrack.Application\Services\AuthService.cs`

No complete Version 1.3 review document was present at the time of writing, so Version 1.3-specific claims were verified against available working-copy files and architecture documents rather than copied from an unavailable file.

**NO IMPLEMENTATION AUTHORIZED**
