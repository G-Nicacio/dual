using Dualidade.Domain;

namespace Dualidade.Rules;

// Cilindro finito com tampas planas. AABB dos corpos, não somente seus centros.
// O ponto indicado fixa a direção; nunca altera comprimento ou diâmetro.
public static class StrahlCylinderRules
{
    private const decimal Epsilon = .00000001m;
    private static Position3 Add(Position3 a, Position3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    private static Position3 Sub(Position3 a, Position3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    private static Position3 Scale(Position3 a, decimal t) => new(a.X * t, a.Y * t, a.Z * t);
    private static decimal Dot(Position3 a, Position3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    // Recorta a caixa pelas duas tampas. A projeção ortogonal do poliedro resultante
    // é convexa. Se o eixo não atravessa a caixa, o ponto mais próximo está em
    // uma aresta do polígono projetado (segmento entre dois vértices projetados).
    private static bool Intersects(SpatialBounds box, Position3 origin, Position3 axis, decimal length, decimal radius)
    {
        if (SpatialService.Interval(origin, Add(origin, Scale(axis, length)), box) is not null) return true;
        var points = Enumerable.Range(0, 8).Select(i => Sub(new(
            (i & 1) == 0 ? box.Minimum.X : box.Maximum.X,
            (i & 2) == 0 ? box.Minimum.Y : box.Maximum.Y,
            (i & 4) == 0 ? box.Minimum.Z : box.Maximum.Z), origin)).ToArray();
        var depths = points.Select(p => Dot(p, axis)).ToArray();
        if (depths.Max() < -Epsilon || depths.Min() > length + Epsilon) return false;
        var clipped = points.Where((p, i) => depths[i] >= -Epsilon && depths[i] <= length + Epsilon).ToList();
        for (var i = 0; i < 8; i++)
        {
            foreach (var bit in new[] { 1, 2, 4 })
            {
                var j = i ^ bit;
                if (j <= i || depths[i] == depths[j]) continue;
                foreach (var cap in new[] { 0m, length })
                {
                    var t = (cap - depths[i]) / (depths[j] - depths[i]);
                    if (t > 0 && t < 1) clipped.Add(Add(points[i], Scale(Sub(points[j], points[i]), t)));
                }
            }
        }
        var radial = clipped.Select(p => Sub(p, Scale(axis, Dot(p, axis)))).ToArray();
        var limit = radius * radius + Epsilon;
        for (var i = 0; i < radial.Length; i++)
        {
            if (Dot(radial[i], radial[i]) <= limit) return true;
            for (var j = i + 1; j < radial.Length; j++)
            {
                var delta = Sub(radial[j], radial[i]);
                var squared = Dot(delta, delta);
                if (squared == 0) continue;
                var t = Math.Clamp(-Dot(radial[i], delta) / squared, 0, 1);
                var nearest = Add(radial[i], Scale(delta, t));
                if (Dot(nearest, nearest) <= limit) return true;
            }
        }
        return false;
    }

    // Seleção interna em cena autoritativa. Inclui aliados; o conjurador nunca é alvo.
    // Linha de efeito centro-a-centro conserva a convenção espacial atual.
    public static Result<Guid[]> Targets(SpatialScene scene, Guid actorId, Position3 aim)
    {
        try
        {
            var actor = scene.Tokens.SingleOrDefault(t => t.CharacterId == actorId);
            if (actor is null || aim is null) return Result<Guid[]>.Fail("invalid_strahl_direction");
            var origin = SpatialService.Centre(actor);
            var distance = CombatMath.Distance(origin, aim);
            if (distance <= Epsilon) return Result<Guid[]>.Fail("invalid_strahl_direction");
            var axis = Scale(Sub(aim, origin), 1 / distance);
            var targets = scene.Tokens.Where(t => t.CharacterId != actorId
                && Intersects(SpatialService.Box(t.Position, t.Body), origin, axis, StrahlVariantRules.CylinderLength, StrahlVariantRules.CylinderDiameter / 2)
                && SpatialService.Ray(scene, actor, t)).Select(t => t.CharacterId).Order().ToArray();
            return Result<Guid[]>.Success(targets);
        }
        catch (OverflowException) { return Result<Guid[]>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<Guid[]>.Fail("invalid_strahl_direction"); }
    }
}
