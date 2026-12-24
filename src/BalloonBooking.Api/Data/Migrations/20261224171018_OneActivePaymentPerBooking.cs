using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BalloonBooking.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class OneActivePaymentPerBooking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_payments_booking_id_active",
                table: "payments",
                column: "booking_id",
                unique: true,
                filter: "status IN ('pending', 'succeeded')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_payments_booking_id_active",
                table: "payments");
        }
    }
}
