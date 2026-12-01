package fr.pns.teamc.steat.monitoring;

import fr.pns.teamc.steat.delivery.DeliveryEvent;

public interface AlertRule {
    Alert evaluate(DeliveryEvent event);
}
