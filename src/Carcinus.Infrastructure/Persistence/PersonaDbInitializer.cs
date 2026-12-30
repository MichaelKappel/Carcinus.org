using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Infrastructure.Persistence;

public static partial class PersonaDbInitializer
{
    // EnsureCreated does nothing once the database holds any table, and the core migrations always run first.
    // Create each missing table from the model instead. Existing tables, columns, indexes and rows stay untouched.
    public static void EnsureTablesCreated(PersonaDbContext db)
    {
        if (!db.Database.IsRelational()) { db.Database.EnsureCreated(); return; }
        db.Database.ExecuteSqlRaw(GrowthDbContextInitializer.InSchemaTransaction(CreateMissing(db.Database.GenerateCreateScript())));
    }

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline)]
    private static partial Regex Separator();

    [GeneratedRegex(@"^CREATE (?:TABLE|UNIQUE INDEX \[\w+\] ON|INDEX \[\w+\] ON) \[(\w+)\]")]
    private static partial Regex Target();

    internal static string CreateMissing(string script)
    {
        List<(string Table, List<string> Statements)> groups = new List<(string Table, List<string> Statements)>();
        foreach (string statement in Separator().Split(script).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            Match match = Target().Match(statement);
            if (!match.Success) throw new InvalidOperationException("Unexpected statement in the persona schema script.");
            string table = match.Groups[1].Value;
            if (statement.StartsWith("CREATE TABLE", StringComparison.Ordinal)) groups.Add((table, [statement]));
            else groups.Single(g => g.Table == table).Statements.Add(statement);
        }
        return string.Join("\n", groups.Select(g => $"IF OBJECT_ID(N'{g.Table}', N'U') IS NULL\nBEGIN\n{string.Join("\n", g.Statements)}\nEND;"));
    }
}
