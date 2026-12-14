using System;
using Microsoft.EntityFrameworkCore.Migrations;

#pragma warning disable CA1861 // EF-generated migration arrays are required by MigrationBuilder.

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLocalization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "localization_languages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NativeName = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_localization_languages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "localization_resources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Namespace = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ResourceKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    TranslationValue = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_localization_resources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "localization_versions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    BundleJson = table.Column<string>(type: "jsonb", nullable: false),
                    PublishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_localization_versions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_localization_languages_Code",
                table: "localization_languages",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_localization_resources_LanguageCode_Namespace_ResourceKey",
                table: "localization_resources",
                columns: new[] { "LanguageCode", "Namespace", "ResourceKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_localization_versions_LanguageCode_IsPublished_Version",
                table: "localization_versions",
                columns: new[] { "LanguageCode", "IsPublished", "Version" });

            migrationBuilder.CreateIndex(
                name: "IX_localization_versions_LanguageCode_Version",
                table: "localization_versions",
                columns: new[] { "LanguageCode", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "localization_languages");

            migrationBuilder.DropTable(
                name: "localization_resources");

            migrationBuilder.DropTable(
                name: "localization_versions");
        }
    }
}
#pragma warning restore CA1861
