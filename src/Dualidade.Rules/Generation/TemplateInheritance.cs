using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record TemplateNode<TPart, TValue>(DefinitionPin Pin, IReadOnlyList<DefinitionPin> Parents,
    IReadOnlyDictionary<TPart, TValue> Own) where TPart : notnull;
public sealed record TemplateSource<TValue>(TValue Value, DefinitionPin From);
public sealed record ResolvedTemplate<TPart, TValue>(DefinitionPin Pin, IReadOnlyList<DefinitionPin> Ancestry,
    IReadOnlyDictionary<TPart, TemplateSource<TValue>> Parts) where TPart : notnull;

// Herança por revisão fixa (D09-172): cada pai é citado com a versão exata, então uma revisão nova do pai não alcança o filho.
// Pais que divergem numa parte só passam se o próprio template definir essa parte.
public static class TemplateInheritance
{
    // Visitas e profundidade são guardas técnicas, não regras de RPG.
    public static Result<ResolvedTemplate<TPart, TValue>> Resolve<TPart, TValue>(DefinitionPin pin,
        Func<DefinitionPin, TemplateNode<TPart, TValue>?> find, Func<TValue, TValue, bool> same, int visitLimit = 4096)
        where TPart : notnull
    {
        ArgumentNullException.ThrowIfNull(find);
        ArgumentNullException.ThrowIfNull(same);
        var active = new HashSet<DefinitionPin>();
        var cache = new Dictionary<DefinitionPin, ResolvedTemplate<TPart, TValue>>();
        var visits = 0;
        return Visit(pin, 0);

        static Result<ResolvedTemplate<TPart, TValue>> Fail(string error) => Result<ResolvedTemplate<TPart, TValue>>.Fail(error);

        Result<ResolvedTemplate<TPart, TValue>> Visit(DefinitionPin key, int depth)
        {
            if (active.Contains(key))
                return Fail("template_inheritance_cycle");
            if (visits == visitLimit || depth > 128)
                return Fail("template_resolution_limit");
            visits++;
            if (cache.TryGetValue(key, out var cached))
                return Result<ResolvedTemplate<TPart, TValue>>.Success(cached);
            if (find(key) is not { } node)
                return Fail("template_revision_unavailable");
            active.Add(key);
            var merged = new Dictionary<TPart, TemplateSource<TValue>>();
            var ancestry = new HashSet<DefinitionPin>();
            foreach (var parent in node.Parents.OrderBy(item => item.Id, StringComparer.Ordinal).ThenBy(item => item.Version, StringComparer.Ordinal))
            {
                var result = Visit(parent, depth + 1);
                if (!result.IsSuccess)
                    return result;
                ancestry.Add(parent);
                ancestry.UnionWith(result.Value!.Ancestry);
                foreach (var (part, source) in result.Value.Parts)
                {
                    if (node.Own.ContainsKey(part))
                        continue;
                    if (!merged.TryGetValue(part, out var existing))
                        merged[part] = source;
                    else if (!same(existing.Value, source.Value))
                        return Fail("template_inheritance_conflict");
                }
            }
            foreach (var (part, value) in node.Own)
                merged[part] = new(value, key);
            active.Remove(key);
            var resolved = new ResolvedTemplate<TPart, TValue>(key,
                Array.AsReadOnly(ancestry.OrderBy(item => item.Id, StringComparer.Ordinal).ThenBy(item => item.Version, StringComparer.Ordinal).ToArray()),
                merged.AsReadOnly());
            cache.Add(key, resolved);
            return Result<ResolvedTemplate<TPart, TValue>>.Success(resolved);
        }
    }
}
