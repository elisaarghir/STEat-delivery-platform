package fr.pns.teamc.steat.monitoring.delivery;

import fr.pns.teamc.steat.delivery.BadDeliveryEvent;

interface IncidentStrategy {
    ResolutionStatus resolve(BadDeliveryEvent event);
}
