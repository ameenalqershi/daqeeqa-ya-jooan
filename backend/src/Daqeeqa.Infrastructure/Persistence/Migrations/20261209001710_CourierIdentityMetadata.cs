using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CourierIdentityMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MaskedIdentityNumber",
                schema: "identity",
                table: "courier_profiles",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProtectedIdentityNumber",
                schema: "identity",
                table: "courier_profiles",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaskedIdentityNumber",
                schema: "identity",
                table: "courier_profiles");

            migrationBuilder.DropColumn(
                name: "ProtectedIdentityNumber",
                schema: "identity",
                table: "courier_profiles");
        }
    }
}
