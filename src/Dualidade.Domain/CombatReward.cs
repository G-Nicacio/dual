using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Dualidade.Domain;

public enum MasteryLearningUnit
{
    PercentagePoints,
    RawExperience
}

// Base de aprendizado de maestria definida pelo mestre ao criar o encontro (ML-P10): XP bruto para boss,
// percentual para as demais lutas. Quem paga é o fim do combate, em MasteryLearningAwards.
// Sem valor no encontro significa não configurada, nunca zero.
public sealed record CombatReward(MasteryLearningUnit Unit, [property: JsonConverter(typeof(ExactDecimalConverter))] decimal Amount);

// Trafega como texto: o número do navegador tem menos precisão que o decimal do servidor. Ainda lê o número já gravado.
// Um valor que o decimal não representa por inteiro é recusado, nunca arredondado.
public sealed class ExactDecimalConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var text = reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString()!,
            JsonTokenType.Number => Encoding.UTF8.GetString(reader.HasValueSequence ? System.Buffers.BuffersExtensions.ToArray(reader.ValueSequence) : reader.ValueSpan),
            _ => throw new JsonException()
        };
        // Navegadores escrevem números extremos com expoente (1e-7). Só no formato antigo; o texto novo não usa expoente.
        var style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | (reader.TokenType == JsonTokenType.Number ? NumberStyles.AllowExponent : 0);
        return decimal.TryParse(text, style, CultureInfo.InvariantCulture, out var value)
            && Canonical(text) == Canonical(value.ToString(CultureInfo.InvariantCulture)) ? value : throw new JsonException();
    }
    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString(CultureInfo.InvariantCulture));

    // Zeros à esquerda e no fim da fração, e a forma do expoente, não mudam o valor.
    private static string Canonical(string text)
    {
        var sign = text.StartsWith('-') ? "-" : ""; var scientific = text.TrimStart('-', '+').Split('e', 'E'); var parts = scientific[0].Split('.');
        var fraction = parts.Length > 1 ? parts[1] : ""; var digits = (parts[0] + fraction).TrimStart('0');
        if (digits.Length == 0) return "0";
        var exponent = (scientific.Length > 1 ? long.Parse(scientific[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) : 0) - fraction.Length;
        var significant = digits.TrimEnd('0');
        return $"{sign}{significant}e{exponent + digits.Length - significant.Length}";
    }
}
