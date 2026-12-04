using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BobSite.Data.Migrations
{
    /// <inheritdoc />
    public partial class SocialIcons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "SocialLinks",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000);

            migrationBuilder.AddColumn<bool>(
                name: "IsVisible",
                table: "SocialLinks",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Links saved before this change were all shown.
            migrationBuilder.Sql("UPDATE SocialLinks SET IsVisible = 1;");

            // The Social Media page is gone: its icons are now in the footer of every page.
            migrationBuilder.Sql("""
                DELETE t FROM PageEntryTexts t INNER JOIN PageEntries e ON e.Id = t.EntryId WHERE e.PageKey = N'Social';
                DELETE FROM PageEntries WHERE PageKey = N'Social';
                DELETE FROM PageContents WHERE PageKey = N'Social';
                DELETE FROM SitePages WHERE PageKey = N'Social';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsVisible",
                table: "SocialLinks");

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "SocialLinks",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);
        }
    }
}
