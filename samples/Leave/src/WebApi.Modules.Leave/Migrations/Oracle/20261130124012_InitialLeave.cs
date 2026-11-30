using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Leave.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class InitialLeave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "leave_commands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CommandId = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    RequestHash = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Response = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    AppliedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_commands", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_occurrences",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    RequestId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Event = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    RunId = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_occurrences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_requests",
                columns: table => new
                {
                    Id = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Department = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    RequestedBy = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    RequestedByActor = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: true),
                    Approver = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    From = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    To = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Reason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    State = table.Column<string>(type: "NVARCHAR2(16)", maxLength: 16, nullable: false),
                    Version = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    RunId = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: true),
                    DecidedBy = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: true),
                    DecisionNote = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_requests", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_leave_commands_TenantId",
                table: "leave_commands",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_commands_TenantId_CommandId",
                table: "leave_commands",
                columns: new[] { "TenantId", "CommandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_integration_inbox_ProcessedAt",
                table: "leave_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_leave_integration_outbox_SentAt_OccurredAt",
                table: "leave_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_leave_occurrences_TenantId",
                table: "leave_occurrences",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_TenantId",
                table: "leave_requests",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_TenantId_RequestedBy",
                table: "leave_requests",
                columns: new[] { "TenantId", "RequestedBy" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "leave_commands");

            migrationBuilder.DropTable(
                name: "leave_integration_inbox");

            migrationBuilder.DropTable(
                name: "leave_integration_outbox");

            migrationBuilder.DropTable(
                name: "leave_occurrences");

            migrationBuilder.DropTable(
                name: "leave_requests");
        }
    }
}
