using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LinkedInChat.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Chats_AccountId",
                table: "Chats");

            migrationBuilder.CreateTable(
                name: "Customers",
                columns: table => new
                {
                    ProviderId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    PictureUrl = table.Column<string>(type: "text", nullable: true),
                    Headline = table.Column<string>(type: "text", nullable: true),
                    Position = table.Column<string>(type: "text", nullable: true),
                    Company = table.Column<string>(type: "text", nullable: true),
                    ProfileSyncedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ProfileAccountId = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Customers", x => x.ProviderId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Chats_AccountId_LastMessageAt",
                table: "Chats",
                columns: new[] { "AccountId", "LastMessageAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_Chats_CustomerProviderId",
                table: "Chats",
                column: "CustomerProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_ProfileAccountId_ProfileSyncedAt",
                table: "Customers",
                columns: new[] { "ProfileAccountId", "ProfileSyncedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_ProfileSyncedAt",
                table: "Customers",
                column: "ProfileSyncedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Chats_AccountId_LastMessageAt",
                table: "Chats");

            migrationBuilder.DropIndex(
                name: "IX_Chats_CustomerProviderId",
                table: "Chats");

            migrationBuilder.CreateIndex(
                name: "IX_Chats_AccountId",
                table: "Chats",
                column: "AccountId");
        }
    }
}
