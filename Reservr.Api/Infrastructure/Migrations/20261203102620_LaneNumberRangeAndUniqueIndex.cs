using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reservr.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LaneNumberRangeAndUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_lanes_number_positive",
                table: "lanes");

            migrationBuilder.CreateIndex(
                name: "ux_lanes_number",
                table: "lanes",
                column: "number",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_lanes_number_range",
                table: "lanes",
                sql: "number BETWEEN 1 AND 999");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_lanes_number",
                table: "lanes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_lanes_number_range",
                table: "lanes");

            migrationBuilder.AddCheckConstraint(
                name: "ck_lanes_number_positive",
                table: "lanes",
                sql: "number > 0");
        }
    }
}
