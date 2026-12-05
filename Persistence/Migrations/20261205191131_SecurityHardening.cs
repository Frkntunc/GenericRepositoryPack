using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <summary>
    /// Güvenlik sıkılaştırması:
    /// - User.LockoutEndDate: hatalı girişlerden sonra geçici hesap kilidi.
    /// - RefreshToken.Token (düz metin) -> RefreshToken.TokenHash (SHA-256, büyük harf hex).
    ///   Mevcut token'lar veritabanında hash'lenerek taşınır; açık oturumlar kapanmaz.
    ///   Uygulama tarafı: Convert.ToHexString(SHA256(UTF8(token))) == CONVERT(varchar(64), HASHBYTES('SHA2_256', varchar), 2)
    /// - TokenHash için unique index, UserId için index.
    /// </summary>
    public partial class SecurityHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LockoutEndDate",
                table: "User",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenHash",
                table: "RefreshToken",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            // Eski token'lar Guid("N") formatında (ASCII); varchar'a çevrildiğinde UTF-8 ile aynı byte'lar elde edilir.
            migrationBuilder.Sql(
                "UPDATE [RefreshToken] SET [TokenHash] = CONVERT(varchar(64), HASHBYTES('SHA2_256', CAST([Token] AS varchar(4000))), 2);");

            migrationBuilder.AlterColumn<string>(
                name: "TokenHash",
                table: "RefreshToken",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(64)",
                oldUnicode: false,
                oldMaxLength: 64,
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "Token",
                table: "RefreshToken");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "RefreshToken",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_TokenHash",
                table: "RefreshToken",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshToken_UserId",
                table: "RefreshToken",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RefreshToken_TokenHash",
                table: "RefreshToken");

            migrationBuilder.DropIndex(
                name: "IX_RefreshToken_UserId",
                table: "RefreshToken");

            migrationBuilder.DropColumn(
                name: "LockoutEndDate",
                table: "User");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "RefreshToken",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);

            migrationBuilder.AddColumn<string>(
                name: "Token",
                table: "RefreshToken",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            // Hash'ten ham token geri üretilemez: geri dönüşte tüm refresh token'lar iptal edilir (kullanıcılar yeniden giriş yapar).
            migrationBuilder.Sql("UPDATE [RefreshToken] SET [Token] = [TokenHash], [IsRevoked] = 1;");

            migrationBuilder.DropColumn(
                name: "TokenHash",
                table: "RefreshToken");
        }
    }
}
