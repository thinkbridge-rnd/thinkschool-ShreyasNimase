using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuotesApi.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddCollectionItemQuoteForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_CollectionItem_QuoteId",
                table: "CollectionItem",
                column: "QuoteId");

            migrationBuilder.AddForeignKey(
                name: "FK_CollectionItem_Quotes_QuoteId",
                table: "CollectionItem",
                column: "QuoteId",
                principalTable: "Quotes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CollectionItem_Quotes_QuoteId",
                table: "CollectionItem");

            migrationBuilder.DropIndex(
                name: "IX_CollectionItem_QuoteId",
                table: "CollectionItem");
        }
    }
}
