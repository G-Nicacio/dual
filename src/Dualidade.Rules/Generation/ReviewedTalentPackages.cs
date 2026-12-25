using System.Numerics;

namespace Dualidade.Rules.Generation;

// Exact uniform sampling of prerequisite-closed packages in the reviewed unit-cost catalog.
// Split independent prerequisite components, count suffix completions, then unrank one draw.
public static class ReviewedTalentPackages
{
    internal static int? Draw(int[] requirements, int budget, GenerationSeed seed, ulong slot)
    {
        var options = requirements.Length;
        if (options is < 1 or > 24 || budget < 1 || budget > options)
            return null;
        var domain = (1 << options) - 1;
        var remaining = domain;
        var groups = new List<int[]>();
        while (remaining != 0)
        {
            var component = remaining & -remaining;
            int previous;
            do
            {
                previous = component;
                for (var i = 0; i < options; i++)
                {
                    var bit = 1 << i;
                    if ((component & (bit | requirements[i])) != 0)
                        component |= (bit | requirements[i]) & domain;
                }
            } while (previous != component);
            // The reviewed graph has small components. Do not silently fall back to exponential search.
            if (BitOperations.PopCount((uint)component) > 12)
                return null;
            remaining &= ~component;
            var legal = new List<int>();
            for (var subset = component; ; subset = (subset - 1) & component)
            {
                var valid = true;
                for (var i = 0; i < options; i++)
                    if ((subset & (1 << i)) != 0 && (subset & requirements[i]) != requirements[i])
                    {
                        valid = false;
                        break;
                    }
                if (valid && BitOperations.PopCount((uint)subset) <= budget)
                    legal.Add(subset);
                if (subset == 0)
                    break;
            }
            legal.Reverse();
            groups.Add(legal.ToArray());
        }
        var suffix = new ulong[groups.Count + 1, budget + 1];
        suffix[groups.Count, 0] = 1;
        for (var g = groups.Count - 1; g >= 0; g--)
            foreach (var mask in groups[g])
            {
                var count = BitOperations.PopCount((uint)mask);
                for (var n = count; n <= budget; n++)
                    suffix[g, n] += suffix[g + 1, n - count];
            }
        var total = suffix[0, budget];
        if (total == 0)
            return null;
        var rng = seed.CreateStream("starter", slot, "reviewed-talent-package-v3");
        var threshold = unchecked(0UL - total) % total;
        ulong draw;
        do { draw = rng.NextUInt64(); } while (draw < threshold);
        var rank = draw % total;
        var result = 0;
        var left = budget;
        for (var g = 0; g < groups.Count; g++)
            foreach (var mask in groups[g])
            {
                var count = BitOperations.PopCount((uint)mask);
                if (count > left)
                    continue;
                var completions = suffix[g + 1, left - count];
                if (rank >= completions)
                {
                    rank -= completions;
                    continue;
                }
                result |= mask;
                left -= count;
                break;
            }
        return left == 0 ? result : null;
    }

    // Independent versioned stream for expanded unit-cost catalogs. At most 2^63
    // distinct subsets, so the exact suffix counts fit in ulong. Bits outside the
    // domain are unsatisfied requirements, never selectable nodes.
    public static ulong? DrawWide(ulong[] requirements, int budget, GenerationSeed seed, ulong slot)
    {
        var options = requirements.Length;
        if (options is < 1 or > 63 || budget < 1 || budget > options)
            return null;
        var domain = (1UL << options) - 1;
        var remaining = domain;
        var groups = new List<ulong[]>();
        while (remaining != 0)
        {
            var component = remaining & unchecked(0UL - remaining);
            ulong previous;
            do
            {
                previous = component;
                for (var i = 0; i < options; i++)
                {
                    var bit = 1UL << i;
                    if ((component & (bit | requirements[i])) != 0)
                        component |= (bit | requirements[i]) & domain;
                }
            } while (previous != component);
            // The reviewed graph has small components. Do not silently fall back to exponential search.
            if (BitOperations.PopCount(component) > 12)
                return null;
            remaining &= ~component;
            var legal = new List<ulong>();
            for (var subset = component; ; subset = (subset - 1) & component)
            {
                var valid = true;
                for (var i = 0; i < options; i++)
                    if ((subset & (1UL << i)) != 0 && (subset & requirements[i]) != requirements[i])
                    {
                        valid = false;
                        break;
                    }
                if (valid && BitOperations.PopCount(subset) <= budget)
                    legal.Add(subset);
                if (subset == 0)
                    break;
            }
            legal.Reverse();
            groups.Add(legal.ToArray());
        }
        var suffix = new ulong[groups.Count + 1, budget + 1];
        suffix[groups.Count, 0] = 1;
        for (var g = groups.Count - 1; g >= 0; g--)
            foreach (var mask in groups[g])
            {
                var count = BitOperations.PopCount(mask);
                for (var n = count; n <= budget; n++)
                    suffix[g, n] = checked(suffix[g, n] + suffix[g + 1, n - count]);
            }
        var total = suffix[0, budget];
        if (total == 0)
            return null;
        var rng = seed.CreateStream("starter", slot, "reviewed-talent-package-v4");
        var threshold = unchecked(0UL - total) % total;
        ulong draw;
        do { draw = rng.NextUInt64(); } while (draw < threshold);
        var rank = draw % total;
        var result = 0UL;
        var left = budget;
        for (var g = 0; g < groups.Count; g++)
            foreach (var mask in groups[g])
            {
                var count = BitOperations.PopCount(mask);
                if (count > left)
                    continue;
                var completions = suffix[g + 1, left - count];
                if (rank >= completions)
                {
                    rank -= completions;
                    continue;
                }
                result |= mask;
                left -= count;
                break;
            }
        return left == 0 ? result : null;
    }
}
