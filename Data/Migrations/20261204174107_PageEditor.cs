using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BobSite.Data.Migrations
{
    /// <inheritdoc />
    public partial class PageEditor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EntrySort",
                table: "SitePages",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MediaFiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BandId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Width = table.Column<int>(type: "int", nullable: false),
                    Height = table.Column<int>(type: "int", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    UploadedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MediaFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MediaFiles_Bands_BandId",
                        column: x => x.BandId,
                        principalTable: "Bands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PageEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BandId = table.Column<int>(type: "int", nullable: false),
                    PageKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    PostedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LayoutJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PageEntries_Bands_BandId",
                        column: x => x.BandId,
                        principalTable: "Bands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PageEntryTexts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BandId = table.Column<int>(type: "int", nullable: false),
                    EntryId = table.Column<int>(type: "int", nullable: false),
                    Culture = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ContentJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IsMachineTranslated = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PageEntryTexts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PageEntryTexts_PageEntries_EntryId",
                        column: x => x.EntryId,
                        principalTable: "PageEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MediaFiles_BandId_FileName",
                table: "MediaFiles",
                columns: new[] { "BandId", "FileName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PageEntries_BandId_PageKey_SortOrder",
                table: "PageEntries",
                columns: new[] { "BandId", "PageKey", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_PageEntryTexts_EntryId_Culture",
                table: "PageEntryTexts",
                columns: new[] { "EntryId", "Culture" },
                unique: true);

            // Move each page's existing body text into a first entry (one row, one text item),
            // in every language, before the old column is dropped. The Phase 1 placeholder text is skipped.
            // Upcoming/Past no longer own entries (they list Live Shows' entries), so their bodies aren't moved.
            migrationBuilder.Sql("""
                INSERT INTO PageEntries (BandId, PageKey, SortOrder, PostedDate, ExpiryDate, LayoutJson, CreatedUtc, UpdatedUtc)
                SELECT c.BandId, c.PageKey, 0, CAST(c.UpdatedUtc AS date), NULL,
                       N'{"rows":[{"id":"r1","format":"one","items":[{"id":"i1","type":"text"}]}]}',
                       SYSUTCDATETIME(), c.UpdatedUtc
                FROM PageContents c
                JOIN Bands b ON b.Id = c.BandId AND c.Culture = b.DefaultCulture
                WHERE c.BodyHtml <> N'' AND c.BodyHtml <> N'<p>Content coming soon.</p>'
                  AND c.PageKey NOT IN (N'Live', N'LiveUpcoming', N'LivePast', N'Shop');

                INSERT INTO PageEntryTexts (BandId, EntryId, Culture, ContentJson, IsMachineTranslated, UpdatedUtc)
                SELECT c.BandId, e.Id, c.Culture,
                       N'{"i1":"' + STRING_ESCAPE(c.BodyHtml, 'json') + N'"}',
                       c.IsMachineTranslated, c.UpdatedUtc
                FROM PageContents c
                JOIN PageEntries e ON e.BandId = c.BandId AND e.PageKey = c.PageKey
                WHERE c.BodyHtml <> N'';
                """);

            migrationBuilder.DropColumn(
                name: "BodyHtml",
                table: "PageContents");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MediaFiles");

            migrationBuilder.DropTable(
                name: "PageEntryTexts");

            migrationBuilder.DropTable(
                name: "PageEntries");

            migrationBuilder.DropColumn(
                name: "EntrySort",
                table: "SitePages");

            migrationBuilder.AddColumn<string>(
                name: "BodyHtml",
                table: "PageContents",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}
