using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <inheritdoc />
    public partial class Phase153_DienstnummernAlsZahlen : Migration
    {
        private static readonly string[] Roman =
        [
            "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X",
            "XI", "XII", "XIII", "XIV", "XV", "XVI", "XVII", "XVIII", "XIX", "XX",
            "XXI", "XXII", "XXIII", "XXIV", "XXV", "XXVI", "XXVII", "XXVIII", "XXIX", "XXX",
            "XXXI", "XXXII", "XXXIII", "XXXIV", "XXXV", "XXXVI", "XXXVII", "XXXVIII", "XXXIX", "XL",
        ];

        private static readonly string[] Columns = ["Dienstnummer", "AusstehendeDienstnummer"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var column in Columns)
            {
                migrationBuilder.Sql(Rewrite(column, i => Roman[i], i => $"{i + 1}"));
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var column in Columns)
            {
                migrationBuilder.Sql(Rewrite(column, i => $"{i + 1}", i => Roman[i]));
            }
        }

        private static string Rewrite(string column, Func<int, string> from, Func<int, string> to)
        {
            var value = $"UPPER(TRIM(`{column}`))";
            var cases = string.Join(' ', Enumerable.Range(0, Roman.Length).Select(i => $"WHEN '{from(i)}' THEN '{to(i)}'"));
            var known = string.Join(", ", Enumerable.Range(0, Roman.Length).Select(i => $"'{from(i)}'"));
            return $"UPDATE `AspNetUsers` SET `{column}` = CASE {value} {cases} END WHERE {value} IN ({known})";
        }
    }
}
