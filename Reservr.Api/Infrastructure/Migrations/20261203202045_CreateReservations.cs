using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Reservr.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CreateReservations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    customer_phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    customer_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservations", x => x.id);
                    table.CheckConstraint("ck_reservations_customer_email_not_empty", "length(customer_email) > 0");
                    table.CheckConstraint("ck_reservations_customer_name_not_empty", "length(customer_name) > 0");
                    table.CheckConstraint("ck_reservations_customer_phone_not_empty", "length(customer_phone) > 0");
                    table.CheckConstraint("ck_reservations_note_not_empty", "length(note) > 0");
                });

            migrationBuilder.CreateTable(
                name: "lane_bookings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lane_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lane_bookings", x => x.id);
                    table.CheckConstraint("ck_lane_bookings_grid", "mod(extract(epoch FROM start), 1800) = 0 AND mod(extract(epoch FROM \"end\"), 1800) = 0");
                    table.CheckConstraint("ck_lane_bookings_length", "\"end\" - start BETWEEN interval '60 minutes' AND interval '240 minutes'");
                    table.ForeignKey(
                        name: "FK_lane_bookings_lanes_lane_id",
                        column: x => x.lane_id,
                        principalTable: "lanes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_lane_bookings_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lane_bookings_lane_id",
                table: "lane_bookings",
                column: "lane_id");

            migrationBuilder.CreateIndex(
                name: "IX_lane_bookings_reservation_id",
                table: "lane_bookings",
                column: "reservation_id");

            // No two lane bookings on one lane overlap: half-open ranges [start, end), so
            // back-to-back lane bookings are allowed. Only the database can enforce this
            // under concurrent requests; btree_gist lets the GiST index compare uuids.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
            migrationBuilder.Sql(
                """
                ALTER TABLE lane_bookings ADD CONSTRAINT ex_lane_bookings_no_conflict
                EXCLUDE USING gist (lane_id WITH =, tstzrange(start, "end", '[)') WITH &&);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE lane_bookings DROP CONSTRAINT ex_lane_bookings_no_conflict;");

            migrationBuilder.DropTable(
                name: "lane_bookings");

            migrationBuilder.DropTable(
                name: "reservations");
        }
    }
}
