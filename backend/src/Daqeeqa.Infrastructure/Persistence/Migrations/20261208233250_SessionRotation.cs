using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SessionRotation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AccessExpiresAt",
                schema: "identity",
                table: "sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AccessTokenHash",
                schema: "identity",
                table: "sessions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Audience",
                schema: "identity",
                table: "sessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FamilyId",
                schema: "identity",
                table: "sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RotatedAt",
                schema: "identity",
                table: "sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_sessions_AccessTokenHash",
                schema: "identity",
                table: "sessions",
                column: "AccessTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sessions_FamilyId",
                schema: "identity",
                table: "sessions",
                column: "FamilyId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_sessions_AccessTokenHash",
                schema: "identity",
                table: "sessions");

            migrationBuilder.DropIndex(
                name: "IX_sessions_FamilyId",
                schema: "identity",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "AccessExpiresAt",
                schema: "identity",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "AccessTokenHash",
                schema: "identity",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "Audience",
                schema: "identity",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "FamilyId",
                schema: "identity",
                table: "sessions");

            migrationBuilder.DropColumn(
                name: "RotatedAt",
                schema: "identity",
                table: "sessions");
        }
    }
}
