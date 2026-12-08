using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class StaffLoginThrottle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "staff_login_attempts",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    SubjectDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_staff_login_attempts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_staff_login_attempts_CreatedAt",
                schema: "identity",
                table: "staff_login_attempts",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_staff_login_attempts_SubjectDigest_CreatedAt",
                schema: "identity",
                table: "staff_login_attempts",
                columns: new[] { "SubjectDigest", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "staff_login_attempts",
                schema: "identity");
        }
    }
}
