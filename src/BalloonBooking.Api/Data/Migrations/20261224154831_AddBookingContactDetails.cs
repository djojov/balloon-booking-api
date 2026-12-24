using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BalloonBooking.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingContactDetails : Migration
    {
        /// <inheritdoc />
        // Edited by hand. The generated version added the columns as NOT NULL with defaultValue "",
        // which would leave existing bookings with empty contact details.
        // Instead: add them as nullable, copy the customer's details, then make them NOT NULL.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "contact_first_name",
                table: "bookings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_last_name",
                table: "bookings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "contact_phone_number",
                table: "bookings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE bookings b
                SET contact_first_name = c.first_name,
                    contact_last_name = c.last_name,
                    contact_phone_number = c.phone_number
                FROM customers c
                WHERE c.id = b.customer_id;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "contact_first_name",
                table: "bookings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "contact_last_name",
                table: "bookings",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "contact_phone_number",
                table: "bookings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "contact_first_name",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "contact_last_name",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "contact_phone_number",
                table: "bookings");
        }
    }
}
