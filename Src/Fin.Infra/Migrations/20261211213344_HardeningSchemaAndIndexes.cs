using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fin.Infra.Migrations
{
    /// <inheritdoc />
    public partial class HardeningSchemaAndIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Remoção idempotente de constraints/índices/coluna sombra para compatibilidade com bancos criados antes do InitialSyncMigration
            migrationBuilder.Sql(@"
                ALTER TABLE ""CorCategoriaUsuarios"" DROP CONSTRAINT IF EXISTS ""FK_CorCategoriaUsuarios_Cor_CorId"";
                ALTER TABLE ""IconeCategoriaUsuarios"" DROP CONSTRAINT IF EXISTS ""FK_IconeCategoriaUsuarios_Icon_IconId"";
                ALTER TABLE ""Transactions"" DROP CONSTRAINT IF EXISTS ""FK_Transactions_Categories_CategoriaId"";
                ALTER TABLE ""Transactions"" DROP CONSTRAINT IF EXISTS ""FK_Transactions_Transactions_ParentTransactionId"";
                ALTER TABLE ""Transactions"" DROP CONSTRAINT IF EXISTS ""FK_Transactions_Usuarios_UsuarioId"";
                ALTER TABLE ""Transactions"" DROP CONSTRAINT IF EXISTS ""FK_Transactions_Usuario_UsuarioId"";
                ALTER TABLE ""Transactions"" DROP CONSTRAINT IF EXISTS ""FK_Transactions_Usuarios_UserId"";
                ALTER TABLE ""Categories"" DROP CONSTRAINT IF EXISTS ""FK_Categories_Usuarios_UserId"";
                DROP INDEX IF EXISTS ""IX_Transactions_UsuarioId"";
                ALTER TABLE ""IconeCategoriaUsuarios"" DROP CONSTRAINT IF EXISTS ""PK_IconeCategoriaUsuarios"";
                ALTER TABLE ""CorCategoriaUsuarios"" DROP CONSTRAINT IF EXISTS ""PK_CorCategoriaUsuarios"";
                ALTER TABLE ""Transactions"" DROP COLUMN IF EXISTS ""UsuarioId"" CASCADE;
            ");

            // Saneamento defensivo idempotente antes de aplicar novas PKs, FKs e limites de tamanho
            migrationBuilder.Sql(@"
                DELETE FROM ""CorCategoriaUsuarios"" a
                USING ""CorCategoriaUsuarios"" b
                WHERE a.ctid < b.ctid
                  AND a.""UserId"" = b.""UserId""
                  AND a.""CategoriaId"" = b.""CategoriaId"";

                DELETE FROM ""IconeCategoriaUsuarios"" a
                USING ""IconeCategoriaUsuarios"" b
                WHERE a.ctid < b.ctid
                  AND a.""UserId"" = b.""UserId""
                  AND a.""CategoriaId"" = b.""CategoriaId"";

                UPDATE ""Categories""
                SET ""UserId"" = NULL
                WHERE ""IsDefault"" = TRUE
                  AND (""UserId"" = '' OR (""UserId"" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM ""Usuarios"" u WHERE u.""Id"" = ""Categories"".""UserId"")));

                DELETE FROM ""Categories"" c
                WHERE c.""IsDefault"" = FALSE
                  AND (c.""UserId"" IS NULL OR NOT EXISTS (SELECT 1 FROM ""Usuarios"" u WHERE u.""Id"" = c.""UserId""));

                UPDATE ""Transactions"" t
                SET ""ParentTransactionId"" = NULL
                WHERE t.""ParentTransactionId"" IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM ""Transactions"" p WHERE p.""Id"" = t.""ParentTransactionId"");

                DELETE FROM ""Transactions"" t
                WHERE t.""UserId"" IS NULL
                   OR t.""CategoriaId"" IS NULL
                   OR NOT EXISTS (SELECT 1 FROM ""Usuarios"" u WHERE u.""Id"" = t.""UserId"")
                   OR NOT EXISTS (SELECT 1 FROM ""Categories"" c WHERE c.""Id"" = t.""CategoriaId"");

                UPDATE ""Categories"" SET ""Name"" = 'Sem Nome' WHERE ""Name"" IS NULL;
                UPDATE ""Categories"" SET ""Name"" = LEFT(""Name"", 100) WHERE LENGTH(""Name"") > 100;
                UPDATE ""Transactions"" SET ""Titulo"" = 'Sem Descrição' WHERE ""Titulo"" IS NULL;
                UPDATE ""Transactions"" SET ""Titulo"" = LEFT(""Titulo"", 255) WHERE LENGTH(""Titulo"") > 255;
                UPDATE ""Usuarios"" SET ""Nome"" = LEFT(""Nome"", 150) WHERE ""Nome"" IS NOT NULL AND LENGTH(""Nome"") > 150;
                UPDATE ""Usuarios"" SET ""Email"" = LEFT(""Email"", 255) WHERE ""Email"" IS NOT NULL AND LENGTH(""Email"") > 255;
                UPDATE ""Icon"" SET ""Name"" = LEFT(""Name"", 100) WHERE ""Name"" IS NOT NULL AND LENGTH(""Name"") > 100;
                UPDATE ""Icon"" SET ""Url"" = LEFT(""Url"", 255) WHERE ""Url"" IS NOT NULL AND LENGTH(""Url"") > 255;
                UPDATE ""Cor"" SET ""Url"" = LEFT(""Url"", 50) WHERE ""Url"" IS NOT NULL AND LENGTH(""Url"") > 50;
            ");

            migrationBuilder.AlterColumn<string>(
                name: "Nome",
                table: "Usuarios",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Usuarios",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Valor",
                table: "Transactions",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "Transactions",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Titulo",
                table: "Transactions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CategoriaId",
                table: "Transactions",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "Icon",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Icon",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "Cor",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_IconeCategoriaUsuarios",
                table: "IconeCategoriaUsuarios",
                columns: new[] { "UserId", "CategoriaId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_CorCategoriaUsuarios",
                table: "CorCategoriaUsuarios",
                columns: new[] { "UserId", "CategoriaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_UserId_CategoriaId",
                table: "Transactions",
                columns: new[] { "UserId", "CategoriaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_UserId_DataMovimentacao",
                table: "Transactions",
                columns: new[] { "UserId", "DataMovimentacao" })
                .Annotation("Npgsql:IndexInclude", new[] { "Type", "Valor" });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_UserId_IsDefault",
                table: "Categories",
                columns: new[] { "UserId", "IsDefault" });

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Usuarios_UserId",
                table: "Categories",
                column: "UserId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CorCategoriaUsuarios_Cor_CorId",
                table: "CorCategoriaUsuarios",
                column: "CorId",
                principalTable: "Cor",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_IconeCategoriaUsuarios_Icon_IconId",
                table: "IconeCategoriaUsuarios",
                column: "IconId",
                principalTable: "Icon",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Categories_CategoriaId",
                table: "Transactions",
                column: "CategoriaId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Transactions_ParentTransactionId",
                table: "Transactions",
                column: "ParentTransactionId",
                principalTable: "Transactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Usuarios_UserId",
                table: "Transactions",
                column: "UserId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Categories_Usuarios_UserId",
                table: "Categories");

            migrationBuilder.DropForeignKey(
                name: "FK_CorCategoriaUsuarios_Cor_CorId",
                table: "CorCategoriaUsuarios");

            migrationBuilder.DropForeignKey(
                name: "FK_IconeCategoriaUsuarios_Icon_IconId",
                table: "IconeCategoriaUsuarios");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Categories_CategoriaId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Transactions_ParentTransactionId",
                table: "Transactions");

            migrationBuilder.DropForeignKey(
                name: "FK_Transactions_Usuarios_UserId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_UserId_CategoriaId",
                table: "Transactions");

            migrationBuilder.DropIndex(
                name: "IX_Transactions_UserId_DataMovimentacao",
                table: "Transactions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_IconeCategoriaUsuarios",
                table: "IconeCategoriaUsuarios");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CorCategoriaUsuarios",
                table: "CorCategoriaUsuarios");

            migrationBuilder.DropIndex(
                name: "IX_Categories_UserId_IsDefault",
                table: "Categories");

            migrationBuilder.AlterColumn<string>(
                name: "Nome",
                table: "Usuarios",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Usuarios",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Valor",
                table: "Transactions",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "Transactions",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Titulo",
                table: "Transactions",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "CategoriaId",
                table: "Transactions",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<string>(
                name: "UsuarioId",
                table: "Transactions",
                type: "text",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "Icon",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Icon",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Url",
                table: "Cor",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AddPrimaryKey(
                name: "PK_IconeCategoriaUsuarios",
                table: "IconeCategoriaUsuarios",
                columns: new[] { "UserId", "CategoriaId", "IconId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_CorCategoriaUsuarios",
                table: "CorCategoriaUsuarios",
                columns: new[] { "UserId", "CategoriaId", "CorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_UsuarioId",
                table: "Transactions",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_CorCategoriaUsuarios_Cor_CorId",
                table: "CorCategoriaUsuarios",
                column: "CorId",
                principalTable: "Cor",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_IconeCategoriaUsuarios_Icon_IconId",
                table: "IconeCategoriaUsuarios",
                column: "IconId",
                principalTable: "Icon",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Categories_CategoriaId",
                table: "Transactions",
                column: "CategoriaId",
                principalTable: "Categories",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Transactions_ParentTransactionId",
                table: "Transactions",
                column: "ParentTransactionId",
                principalTable: "Transactions",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Transactions_Usuarios_UsuarioId",
                table: "Transactions",
                column: "UsuarioId",
                principalTable: "Usuarios",
                principalColumn: "Id");
        }
    }
}
