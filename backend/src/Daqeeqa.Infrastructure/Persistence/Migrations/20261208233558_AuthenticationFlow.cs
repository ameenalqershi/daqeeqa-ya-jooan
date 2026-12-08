using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AuthenticationFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StaffPasswordHash",
                schema: "identity",
                table: "users",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsVerified",
                schema: "identity",
                table: "otp_challenges",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RegistrationDigest",
                schema: "identity",
                table: "otp_challenges",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RegistrationExpiresAt",
                schema: "identity",
                table: "otp_challenges",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RegistrationUsedAt",
                schema: "identity",
                table: "otp_challenges",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StaffCredentialDigest",
                schema: "identity",
                table: "otp_challenges",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StaffUserId",
                schema: "identity",
                table: "otp_challenges",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_RegistrationDigest",
                schema: "identity",
                table: "otp_challenges",
                column: "RegistrationDigest",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_StaffUserId",
                schema: "identity",
                table: "otp_challenges",
                column: "StaffUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_otp_challenges_users_StaffUserId",
                schema: "identity",
                table: "otp_challenges",
                column: "StaffUserId",
                principalSchema: "identity",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("""
                INSERT INTO identity.roles ("Id", "Code", "Name")
                VALUES ('d1b074b0-4e12-4f19-8d88-c7ba30a10a01', 'customer', 'Customer')
                ON CONFLICT ("Code") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_otp_challenges_users_StaffUserId",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropIndex(
                name: "IX_otp_challenges_RegistrationDigest",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropIndex(
                name: "IX_otp_challenges_StaffUserId",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "StaffPasswordHash",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "IsVerified",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "RegistrationDigest",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "RegistrationExpiresAt",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "RegistrationUsedAt",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "StaffCredentialDigest",
                schema: "identity",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "StaffUserId",
                schema: "identity",
                table: "otp_challenges");
        }
    }
}
