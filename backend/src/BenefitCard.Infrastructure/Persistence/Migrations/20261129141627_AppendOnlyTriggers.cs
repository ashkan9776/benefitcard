using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BenefitCard.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppendOnlyTriggers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Defense in depth: even a compromised application account cannot rewrite history through normal DML.
            migrationBuilder.Sql(@"CREATE TRIGGER [dbo].[TR_AuditLogs_AppendOnly] ON [dbo].[AuditLogs]
INSTEAD OF UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    THROW 51000, 'AuditLogs is append-only.', 1;
END");
            migrationBuilder.Sql(@"CREATE TRIGGER [dbo].[TR_CardTransactions_Immutable] ON [dbo].[CardTransactions]
INSTEAD OF UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    THROW 51001, 'CardTransactions are immutable; post an Adjustment instead.', 1;
END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_AuditLogs_AppendOnly]");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS [dbo].[TR_CardTransactions_Immutable]");
        }
    }
}
