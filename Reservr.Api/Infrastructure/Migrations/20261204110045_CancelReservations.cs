using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reservr.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CancelReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_cancelled",
                table: "reservations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_cancelled",
                table: "lane_bookings",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Lane bookings of cancelled reservations no longer occupy their lanes, so the
            // constraint that prevents conflicts leaves them out.
            migrationBuilder.Sql("ALTER TABLE lane_bookings DROP CONSTRAINT ex_lane_bookings_no_conflict;");
            migrationBuilder.Sql(
                """
                ALTER TABLE lane_bookings ADD CONSTRAINT ex_lane_bookings_no_conflict
                EXCLUDE USING gist (lane_id WITH =, tstzrange(start, "end", '[)') WITH &&)
                WHERE (NOT is_cancelled);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Fails when a cancelled lane booking overlaps another one, which the old constraint forbids.
            migrationBuilder.Sql("ALTER TABLE lane_bookings DROP CONSTRAINT ex_lane_bookings_no_conflict;");
            migrationBuilder.Sql(
                """
                ALTER TABLE lane_bookings ADD CONSTRAINT ex_lane_bookings_no_conflict
                EXCLUDE USING gist (lane_id WITH =, tstzrange(start, "end", '[)') WITH &&);
                """);

            migrationBuilder.DropColumn(
                name: "is_cancelled",
                table: "reservations");

            migrationBuilder.DropColumn(
                name: "is_cancelled",
                table: "lane_bookings");
        }
    }
}
