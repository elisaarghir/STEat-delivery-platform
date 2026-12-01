package fr.pns.teamc.steat.monitoring.delivery;

import fr.pns.teamc.steat.delivery.BadDeliveryEvent;

record UserCancellationStrategy(RefundPolicy refundPolicy) implements IncidentStrategy {
    @Override
    public ResolutionStatus resolve(BadDeliveryEvent event) {
        return refundPolicy.fullRefund();
    }
}
