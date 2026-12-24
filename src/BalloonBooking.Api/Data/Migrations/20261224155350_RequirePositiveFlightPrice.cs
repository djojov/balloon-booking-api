using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BalloonBooking.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class RequirePositiveFlightPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_flights_price",
                table: "flights");

            migrationBuilder.AddCheckConstraint(
                name: "ck_flights_price",
                table: "flights",
                sql: "price > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_flights_price",
                table: "flights");

            migrationBuilder.AddCheckConstraint(
                name: "ck_flights_price",
                table: "flights",
                sql: "price >= 0");
        }
    }
}
