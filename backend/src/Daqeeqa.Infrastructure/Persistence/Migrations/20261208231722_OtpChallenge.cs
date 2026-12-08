using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OtpChallenge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "otp_challenges",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    Phone = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    Audience = table.Column<int>(type: "integer", nullable: false),
                    CodeDigest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_otp_challenges", x => x.Id);
                    table.CheckConstraint("ck_otp_attempts", "\"FailedAttempts\" BETWEEN 0 AND 5");
                    table.CheckConstraint("ck_otp_audience", "\"Audience\" IN (1, 2, 3)");
                    table.CheckConstraint("ck_otp_expiry", "\"ExpiresAt\" > \"CreatedAt\"");
                });

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_ExpiresAt",
                schema: "identity",
                table: "otp_challenges",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_Phone_Audience_CreatedAt",
                schema: "identity",
                table: "otp_challenges",
                columns: new[] { "Phone", "Audience", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "otp_challenges",
                schema: "identity");
        }
    }
}
