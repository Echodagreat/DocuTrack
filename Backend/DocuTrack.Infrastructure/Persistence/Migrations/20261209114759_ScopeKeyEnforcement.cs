using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocuTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ScopeKeyEnforcement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                @"IF EXISTS (SELECT 1 FROM dbo.DEPARTMENTS WHERE department_id <= 0)
                  BEGIN
                      THROW 51000, N'Scope-key migration stopped: department IDs must be positive.', 1;
                  END;

                  IF (SELECT COUNT(*) FROM dbo.ROLES) <> 5
                     OR EXISTS
                     (
                         SELECT 1
                         FROM dbo.ROLES
                         WHERE NOT
                         (
                             (CONVERT(varbinary(100), role_name) = CONVERT(varbinary(100), N'Super Admin')
                              AND CONVERT(varbinary(60), role_scope) = CONVERT(varbinary(60), N'System'))
                             OR (CONVERT(varbinary(100), role_name) = CONVERT(varbinary(100), N'Department Admin')
                                 AND CONVERT(varbinary(60), role_scope) = CONVERT(varbinary(60), N'Department'))
                             OR (CONVERT(varbinary(100), role_name) = CONVERT(varbinary(100), N'Department User')
                                 AND CONVERT(varbinary(60), role_scope) = CONVERT(varbinary(60), N'Department'))
                             OR (CONVERT(varbinary(100), role_name) = CONVERT(varbinary(100), N'Approver')
                                 AND CONVERT(varbinary(60), role_scope) = CONVERT(varbinary(60), N'Department'))
                             OR (CONVERT(varbinary(100), role_name) = CONVERT(varbinary(100), N'Records Manager')
                                 AND CONVERT(varbinary(60), role_scope) = CONVERT(varbinary(60), N'Department'))
                         )
                     )
                  BEGIN
                      THROW 51001, N'Scope-key migration stopped: ROLES must contain exactly the five approved name/scope pairs.', 1;
                  END;

                  IF EXISTS
                  (
                      SELECT 1
                      FROM dbo.USERS
                      WHERE department_id IS NOT NULL AND department_id <= 0
                  )
                  BEGIN
                      THROW 51002, N'Scope-key migration stopped: a User has a non-positive department ID.', 1;
                  END;

                  IF EXISTS
                  (
                      SELECT 1
                      FROM dbo.USER_ROLE_ASSIGNMENTS AS assignment
                      LEFT JOIN dbo.USERS AS [user] ON [user].user_id = assignment.user_id
                      LEFT JOIN dbo.ROLES AS [role] ON [role].role_id = assignment.role_id
                      WHERE [user].user_id IS NULL
                         OR [role].role_id IS NULL
                         OR NOT
                         (
                             (CONVERT(varbinary(100), [role].role_name) = CONVERT(varbinary(100), N'Super Admin')
                              AND CONVERT(varbinary(60), [role].role_scope) = CONVERT(varbinary(60), N'System')
                              AND assignment.department_id IS NULL
                              AND [user].department_id IS NULL)
                             OR
                             (CONVERT(varbinary(100), [role].role_name) IN
                                  (CONVERT(varbinary(100), N'Department Admin'),
                                   CONVERT(varbinary(100), N'Department User'),
                                   CONVERT(varbinary(100), N'Approver'),
                                   CONVERT(varbinary(100), N'Records Manager'))
                              AND CONVERT(varbinary(60), [role].role_scope) = CONVERT(varbinary(60), N'Department')
                              AND assignment.department_id IS NOT NULL
                              AND assignment.department_id > 0
                              AND [user].department_id IS NOT NULL
                              AND [user].department_id = assignment.department_id)
                         )
                  )
                  BEGIN
                      THROW 51003, N'Scope-key migration stopped: an existing role assignment has inconsistent user, department, or role scope.', 1;
                  END;

                  IF EXISTS
                  (
                      SELECT 1
                      FROM dbo.APPROVAL_ROUTING_RULES AS routing
                      LEFT JOIN dbo.USERS AS approver ON approver.user_id = routing.approver_user_id
                      WHERE approver.user_id IS NULL
                         OR routing.department_id <= 0
                         OR approver.department_id IS NULL
                         OR approver.department_id <> routing.department_id
                  )
                  BEGIN
                      THROW 51004, N'Scope-key migration stopped: an approval routing rule does not match its approver department.', 1;
                  END;");

            migrationBuilder.AddColumn<int>(
                name: "scope_department_key",
                table: "USERS",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "assignment_scope",
                table: "USER_ROLE_ASSIGNMENTS",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "scope_department_key",
                table: "USER_ROLE_ASSIGNMENTS",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(
                @"UPDATE dbo.USERS
                  SET scope_department_key =
                      CASE WHEN department_id IS NULL THEN 0 ELSE department_id END;

                  UPDATE assignment
                  SET scope_department_key =
                          CASE WHEN assignment.department_id IS NULL THEN 0 ELSE assignment.department_id END,
                      assignment_scope = [role].role_scope
                  FROM dbo.USER_ROLE_ASSIGNMENTS AS assignment
                  INNER JOIN dbo.ROLES AS [role] ON [role].role_id = assignment.role_id;");

            migrationBuilder.AlterColumn<int>(
                name: "scope_department_key",
                table: "USERS",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "scope_department_key",
                table: "USER_ROLE_ASSIGNMENTS",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "assignment_scope",
                table: "USER_ROLE_ASSIGNMENTS",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.DropForeignKey(
                name: "FK_ARR_USERS_approver",
                table: "APPROVAL_ROUTING_RULES");

            migrationBuilder.DropForeignKey(
                name: "FK_ARR_USERS_approver_dept",
                table: "APPROVAL_ROUTING_RULES");

            migrationBuilder.DropForeignKey(
                name: "FK_URA_ROLES_role",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropForeignKey(
                name: "FK_URA_USERS_dept",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropForeignKey(
                name: "FK_URA_USERS_user",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropUniqueConstraint(
                name: "UQ_USERS_user_dept",
                table: "USERS");

            migrationBuilder.AddUniqueConstraint(
                name: "UQ_USERS_user_scope_department",
                table: "USERS",
                columns: new[] { "user_id", "scope_department_key" });

            migrationBuilder.AddUniqueConstraint(
                name: "UQ_ROLES_role_scope",
                table: "ROLES",
                columns: new[] { "role_id", "role_scope" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_DEPARTMENTS_positive_id",
                table: "DEPARTMENTS",
                sql: "[department_id] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_USERS_scope_department",
                table: "USERS",
                sql: "([department_id] IS NULL AND [scope_department_key] = 0) OR ([department_id] IS NOT NULL AND [department_id] > 0 AND [scope_department_key] = [department_id])");

            migrationBuilder.AddCheckConstraint(
                name: "CK_URA_scope_department",
                table: "USER_ROLE_ASSIGNMENTS",
                sql: "(CONVERT(varbinary(60), [assignment_scope]) = CONVERT(varbinary(60), N'System') AND [department_id] IS NULL AND [scope_department_key] = 0) OR (CONVERT(varbinary(60), [assignment_scope]) = CONVERT(varbinary(60), N'Department') AND [department_id] IS NOT NULL AND [department_id] > 0 AND [scope_department_key] = [department_id])");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ROLES_approved_name_scope",
                table: "ROLES",
                sql: "(CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Super Admin') AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'System')) OR (CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Department Admin') AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department')) OR (CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Department User') AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department')) OR (CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Approver') AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department')) OR (CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Records Manager') AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department'))");

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLE_ASSIGNMENTS_role_id_assignment_scope",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "role_id", "assignment_scope" });

            migrationBuilder.CreateIndex(
                name: "IX_USER_ROLE_ASSIGNMENTS_user_id_scope_department_key",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "user_id", "scope_department_key" });

            migrationBuilder.CreateIndex(
                name: "IX_APPROVAL_ROUTING_RULES_approver_user_id_department_id",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "approver_user_id", "department_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_ARR_USERS_approver_scope",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "approver_user_id", "department_id" },
                principalTable: "USERS",
                principalColumns: new[] { "user_id", "scope_department_key" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_URA_ROLES_scope",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "role_id", "assignment_scope" },
                principalTable: "ROLES",
                principalColumns: new[] { "role_id", "role_scope" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_URA_USERS_scope",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "user_id", "scope_department_key" },
                principalTable: "USERS",
                principalColumns: new[] { "user_id", "scope_department_key" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // This rollback discards the derived scope columns and restores the old nullable
            // composite foreign keys, which do not enforce system scope for NULL values.
            // Do not roll back after scope-key data has become operationally significant.
            migrationBuilder.DropForeignKey(
                name: "FK_ARR_USERS_approver_scope",
                table: "APPROVAL_ROUTING_RULES");

            migrationBuilder.DropForeignKey(
                name: "FK_URA_ROLES_scope",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropForeignKey(
                name: "FK_URA_USERS_scope",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropUniqueConstraint(
                name: "UQ_USERS_user_scope_department",
                table: "USERS");

            migrationBuilder.DropIndex(
                name: "IX_USER_ROLE_ASSIGNMENTS_role_id_assignment_scope",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropIndex(
                name: "IX_USER_ROLE_ASSIGNMENTS_user_id_scope_department_key",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_USERS_scope_department",
                table: "USERS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_URA_scope_department",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropUniqueConstraint(
                name: "UQ_ROLES_role_scope",
                table: "ROLES");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ROLES_approved_name_scope",
                table: "ROLES");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DEPARTMENTS_positive_id",
                table: "DEPARTMENTS");

            migrationBuilder.DropIndex(
                name: "IX_APPROVAL_ROUTING_RULES_approver_user_id_department_id",
                table: "APPROVAL_ROUTING_RULES");

            migrationBuilder.DropColumn(
                name: "scope_department_key",
                table: "USERS");

            migrationBuilder.DropColumn(
                name: "assignment_scope",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.DropColumn(
                name: "scope_department_key",
                table: "USER_ROLE_ASSIGNMENTS");

            migrationBuilder.AddUniqueConstraint(
                name: "UQ_USERS_user_dept",
                table: "USERS",
                columns: new[] { "user_id", "department_id" });

            // The single-column role index is created by InitialCreate and is not
            // removed by this migration's Up. Recreate it only if a later corrective
            // migration already dropped it, so rolling back never hits a duplicate index.
            migrationBuilder.Sql(
                @"IF NOT EXISTS
                  (
                      SELECT 1
                      FROM sys.indexes
                      WHERE name = N'IX_USER_ROLE_ASSIGNMENTS_role_id'
                        AND object_id = OBJECT_ID(N'dbo.USER_ROLE_ASSIGNMENTS')
                  )
                  BEGIN
                      CREATE INDEX [IX_USER_ROLE_ASSIGNMENTS_role_id]
                      ON [dbo].[USER_ROLE_ASSIGNMENTS] ([role_id]);
                  END;");

            migrationBuilder.AddForeignKey(
                name: "FK_ARR_USERS_approver",
                table: "APPROVAL_ROUTING_RULES",
                column: "approver_user_id",
                principalTable: "USERS",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ARR_USERS_approver_dept",
                table: "APPROVAL_ROUTING_RULES",
                columns: new[] { "approver_user_id", "department_id" },
                principalTable: "USERS",
                principalColumns: new[] { "user_id", "department_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_URA_ROLES_role",
                table: "USER_ROLE_ASSIGNMENTS",
                column: "role_id",
                principalTable: "ROLES",
                principalColumn: "role_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_URA_USERS_dept",
                table: "USER_ROLE_ASSIGNMENTS",
                columns: new[] { "user_id", "department_id" },
                principalTable: "USERS",
                principalColumns: new[] { "user_id", "department_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_URA_USERS_user",
                table: "USER_ROLE_ASSIGNMENTS",
                column: "user_id",
                principalTable: "USERS",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
