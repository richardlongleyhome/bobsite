using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BobSite.Data.Migrations
{
    /// <inheritdoc />
    public partial class BackgroundVideo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BackgroundMode",
                table: "SitePages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "BackgroundPhonePicture",
                table: "SitePages",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BackgroundPicture",
                table: "SitePages",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BackgroundVideo",
                table: "SitePages",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BackgroundDefault",
                table: "Bands",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "BackgroundVideo",
                table: "Bands",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BackgroundMode",
                table: "SitePages");

            migrationBuilder.DropColumn(
                name: "BackgroundPhonePicture",
                table: "SitePages");

            migrationBuilder.DropColumn(
                name: "BackgroundPicture",
                table: "SitePages");

            migrationBuilder.DropColumn(
                name: "BackgroundVideo",
                table: "SitePages");

            migrationBuilder.DropColumn(
                name: "BackgroundDefault",
                table: "Bands");

            migrationBuilder.DropColumn(
                name: "BackgroundVideo",
                table: "Bands");
        }
    }
}
