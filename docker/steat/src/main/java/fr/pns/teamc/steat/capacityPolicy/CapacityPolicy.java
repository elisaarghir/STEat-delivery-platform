package fr.pns.teamc.steat.capacityPolicy;

import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.order.Order;

import java.time.LocalDateTime;

public interface CapacityPolicy {
    LocalDateTime getPreparationTime(Order order, Restaurant restaurant, LocalDateTime evaluationTime);
    LocalDateTime reservePreparation(Order order, Restaurant restaurant, LocalDateTime evaluationTime);
}
