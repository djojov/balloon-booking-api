using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BalloonBooking.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewProfileExternalId : Migration
    {
        /// <inheritdoc />
        // Edited by hand. The generated version added the column as NOT NULL with
        // defaultValue "", which gives every existing profile the same ('trustpilot', '')
        // and makes the unique index below fail on any database that already has rows.
        // Instead: add the column as nullable, fill existing rows, then make it NOT NULL.
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "external_id",
                table: "review_profiles",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            // A migration can't ask the provider for the real ids, so existing rows get a
            // unique placeholder. The provider doesn't know it, so their reviews show as
            // "unavailable" until the real id is filled in. A fresh database is seeded with real ids.
            migrationBuilder.Sql(
                "UPDATE review_profiles SET external_id = 'unresolved-' || id WHERE external_id IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "external_id",
                table: "review_profiles",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_review_profiles_source_external_id",
                table: "review_profiles",
                columns: new[] { "source", "external_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_review_profiles_source_external_id",
                table: "review_profiles");

            migrationBuilder.DropColumn(
                name: "external_id",
                table: "review_profiles");
        }
    }
}
