using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reservr.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CreateLaneOutages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lane_outages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lane_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lane_outages", x => x.id);
                    table.CheckConstraint("ck_lane_outages_end_after_start", "\"end\" > start");
                    table.CheckConstraint("ck_lane_outages_grid", "mod(extract(epoch FROM start), 1800) = 0 AND mod(extract(epoch FROM \"end\"), 1800) = 0");
                    table.ForeignKey(
                        name: "FK_lane_outages_lanes_lane_id",
                        column: x => x.lane_id,
                        principalTable: "lanes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lane_outages_lane_id",
                table: "lane_outages",
                column: "lane_id");

            // No two lane outages of one lane overlap: half-open ranges [start, end), so
            // back-to-back lane outages are allowed. Only the database can enforce this
            // under concurrent requests; btree_gist (created with the lane bookings) lets
            // the GiST index compare uuids.
            migrationBuilder.Sql(
                """
                ALTER TABLE lane_outages ADD CONSTRAINT ex_lane_outages_no_overlap
                EXCLUDE USING gist (lane_id WITH =, tstzrange(start, "end", '[)') WITH &&);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lane_outages");
        }
    }
}
