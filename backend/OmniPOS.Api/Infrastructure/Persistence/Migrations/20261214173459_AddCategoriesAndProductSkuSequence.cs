using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OmniPOS.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoriesAndProductSkuSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "ProductSkuSeq",
                startValue: 1011L);

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.Sql(@"
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Categories_Name_Lower""
                ON ""Categories"" (lower(""Name""));
            ");

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "Products",
                type: "uuid",
                nullable: true);

            // Migrar categorías existentes en Products hacia Categories y sincronizar la secuencia de SKU
            migrationBuilder.Sql(@"
                INSERT INTO ""Categories"" (""Id"", ""Name"", ""IsActive"", ""CreatedAt"")
                SELECT DISTINCT ON (lower(cat_name))
                    (substr(md5(lower(cat_name)), 1, 8) || '-' ||
                     substr(md5(lower(cat_name)), 9, 4) || '-' ||
                     substr(md5(lower(cat_name)), 13, 4) || '-' ||
                     substr(md5(lower(cat_name)), 17, 4) || '-' ||
                     substr(md5(lower(cat_name)), 21, 12))::uuid,
                    cat_name,
                    TRUE,
                    NOW()
                FROM (
                    SELECT COALESCE(NULLIF(trim(""Category""), ''), 'General') AS cat_name
                    FROM ""Products""
                ) sub
                ORDER BY lower(cat_name), cat_name
                ON CONFLICT DO NOTHING;

                UPDATE ""Products"" p
                SET ""CategoryId"" = c.""Id""
                FROM ""Categories"" c
                WHERE lower(c.""Name"") = lower(COALESCE(NULLIF(trim(p.""Category""), ''), 'General'))
                  AND p.""CategoryId"" IS NULL;

                SELECT setval(
                    '""ProductSkuSeq""',
                    GREATEST(
                        1010,
                        COALESCE(
                            (SELECT MAX(substring(""Sku"" FROM 5)::bigint)
                             FROM ""Products""
                             WHERE ""Sku"" ~ '^SKU-[0-9]+$'),
                            0
                        )
                    ),
                    true
                );
            ");

            migrationBuilder.AlterColumn<Guid>(
                name: "CategoryId",
                table: "Products",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropIndex(
                name: "IX_Products_Category",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Products");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Products",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(@"
                UPDATE ""Products"" p
                SET ""Category"" = c.""Name""
                FROM ""Categories"" c
                WHERE c.""Id"" = p.""CategoryId"";
            ");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Category",
                table: "Products",
                column: "Category");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_CategoryId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Products");

            migrationBuilder.DropTable(
                name: "Categories");

            migrationBuilder.DropSequence(
                name: "ProductSkuSeq");
        }
    }
}
