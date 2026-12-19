namespace Dualidade.Domain;

public enum DivineMaintenancePriority { Hartowanie = 1, Trwanie = 2 }
public sealed record DivineMaintenanceOffer(decimal HartowanieCost, decimal TrwanieCost, bool CanKeepHartowanie, bool CanKeepTrwanie, bool CanKeepBoth)
{
    public bool RequiresChoice => !CanKeepBoth && (CanKeepHartowanie || CanKeepTrwanie);
}
public sealed record DivineMaintenanceDecision(string Id, Guid ActorId, int Round, DivineMaintenanceOffer Offer);
