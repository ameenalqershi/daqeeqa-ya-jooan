using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CourierEnrollmentPurpose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsCourierEnrollment",
                schema: "identity",
                table: "otp_challenges",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsCourierEnrollment",
                schema: "identity",
                table: "otp_challenges");
        }
    }
}
