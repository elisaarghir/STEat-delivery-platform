package fr.pns.teamc.steat.monitoring.delivery;

import fr.pns.teamc.steat.delivery.BadDeliveryEvent;

final class NoShowStrategy implements IncidentStrategy {
    @Override
    public ResolutionStatus resolve(BadDeliveryEvent event) {
        return ResolutionStatus.CLOSED_NO_REFUND;
    }
}
