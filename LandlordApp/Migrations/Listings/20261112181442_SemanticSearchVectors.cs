using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lander.Migrations.Listings;

/// <inheritdoc />
public partial class SemanticSearchVectors : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DescriptionEmbedding",
            schema: "Listings",
            table: "Apartments");

        migrationBuilder.AddColumn<byte[]>(
            name: "DescriptionVector",
            schema: "Listings",
            table: "Apartments",
            type: "varbinary(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "EmbeddingModel",
            schema: "Listings",
            table: "Apartments",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "DescriptionVector",
            schema: "Listings",
            table: "Apartments");

        migrationBuilder.DropColumn(
            name: "EmbeddingModel",
            schema: "Listings",
            table: "Apartments");

        migrationBuilder.AddColumn<string>(
            name: "DescriptionEmbedding",
            schema: "Listings",
            table: "Apartments",
            type: "nvarchar(max)",
            nullable: true);
    }
}
