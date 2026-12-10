using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StajEvrakSistemi.Migrations
{
    /// <inheritdoc />
    public partial class AddEk16Alanlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Bolum",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "CalisanSayisi",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DogumTarihi",
                table: "Documents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HizmetAlani",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsverenAdSoyad",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsverenEposta",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsverenGorev",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsverenTelefon",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsyeriAdi",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsyeriAdres",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsyeriEposta",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsyeriFaks",
                table: "Documents",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IsyeriTelefon",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IsyeriWeb",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OgrenciNo",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "OncekiStajGunSayisi",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SaglikYardimiStatusu",
                table: "Documents",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "UcretAliyor",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Yurtdisi",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Bolum",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "CalisanSayisi",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "DogumTarihi",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "HizmetAlani",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsverenAdSoyad",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsverenEposta",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsverenGorev",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsverenTelefon",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsyeriAdi",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsyeriAdres",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsyeriEposta",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsyeriFaks",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsyeriTelefon",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "IsyeriWeb",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "OgrenciNo",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "OncekiStajGunSayisi",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "SaglikYardimiStatusu",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "UcretAliyor",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "Yurtdisi",
                table: "Documents");
        }
    }
}
