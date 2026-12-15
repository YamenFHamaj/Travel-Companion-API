using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TravelCompanion.Infrastructure.Persistence;

#nullable disable

namespace TravelCompanion.Infrastructure.Migrations;

/// <summary>Starts privacy-safe activity tracking. It intentionally does not backfill historical activity.</summary>
[DbContext(typeof(AppDbContext))]
[Migration("20261215133000_AddPlatformAnalytics")]
public partial class AddPlatformAnalytics : Migration
{
    private static readonly string[] UserOccurredIndex = ["UserId", "OccurredAtUtc"];
    private static readonly string[] EventOccurredIndex = ["EventType", "OccurredAtUtc"];
    private static readonly string[] EntityOccurredIndex = ["EntityType", "EntityId", "OccurredAtUtc"];

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "activity_events",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                EventType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                EntityType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                EntityId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                MetadataJson = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_activity_events", x => x.Id));

        migrationBuilder.CreateIndex(name: "IX_activity_events_UserId_OccurredAtUtc", table: "activity_events", columns: UserOccurredIndex);
        migrationBuilder.CreateIndex(name: "IX_activity_events_EventType_OccurredAtUtc", table: "activity_events", columns: EventOccurredIndex);
        migrationBuilder.CreateIndex(name: "IX_activity_events_EntityType_EntityId_OccurredAtUtc", table: "activity_events", columns: EntityOccurredIndex);
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "activity_events");
}
