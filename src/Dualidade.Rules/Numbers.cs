using Dualidade.Domain;

namespace Dualidade.Rules;

public static class Numbers
{
    public static decimal RoundAway(decimal value) => decimal.Round(value, 0, MidpointRounding.AwayFromZero);
    public static decimal Floor(decimal value) => decimal.Floor(value);
    public static decimal Ceil(decimal value) => decimal.Ceiling(value);
    public static decimal Clamp(decimal value, decimal min, decimal max) => Math.Clamp(value, min, max);
    public static decimal AttributeModifier(AttributeValue attribute)
    {
        if (attribute.Value is null) return 0;
        if (attribute.Value <= 0) throw new ArgumentOutOfRangeException(nameof(attribute));
        return RoundAway(checked((decimal)(3 * Math.Log2((double)attribute.Value / 10))));
    }
}
