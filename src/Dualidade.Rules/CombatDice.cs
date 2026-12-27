using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed class CombatDice(string seed, long cursor, DiceRoll[]? physical = null)
{
    public long Cursor { get; private set; } = cursor;
    public List<DiceRoll> Rolls { get; } = [];
    private int manualIndex;
    public bool Physical => physical is not null;
    public int Draw(int sides)
    {
        if (sides <= 0) throw new InvalidOperationException("invalid_combat_dice");
        if (physical is not null)
        {
            if (manualIndex >= physical.Length || physical[manualIndex] is not { } roll || roll.Sides != sides || roll.Value < 1 || roll.Value > sides) throw new InvalidOperationException("invalid_physical_rolls");
            manualIndex++; Cursor = checked(Cursor + 1); Rolls.Add(roll); return roll.Value;
        }
        var bound = (uint)sides; var threshold = unchecked(0u - bound) % bound; uint sample;
        do { var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{seed}:{Cursor}:{sides}")); Cursor = checked(Cursor + 1); sample = BinaryPrimitives.ReadUInt32LittleEndian(bytes); } while (sample < threshold);
        var value = (int)(sample % bound) + 1; Rolls.Add(new(sides, value)); return value;
    }
    // Volta a um ponto anterior: o que foi rolado depois dele deixa de existir e sairá igual de novo.
    internal void Rewind(long cursor, int rolls) { manualIndex -= Rolls.Count - rolls; Cursor = cursor; Rolls.RemoveRange(rolls, Rolls.Count - rolls); }
    public bool Complete => physical is null || manualIndex == physical.Length;
}
