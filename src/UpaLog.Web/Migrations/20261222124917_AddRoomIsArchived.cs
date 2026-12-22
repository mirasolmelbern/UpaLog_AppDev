using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UpaLog.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomIsArchived : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Rooms_PropertyId_RoomNumber",
                table: "Rooms");

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Rooms",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_PropertyId_RoomNumber",
                table: "Rooms",
                columns: new[] { "PropertyId", "RoomNumber" },
                unique: true,
                filter: "\"IsArchived\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Rooms_PropertyId_RoomNumber",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Rooms");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_PropertyId_RoomNumber",
                table: "Rooms",
                columns: new[] { "PropertyId", "RoomNumber" },
                unique: true);
        }
    }
}
