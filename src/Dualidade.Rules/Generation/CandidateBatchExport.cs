using System.Text;
using System.Text.Json;

namespace Dualidade.Rules.Generation;

// Only a deliberately restricted projection. No build, seed, diagnostic, secret or authorization object is serialized.
// The caller must authenticate and authorize these rows BEFORE invoking this pure formatter (G09-10/11).
public sealed record BatchExportRow(string CandidateId, string RecipeId, BatchSlotStatus Status, bool Favorite, bool Selected, bool Discarded);

public static class CandidateBatchExport
{
    public static string Json(IReadOnlyList<BatchExportRow> authorizedRows)
    {
        Validate(authorizedRows);
        return JsonSerializer.Serialize(authorizedRows.Select(row => new
        {
            row.CandidateId,
            row.RecipeId,
            Status = row.Status.ToString(),
            row.Favorite,
            row.Selected,
            row.Discarded
        }));
    }

    public static string Csv(IReadOnlyList<BatchExportRow> authorizedRows)
    {
        Validate(authorizedRows);
        var text = new StringBuilder("candidateId,recipeId,status,favorite,selected,discarded\r\n");
        foreach (var row in authorizedRows)
        {
            text.Append(Cell(row.CandidateId)).Append(',').Append(Cell(row.RecipeId)).Append(',').Append(Cell(row.Status.ToString()))
                .Append(',').Append(row.Favorite ? "true" : "false").Append(',').Append(row.Selected ? "true" : "false")
                .Append(',').Append(row.Discarded ? "true" : "false").Append("\r\n");
        }
        return text.ToString();
    }

    private static string Cell(string value)
    {
        // Quoting alone does not stop spreadsheet formula execution. Protect dangerous leading characters,
        // including whitespace/control prefixes; retain literal data in JSON for lossless interchange.
        var first = 0;
        while (first < value.Length && (char.IsWhiteSpace(value[first]) || char.IsControl(value[first]) || value[first] == '\uFEFF'))
            first++;
        if (first > 0 || first < value.Length && value[first] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠')
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static void Validate(IReadOnlyList<BatchExportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Any(row => row is null || string.IsNullOrWhiteSpace(row.CandidateId) || string.IsNullOrWhiteSpace(row.RecipeId)
            || !Enum.IsDefined(row.Status) || row.Selected && (row.Discarded || row.Status != BatchSlotStatus.Ready)
            || row.Discarded && row.Favorite)
            || rows.Select(row => row.CandidateId).Distinct(StringComparer.Ordinal).Count() != rows.Count)
            throw new ArgumentException("Export requires unique, valid projected rows.", nameof(rows));
    }
}
