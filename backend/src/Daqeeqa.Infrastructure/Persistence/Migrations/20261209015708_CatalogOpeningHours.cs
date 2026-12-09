using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Daqeeqa.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CatalogOpeningHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                schema: "catalog",
                table: "restaurants",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "restaurant_opening_intervals",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<int>(type: "integer", nullable: false),
                    StartMinute = table.Column<int>(type: "integer", nullable: false),
                    EndMinute = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_restaurant_opening_intervals", x => x.Id);
                    table.CheckConstraint("ck_restaurant_hours_day", "\"Day\" BETWEEN 0 AND 6");
                    table.CheckConstraint("ck_restaurant_hours_range", "\"StartMinute\" BETWEEN 0 AND 1439 AND \"EndMinute\" BETWEEN 0 AND 1440 AND \"StartMinute\" <> \"EndMinute\"");
                    table.ForeignKey(
                        name: "FK_restaurant_opening_intervals_restaurants_RestaurantId",
                        column: x => x.RestaurantId,
                        principalSchema: "catalog",
                        principalTable: "restaurants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_restaurant_opening_intervals_RestaurantId_Day_StartMinute",
                schema: "catalog",
                table: "restaurant_opening_intervals",
                columns: new[] { "RestaurantId", "Day", "StartMinute" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "restaurant_opening_intervals",
                schema: "catalog");

            migrationBuilder.DropColumn(
                name: "Address",
                schema: "catalog",
                table: "restaurants");
        }
    }
}
