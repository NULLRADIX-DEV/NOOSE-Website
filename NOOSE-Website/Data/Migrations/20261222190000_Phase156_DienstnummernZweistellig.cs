using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NOOSE_Website.Data.Migrations
{
    /// <summary>Pads single-digit badge numbers to two digits.</summary>
    public partial class Phase156_DienstnummernZweistellig : Migration
    {
        private static readonly string[] Columns = ["Dienstnummer", "AusstehendeDienstnummer"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var column in Columns)
            {
                migrationBuilder.Sql(Rewrite(column, n => $"{n}", n => $"0{n}"));
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var column in Columns)
            {
                migrationBuilder.Sql(Rewrite(column, n => $"0{n}", n => $"{n}"));
            }
        }

        private static string Rewrite(string column, Func<int, string> from, Func<int, string> to)
        {
            var digits = Enumerable.Range(1, 9).ToList();
            var value = $"TRIM(`{column}`)";
            var cases = string.Join(' ', digits.Select(n => $"WHEN '{from(n)}' THEN '{to(n)}'"));
            var known = string.Join(", ", digits.Select(n => $"'{from(n)}'"));
            return $"UPDATE `AspNetUsers` SET `{column}` = CASE {value} {cases} END WHERE {value} IN ({known})";
        }
    }
}
