using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lander.Migrations.Users;

/// <inheritdoc />
public partial class AddUserChatBackground : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ChatBackground",
            schema: "UsersRoles",
            table: "Users",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ChatBackground",
            schema: "UsersRoles",
            table: "Users");
    }
}
