using LogAuth.Client.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LogAuth.Client.Data.Migrations;

[DbContext(typeof(AuthDbContext))]
[Migration("20261127163400_AddDatabaseAuthLogs")]
public partial class AddDatabaseAuthLogs : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "auth_audit_logs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                event_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_auth_audit_logs", x => x.id));

        migrationBuilder.CreateTable(
            name: "auth_error_logs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: true),
                operation = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                exception_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_auth_error_logs", x => x.id));

        migrationBuilder.CreateIndex(
            name: "IX_auth_audit_logs_occurred_at",
            table: "auth_audit_logs",
            column: "occurred_at");
        migrationBuilder.CreateIndex(
            name: "IX_auth_audit_logs_user_id_occurred_at",
            table: "auth_audit_logs",
            columns: new[] { "user_id", "occurred_at" });
        migrationBuilder.CreateIndex(
            name: "IX_auth_error_logs_occurred_at",
            table: "auth_error_logs",
            column: "occurred_at");
        migrationBuilder.CreateIndex(
            name: "IX_auth_error_logs_user_id_occurred_at",
            table: "auth_error_logs",
            columns: new[] { "user_id", "occurred_at" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "auth_audit_logs");
        migrationBuilder.DropTable(name: "auth_error_logs");
    }
}
