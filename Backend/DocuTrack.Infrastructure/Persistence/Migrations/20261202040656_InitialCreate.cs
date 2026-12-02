using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace DocuTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DEPARTMENTS",
                columns: table => new
                {
                    department_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    department_name = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                    description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    department_status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DEPARTMENTS", x => x.department_id);
                    table.CheckConstraint("CK_DEPARTMENTS_status", "[department_status] IN (N'Active', N'Inactive')");
                });

            migrationBuilder.CreateTable(
                name: "ROLES",
                columns: table => new
                {
                    role_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    role_name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    role_scope = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ROLES", x => x.role_id);
                    table.CheckConstraint("CK_ROLES_role_scope", "[role_scope] IN (N'System', N'Department')");
                });

            migrationBuilder.CreateTable(
                name: "USERS",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    department_id = table.Column<int>(type: "int", nullable: true),
                    full_name = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                    email = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    password_hash = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    account_status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USERS", x => x.user_id);
                    table.UniqueConstraint("UQ_USERS_user_dept", x => new { x.user_id, x.department_id });
                    table.CheckConstraint("CK_USERS_account_status", "[account_status] IN (N'Active', N'Inactive', N'Locked')");
                    table.ForeignKey(
                        name: "FK_USERS_DEPARTMENTS",
                        column: x => x.department_id,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ACTIVITY_LOGS",
                columns: table => new
                {
                    log_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    activity_type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    activity_details = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    activity_date = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ACTIVITY_LOGS", x => x.log_id);
                    table.ForeignKey(
                        name: "FK_AL_USERS",
                        column: x => x.user_id,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CATEGORIES",
                columns: table => new
                {
                    category_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    department_id = table.Column<int>(type: "int", nullable: false),
                    category_name = table.Column<string>(type: "nvarchar(70)", maxLength: 70, nullable: false),
                    description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    created_by = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CATEGORIES", x => x.category_id);
                    table.UniqueConstraint("UQ_CATEGORIES_cat_dept", x => new { x.category_id, x.department_id });
                    table.ForeignKey(
                        name: "FK_CATEGORIES_DEPARTMENTS",
                        column: x => x.department_id,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CATEGORIES_USERS_created_by",
                        column: x => x.created_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "USER_ROLE_ASSIGNMENTS",
                columns: table => new
                {
                    assignment_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    role_id = table.Column<int>(type: "int", nullable: false),
                    department_id = table.Column<int>(type: "int", nullable: true),
                    assigned_by = table.Column<int>(type: "int", nullable: true),
                    assigned_at = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_USER_ROLE_ASSIGNMENTS", x => x.assignment_id);
                    table.ForeignKey(
                        name: "FK_URA_DEPARTMENTS",
                        column: x => x.department_id,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_URA_ROLES_role",
                        column: x => x.role_id,
                        principalTable: "ROLES",
                        principalColumn: "role_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_URA_USERS_assigned_by",
                        column: x => x.assigned_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_URA_USERS_user",
                        column: x => x.user_id,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_URA_USERS_dept",
                        columns: x => new { x.user_id, x.department_id },
                        principalTable: "USERS",
                        principalColumns: new[] { "user_id", "department_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "APPROVAL_ROUTING_RULES",
                columns: table => new
                {
                    rule_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    department_id = table.Column<int>(type: "int", nullable: false),
                    category_id = table.Column<int>(type: "int", nullable: false),
                    approver_user_id = table.Column<int>(type: "int", nullable: false),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    rule_type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    is_active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_APPROVAL_ROUTING_RULES", x => x.rule_id);
                    table.CheckConstraint("CK_ARR_rule_type", "[rule_type] IN (N'Primary', N'Backup', N'Sequential', N'ParallelAll', N'ParallelAny')");
                    table.ForeignKey(
                        name: "FK_ARR_CATEGORIES_dept",
                        columns: x => new { x.category_id, x.department_id },
                        principalTable: "CATEGORIES",
                        principalColumns: new[] { "category_id", "department_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARR_DEPARTMENTS",
                        column: x => x.department_id,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARR_USERS_approver",
                        column: x => x.approver_user_id,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARR_USERS_approver_dept",
                        columns: x => new { x.approver_user_id, x.department_id },
                        principalTable: "USERS",
                        principalColumns: new[] { "user_id", "department_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARR_USERS_created_by",
                        column: x => x.created_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DOCUMENTS",
                columns: table => new
                {
                    document_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    department_id = table.Column<int>(type: "int", nullable: false),
                    category_id = table.Column<int>(type: "int", nullable: false),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    reference_no = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    document_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    updated_at = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DOCUMENTS", x => x.document_id);
                    table.CheckConstraint("CK_DOCUMENTS_status", "[status] IN (N'Draft', N'PendingApproval', N'Approved', N'Rejected', N'Archived')");
                    table.ForeignKey(
                        name: "FK_DOCUMENTS_CATEGORIES_dept",
                        columns: x => new { x.category_id, x.department_id },
                        principalTable: "CATEGORIES",
                        principalColumns: new[] { "category_id", "department_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DOCUMENTS_DEPARTMENTS",
                        column: x => x.department_id,
                        principalTable: "DEPARTMENTS",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DOCUMENTS_USERS_created_by",
                        column: x => x.created_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DOCUMENT_VERSIONS",
                columns: table => new
                {
                    version_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    document_id = table.Column<int>(type: "int", nullable: false),
                    uploaded_by = table.Column<int>(type: "int", nullable: false),
                    version_number = table.Column<int>(type: "int", nullable: false),
                    file_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    file_path = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    change_description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    uploaded_at = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DOCUMENT_VERSIONS", x => x.version_id);
                    table.UniqueConstraint("UQ_DV_ver_doc", x => new { x.version_id, x.document_id });
                    table.CheckConstraint("CK_DV_version_positive", "[version_number] >= 1");
                    table.ForeignKey(
                        name: "FK_DV_DOCUMENTS",
                        column: x => x.document_id,
                        principalTable: "DOCUMENTS",
                        principalColumn: "document_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DV_USERS_uploaded_by",
                        column: x => x.uploaded_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "APPROVAL_REQUESTS",
                columns: table => new
                {
                    request_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    document_id = table.Column<int>(type: "int", nullable: false),
                    version_id = table.Column<int>(type: "int", nullable: false),
                    submitted_by = table.Column<int>(type: "int", nullable: false),
                    assigned_approver = table.Column<int>(type: "int", nullable: false),
                    submission_date = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    approval_status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    workflow_mode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_APPROVAL_REQUESTS", x => x.request_id);
                    table.CheckConstraint("CK_ARQ_approval_status", "[approval_status] IN (N'Pending', N'Queued', N'Approved', N'Rejected', N'Cancelled')");
                    table.CheckConstraint("CK_ARQ_workflow_mode", "[workflow_mode] IN (N'PrimaryBackup', N'ParallelAny', N'ParallelAll', N'Sequential')");
                    table.ForeignKey(
                        name: "FK_ARQ_DOCUMENTS",
                        column: x => x.document_id,
                        principalTable: "DOCUMENTS",
                        principalColumn: "document_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARQ_DV_doc",
                        columns: x => new { x.version_id, x.document_id },
                        principalTable: "DOCUMENT_VERSIONS",
                        principalColumns: new[] { "version_id", "document_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARQ_USERS_assigned_approver",
                        column: x => x.assigned_approver,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ARQ_USERS_submitted_by",
                        column: x => x.submitted_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ARCHIVE_RECORDS",
                columns: table => new
                {
                    archive_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    document_id = table.Column<int>(type: "int", nullable: false),
                    version_id = table.Column<int>(type: "int", nullable: false),
                    archived_by = table.Column<int>(type: "int", nullable: false),
                    archive_date = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    archive_reason = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ARCHIVE_RECORDS", x => x.archive_id);
                    table.ForeignKey(
                        name: "FK_AR_DOCUMENTS",
                        column: x => x.document_id,
                        principalTable: "DOCUMENTS",
                        principalColumn: "document_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AR_DV_doc",
                        columns: x => new { x.version_id, x.document_id },
                        principalTable: "DOCUMENT_VERSIONS",
                        principalColumns: new[] { "version_id", "document_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AR_USERS_archived_by",
                        column: x => x.archived_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "APPROVAL_ACTIONS",
                columns: table => new
                {
                    action_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    request_id = table.Column<int>(type: "int", nullable: false),
                    acted_by = table.Column<int>(type: "int", nullable: true),
                    action_type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    comments = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    action_date = table.Column<DateTime>(type: "datetime2(7)", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_APPROVAL_ACTIONS", x => x.action_id);
                    table.CheckConstraint("CK_AA_action_type", "[action_type] IN (N'Submitted', N'Approved', N'Rejected', N'Cancelled', N'AutoCancelled')");
                    table.ForeignKey(
                        name: "FK_AA_APPROVAL_REQUESTS",
                        column: x => x.request_id,
                        principalTable: "APPROVAL_REQUESTS",
                        principalColumn: "request_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AA_USERS_acted_by",
                        column: x => x.acted_by,
                        principalTable: "USERS",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "ROLES",
                columns: new[] { "role_id", "description", "role_name", "role_scope" },
                values: new object[,]
                {
                    { 1, "System-wide authority over departments, cross-department users/roles, and system monitoring.", "Super Admin", "System" },
                    { 2, "Department-scoped administration of users, department roles, categories, routing rules, and records.", "Department Admin", "Department" },
                    { 3, "Department-scoped document registration, metadata updates, version uploads, and approval submission.", "Department User", "Department" },
                    { 4, "Department-scoped review and approval/rejection of assigned document approval requests.", "Approver", "Department" },
                    { 5, "Department-scoped records custodian authorized to archive approved documents and retrieve archived records.", "Records Manager", "Department" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AL_date_type",
                table: "ACTIVITY_LOGS",
                columns: new[] { "activity_date", "activity_type" },
                descending: new[] { true, false });

            migrationBuilder.CreateIndex(
                name: "IX_AL_user_date",
                table: "ACTIVITY_LOGS",
                columns: new[] { "user_id", "activity_date" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_AA_acted_by",
                table: "APPROVAL_ACTIONS",
                column: "acted_by");

            migrationBuilder.CreateIndex(
                name: "IX_AA_request_date",
                table: "APPROVAL_ACTIONS",
                columns: new[] { "request_id", "action_date", "action_id" });

            migrationBuilder.CreateIndex(
                name: "IX_APPROVAL_REQUESTS_version_id_document_id",
                table: "APPROVAL_REQUESTS",
                columns: new[] { "version_id", "document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_ARQ_approver_status_date",
                table: "APPROVAL_REQUESTS",
                columns: new[] { "assigned_approver", "approval_status", "submission_date" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ARQ_document_version_sub",
                table: "APPROVAL_REQUESTS",
                columns: new[] { "document_id", "version_id", "submission_date", "request_id" },
                descending: new[] { false, false, true, false });

            migrationBuilder.CreateIndex(
                name: "IX_ARQ_submitted_by",
                table: "APPROVAL_REQUESTS",
                column: "submitted_by");

            migrationBuilder.CreateIndex(
                name: "UQ_ARQ_doc_ver_sub_approver",
                table: "APPROVAL_REQUESTS",
                columns: new[] { "document_id", "version_id", "submission_date", "assigned_approver" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ARQ_active_doc_approver",
                table: "APPROVAL_REQUESTS",
                columns: new[] { "document_id", "assigned_approver" },
                unique: true,
                filter: "[approval_status] IN (N'Pending', N'Queued')");

            migrationBuilder.CreateIndex(
                name: "IX_APPROVAL_ROUTING_RULES_category_id_department_id",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "category_id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "IX_APPROVAL_ROUTING_RULES_created_by",
                table: "APPROVAL_ROUTING_RULES",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_ARR_approver_active",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "approver_user_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_ARR_dept_cat_active",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "department_id", "category_id", "is_active" });

            migrationBuilder.CreateIndex(
                name: "UX_ARR_active_unique_rule",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "department_id", "category_id", "approver_user_id", "rule_type" },
                unique: true,
                filter: "[is_active] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AR_archived_by",
                table: "ARCHIVE_RECORDS",
                column: "archived_by");

            migrationBuilder.CreateIndex(
                name: "IX_AR_document_date",
                table: "ARCHIVE_RECORDS",
                columns: new[] { "document_id", "archive_date" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ARCHIVE_RECORDS_version_id_document_id",
                table: "ARCHIVE_RECORDS",
                columns: new[] { "version_id", "document_id" });

            migrationBuilder.CreateIndex(
                name: "IX_CATEGORIES_created_by",
                table: "CATEGORIES",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_CATEGORIES_department_id",
                table: "CATEGORIES",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "UQ_CATEGORIES_dept_name",
                table: "CATEGORIES",
                columns: new[] { "department_id", "category_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_DEPARTMENTS_department_name",
                table: "DEPARTMENTS",
                column: "department_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DV_document_uploaded",
                table: "DOCUMENT_VERSIONS",
                columns: new[] { "document_id", "uploaded_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DV_uploaded_by",
                table: "DOCUMENT_VERSIONS",
                column: "uploaded_by");

            migrationBuilder.CreateIndex(
                name: "UQ_DV_document_version",
                table: "DOCUMENT_VERSIONS",
                columns: new[] { "document_id", "version_number" },
                unique: true,
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DOCUMENTS_category_id_department_id",
                table: "DOCUMENTS",
                columns: new[] { "category_id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "IX_DOCUMENTS_created_by",
                table: "DOCUMENTS",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_DOCUMENTS_dept_category",
                table: "DOCUMENTS",
                columns: new[] { "department_id", "category_id" });

            migrationBuilder.CreateIndex(
                name: "IX_DOCUMENTS_dept_status_date",
                table: "DOCUMENTS",
                columns: new[] { "department_id", "status", "document_date" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_DOCUMENTS_dept_title",
                table: "DOCUMENTS",
                columns: new[] { "department_id", "title" });

            migrationBuilder.CreateIndex(
                name: "UQ_DOCUMENTS_dept_reference_no",
                table: "DOCUMENTS",
                columns: new[] { "department_id", "reference_no" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_ROLES_role_name",
                table: "ROLES",
                column: "role_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_URA_assigned_by",
                table: "USER_ROLE_ASSIGNMENTS",
                column: "assigned_by");

            migrationBuilder.CreateIndex(
                name: "IX_URA_department_role",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "department_id", "role_id" });

            migrationBuilder.CreateIndex(
                name: "IX_URA_user_id",
                table: "USER_ROLE_ASSIGNMENTS",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLE_ASSIGNMENTS_role_id",
                table: "USER_ROLE_ASSIGNMENTS",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "UX_URA_department_role",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "user_id", "role_id", "department_id" },
                unique: true,
                filter: "[department_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_URA_system_role",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "user_id", "role_id" },
                unique: true,
                filter: "[department_id] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_USERS_department_status",
                table: "USERS",
                columns: new[] { "department_id", "account_status" });

            migrationBuilder.CreateIndex(
                name: "UQ_USERS_email",
                table: "USERS",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ACTIVITY_LOGS");

            migrationBuilder.DropTable(
                name: "APPROVAL_ACTIONS");

            migrationBuilder.DropTable(
                name: "APPROVAL_ROUTING_RULES");

            migrationBuilder.DropTable(
                name: "ARCHIVE_RECORDS");

            migrationBuilder.DropTable(
                name: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropTable(
                name: "APPROVAL_REQUESTS");

            migrationBuilder.DropTable(
                name: "ROLES");

            migrationBuilder.DropTable(
                name: "DOCUMENT_VERSIONS");

            migrationBuilder.DropTable(
                name: "DOCUMENTS");

            migrationBuilder.DropTable(
                name: "CATEGORIES");

            migrationBuilder.DropTable(
                name: "USERS");

            migrationBuilder.DropTable(
                name: "DEPARTMENTS");
        }
    }
}
