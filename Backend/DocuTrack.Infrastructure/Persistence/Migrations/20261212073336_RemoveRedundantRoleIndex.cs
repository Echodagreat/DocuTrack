using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocuTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveRedundantRoleIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ScopeKeyEnforcement introduced the composite
            // IX_USER_ROLE_ASSIGNMENTS_role_id_assignment_scope index but did not remove the
            // older single-column role index from InitialCreate. The current EF model no
            // longer describes that older index, so remove it where it still exists.
            migrationBuilder.Sql(
                @"IF EXISTS
                  (
                      SELECT 1
                      FROM sys.indexes
                      WHERE name = N'IX_USER_ROLE_ASSIGNMENTS_role_id'
                        AND object_id = OBJECT_ID(N'dbo.USER_ROLE_ASSIGNMENTS')
                  )
                  BEGIN
                      DROP INDEX [IX_USER_ROLE_ASSIGNMENTS_role_id]
                      ON [dbo].[USER_ROLE_ASSIGNMENTS];
                  END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Deliberately empty. Rolling back ScopeKeyEnforcement already recreates
            // IX_USER_ROLE_ASSIGNMENTS_role_id as part of restoring that migration's
            // older schema. Recreating it here as well would cause a duplicate-index
            // failure when the rollback continues to the previous migration.
        }
    }
}
