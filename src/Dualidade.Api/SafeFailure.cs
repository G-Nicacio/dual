using System.Text;
using System.Text.RegularExpressions;
using Npgsql;

namespace Dualidade.Api;

// Causa técnica de uma falha sem conteúdo de campanha: tipos, código SQL e pilha.
// A mensagem só entra quando é um código interno (snake_case), nunca texto livre.
public static partial class SafeFailure
{
    [GeneratedRegex("^[a-z][a-z0-9]*(_[a-z0-9]+)+$")]
    private static partial Regex InternalCode();

    public static string Describe(Exception error)
    {
        var text = new StringBuilder();
        for (var current = error; current is not null; current = current.InnerException)
        {
            if (text.Length > 0) text.Append(" <- ");
            text.Append(current.GetType().FullName);
            if (current is PostgresException postgres)
                text.Append(" [").Append(postgres.SqlState).Append(postgres.ConstraintName is { } constraint ? " " + constraint : "").Append(']');
            else if (InternalCode().IsMatch(current.Message)) text.Append(" [").Append(current.Message).Append(']');
        }
        return text.Append('\n').Append(error.StackTrace).ToString();
    }
}
