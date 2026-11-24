using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lander.Migrations.Listings
{
    /// <inheritdoc />
    public partial class AddRoommateWantedSeeker : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RoommateSoughtByUserId",
                schema: "Listings",
                table: "Apartments",
                type: "int",
                nullable: true);

            // Notices already up were put up by the landlord.
            migrationBuilder.Sql(
                "UPDATE [Listings].[Apartments] " +
                "SET [RoommateSoughtByUserId] = [LandlordId] " +
                "WHERE [IsLookingForRoommate] = 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RoommateSoughtByUserId",
                schema: "Listings",
                table: "Apartments");
        }
    }
}
