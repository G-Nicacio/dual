using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Application;

// Sequência da visão autorizada desta assinatura; nunca a revisão global reservada.
public sealed class ProjectionStream(string streamId)
{
    private string? previous;
    private long sequence;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public ProjectionPacket? Next(CampaignView view)
    {
        var serialized = JsonSerializer.Serialize(view, Json); if (previous == serialized) return null;
        var reset = previous is null; if (!reset) sequence = checked(sequence + 1);
        previous = serialized;
        return new(streamId, sequence, reset, view, reset ? [] : [new(sequence, "projection_changed")]);
    }
}
