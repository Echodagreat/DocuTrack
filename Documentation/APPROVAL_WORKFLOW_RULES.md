# DocuTrack — Approved Schema & Approval Workflow Specification

This document records the approved Milestone 2 & Milestone 3 database schema decisions and approval workflow business rules for implementation across `DocuTrack.Domain`, `DocuTrack.Infrastructure`, `DocuTrack.Application`, and `DocuTrack.Backend`.

## 1. Tables & Schema Preservations
- Preserves all **12 original Data Dictionary tables**:
  1. `DEPARTMENTS`
  2. `USERS`
  3. `ROLES`
  4. `USER_ROLE_ASSIGNMENTS`
  5. `CATEGORIES`
  6. `APPROVAL_ROUTING_RULES`
  7. `DOCUMENTS`
  8. `DOCUMENT_VERSIONS`
  9. `APPROVAL_REQUESTS` *(includes owner-approved addition `workflow_mode NVARCHAR(30) NOT NULL`)*
  10. `APPROVAL_ACTIONS` *(includes `acted_by INT NULL` for system `AutoCancelled` attribution)*
  11. `ARCHIVE_RECORDS`
  12. `ACTIVITY_LOGS` *(includes `user_id INT NULL` for unknown-email failed login auditing)*
- No `BRANCHES` table exists.
- All foreign keys use `ON DELETE NO ACTION` (`DeleteBehavior.Restrict`).
- All timestamps use `DATETIME2(7)`.

## 2. Five Seeded Roles (`ROLES`)
1. `Super Admin` (`System`)
2. `Department Admin` (`Department`)
3. `Department User` (`Department`)
4. `Approver` (`Department`)
5. `Records Manager` (`Department`)

`DEPARTMENTS` starts empty (`0` rows). Real departments are created only by the `Super Admin` through the application.

## 3. Approved `PrimaryBackup` Rules (Option A)
- When `Primary` and/or `Backup` routing rules are active for `(department_id, category_id)`:
  - `Primary` rules (ordered by `rule_id ASC`) are evaluated first; the first eligible active `Approver` (not the submitter, document creator, or version uploader) is assigned.
  - The `Backup` approver is used **only** when no `Primary` approver is available or eligible **at submission time**.
  - If the `Primary` approver is ineligible at submission, the backend resolves the first eligible `Backup` approver (`rule_id ASC`) as the `assigned_approver`.
  - If neither `Primary` nor `Backup` is eligible at submission, submission is blocked (`422 Unprocessable Entity`) with a clear validation error.
  - Once submitted (`workflow_mode = 'PrimaryBackup'`), if the `Primary` approver approves, `DOCUMENTS.status` becomes `'Approved'`; if the `Primary` approver rejects, `DOCUMENTS.status` immediately becomes `'Rejected'`.
  - An already-submitted approval cycle is **never** automatically transferred to the `Backup` approver if the `Primary` approver later becomes unavailable.
  - If an assigned approver becomes unavailable after submission, the submitter or an authorized `Department Admin` must withdraw the pending cycle, resolve the account/routing eligibility issue, and resubmit a new cycle.

## 4. Other Approved Workflow Modes (`workflow_mode`)
- **`ParallelAny` (First-Decision Wins)**: First approval approves the document (`Approved`) and sets remaining pending sibling requests to `Cancelled` (`APPROVAL_ACTIONS` `AutoCancelled`, `acted_by = NULL`). First rejection immediately rejects the document (`Rejected`) and auto-cancels remaining pending sibling requests (`AutoCancelled`, `acted_by = NULL`).
- **`ParallelAll` (Unanimous)**: Mandatory approvers (no silent skipping on submission). Every request in the cycle must be `Approved` before `DOCUMENTS.status` becomes `Approved`. Any rejection immediately rejects the document and auto-cancels remaining pending siblings (`AutoCancelled`, `acted_by = NULL`).
- **`Sequential` (Ordered Multi-Stage)**: Mandatory approvers (no silent skipping on submission). All stages are snapshotted into `APPROVAL_REQUESTS` at submission (`Pending` for stage 1, `Queued` for stages `2..M`). Approving stage `k` verifies stage `k+1` is still active + `Approver` and promotes it from `Queued` to `Pending`. Rejecting any stage rejects the document and auto-cancels remaining `Queued` stages.

## 5. Archive Operation
- Only an active `Records Manager` in the document's department may archive a document, and only when `DOCUMENTS.status == 'Approved'`.
- Inserting `ARCHIVE_RECORDS`, setting `DOCUMENTS.status = 'Archived'`, and logging `ACTIVITY_LOGS` execute atomically inside one database transaction.
- Archived documents reject edits, new versions, and approval submissions while preserving all versions, files, approval history, and archive records.
