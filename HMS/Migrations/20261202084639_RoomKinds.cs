using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HMS.Migrations
{
    /// <inheritdoc />
    public partial class RoomKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HotelRoomImages_Rooms_HotelRoomId",
                table: "HotelRoomImages");

            migrationBuilder.DropIndex(
                name: "IX_HotelRoomImages_HotelRoomId",
                table: "HotelRoomImages");

            migrationBuilder.DropColumn(
                name: "HotelRoomId",
                table: "HotelRoomImages");

            migrationBuilder.AlterColumn<int>(
                name: "ventilationType",
                table: "Rooms",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "RoomNumber",
                table: "Rooms",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<int>(
                name: "BedCount",
                table: "Rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChairCount",
                table: "Rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GuestCapacity",
                table: "Rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Rooms",
                type: "bit",
                nullable: false,
                defaultValue: true); // existing rooms stay usable

            migrationBuilder.AddColumn<int>(
                name: "LedScreen",
                table: "Rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Projector",
                table: "Rooms",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoomKind",
                table: "Rooms",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Room");

            migrationBuilder.AddColumn<int>(
                name: "TableCount",
                table: "Rooms",
                type: "int",
                nullable: true);

            // Keep existing data: give old rows the right kind (from Category) and keep their bed count.
            // Category: 0 = Bedroom, 1 = MeetingRoom, 2 = HallRoom
            migrationBuilder.Sql(@"
UPDATE Rooms SET RoomKind = CASE Category
        WHEN 0 THEN 'BedRoom'
        WHEN 1 THEN 'MeetingHall'
        WHEN 2 THEN 'PartyHall'
        ELSE 'Room' END;
UPDATE Rooms SET BedCount = NoOfBeds WHERE Category = 0;");

            migrationBuilder.DropColumn(
                name: "NoOfBeds",
                table: "Rooms");

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_RoomNumber",
                table: "Rooms",
                column: "RoomNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HotelRoomImages_RoomId",
                table: "HotelRoomImages",
                column: "RoomId");

            migrationBuilder.AddForeignKey(
                name: "FK_HotelRoomImages_Rooms_RoomId",
                table: "HotelRoomImages",
                column: "RoomId",
                principalTable: "Rooms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_HotelRoomImages_Rooms_RoomId",
                table: "HotelRoomImages");

            migrationBuilder.DropIndex(
                name: "IX_Rooms_RoomNumber",
                table: "Rooms");

            migrationBuilder.DropIndex(
                name: "IX_HotelRoomImages_RoomId",
                table: "HotelRoomImages");

            migrationBuilder.DropColumn(
                name: "BedCount",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "ChairCount",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "GuestCapacity",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "LedScreen",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "Projector",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "RoomKind",
                table: "Rooms");

            migrationBuilder.DropColumn(
                name: "TableCount",
                table: "Rooms");

            migrationBuilder.AlterColumn<int>(
                name: "ventilationType",
                table: "Rooms",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "RoomNumber",
                table: "Rooms",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddColumn<int>(
                name: "NoOfBeds",
                table: "Rooms",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "HotelRoomId",
                table: "HotelRoomImages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_HotelRoomImages_HotelRoomId",
                table: "HotelRoomImages",
                column: "HotelRoomId");

            migrationBuilder.AddForeignKey(
                name: "FK_HotelRoomImages_Rooms_HotelRoomId",
                table: "HotelRoomImages",
                column: "HotelRoomId",
                principalTable: "Rooms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
