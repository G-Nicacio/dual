using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Dualidade.Rules.Generation;

public sealed class GenerationSeed
{
    public const int CurrentAlgorithmVersion = 1;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public GenerationSeed(
        ulong batchSeed, int algorithmVersion, string rulesVersion, string catalogVersion, string templateVersion)
    {
        if (algorithmVersion != CurrentAlgorithmVersion)
            throw new ArgumentOutOfRangeException(nameof(algorithmVersion), "Unsupported generation algorithm version.");

        BatchSeed = batchSeed;
        AlgorithmVersion = algorithmVersion;
        RulesVersion = ValidateIdentifier(rulesVersion, nameof(rulesVersion));
        CatalogVersion = ValidateIdentifier(catalogVersion, nameof(catalogVersion));
        TemplateVersion = ValidateIdentifier(templateVersion, nameof(templateVersion));
    }

    public ulong BatchSeed { get; }
    public int AlgorithmVersion { get; }
    public string RulesVersion { get; }
    public string CatalogVersion { get; }
    public string TemplateVersion { get; }

    public GenerationRandom CreateStream(string recipeId, ulong candidateSlot, string categoryId, ulong rerollRevision = 0)
        => new(DeriveSubSeed(recipeId, candidateSlot, categoryId, rerollRevision));

    public ulong DeriveSubSeed(string recipeId, ulong candidateSlot, string categoryId, ulong rerollRevision = 0)
    {
        ValidateIdentifier(recipeId, nameof(recipeId));
        ValidateIdentifier(categoryId, nameof(categoryId));

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData("Dualidade.Generation.Stream"u8);
        AppendInt32(hash, AlgorithmVersion);
        AppendUInt64(hash, BatchSeed);
        AppendText(hash, RulesVersion);
        AppendText(hash, CatalogVersion);
        AppendText(hash, TemplateVersion);
        AppendText(hash, recipeId);
        AppendUInt64(hash, candidateSlot);
        AppendText(hash, categoryId);
        AppendUInt64(hash, rerollRevision);
        return BinaryPrimitives.ReadUInt64BigEndian(hash.GetHashAndReset());
    }

    internal static string ValidateIdentifier(string value, string parameter)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameter);
        try
        {
            StrictUtf8.GetByteCount(value);
        }
        catch (EncoderFallbackException error)
        {
            throw new ArgumentException("Identifier must be valid Unicode.", parameter, error);
        }

        return value;
    }

    private static void AppendText(IncrementalHash hash, string text)
    {
        var bytes = StrictUtf8.GetBytes(text);
        AppendInt32(hash, bytes.Length);
        hash.AppendData(bytes);
    }

    private static void AppendInt32(IncrementalHash hash, int value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        hash.AppendData(bytes);
    }

    private static void AppendUInt64(IncrementalHash hash, ulong value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, value);
        hash.AppendData(bytes);
    }
}
