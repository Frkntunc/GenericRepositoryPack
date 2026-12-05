using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <summary>
    /// Entity modeli ile şema arasındaki kaymayı giderir:
    /// - User: entity'de olup tabloda olmayan LastLoginIp / LastLoginDate kolonları eklenir
    ///   (bunlar olmadan User üzerindeki her sorgu "Invalid column name" hatası verir).
    /// - AuditLog: önceki snapshot'ta görünen CreatedBy/CreatedOn/ModifiedBy/ModifiedOn kolonları hiçbir migration ile
    ///   oluşturulmamıştı (AddAuditLogTable bunları içermez). Bu migration yalnızca snapshot'ı düzeltir, tabloya dokunmaz.
    /// - User.Email için unique index eklenir. Mevcut veride mükerrer e-posta varsa önce temizlenmelidir.
    /// </summary>
    public partial class SyncUserAuditSchemaAndUniqueEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastLoginDate",
                table: "User",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastLoginIp",
                table: "User",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_User_Email",
                table: "User",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_User_Email",
                table: "User");

            migrationBuilder.DropColumn(
                name: "LastLoginDate",
                table: "User");

            migrationBuilder.DropColumn(
                name: "LastLoginIp",
                table: "User");
        }
    }
}
