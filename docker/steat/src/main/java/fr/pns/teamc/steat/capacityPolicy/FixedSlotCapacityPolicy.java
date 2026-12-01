package fr.pns.teamc.steat.capacityPolicy;

import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;

import java.time.LocalDateTime;
import java.util.Collections;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.Map;

public class FixedSlotCapacityPolicy implements CapacityPolicy {

    private final Map<TimeSlot, Integer> capacitiesBySlot;

    public FixedSlotCapacityPolicy(Map<TimeSlot, Integer> capacitiesBySlot) {
        if (capacitiesBySlot == null) throw new IllegalArgumentException("Capacities by slot cannot be null");
        if (capacitiesBySlot.isEmpty()) throw new IllegalArgumentException("At least one slot must be configured");
        if (capacitiesBySlot.entrySet().stream()
                .anyMatch(entry -> entry.getKey() == null || entry.getValue() == null || entry.getValue() <= 0))
            throw new IllegalArgumentException("Each slot must have a strictly positive capacity");

        this.capacitiesBySlot = capacitiesBySlot.entrySet().stream()
                .sorted(Map.Entry.comparingByKey(Comparator.comparing(TimeSlot::startTime)))
                .collect(LinkedHashMap::new, (slots, entry) -> slots.put(entry.getKey(), entry.getValue()), LinkedHashMap::putAll);
    }

    public Map<TimeSlot, Integer> getCapacitiesBySlot() {
        return Collections.unmodifiableMap(capacitiesBySlot);
    }

    @Override
    public LocalDateTime getPreparationTime(Order order, Restaurant restaurant, LocalDateTime evaluationTime) {
        return getAvailableSlot(order, restaurant, evaluationTime).endTime();
    }

    @Override
    public LocalDateTime reservePreparation(Order order, Restaurant restaurant, LocalDateTime evaluationTime) {
        TimeSlot timeSlot = getAvailableSlot(order, restaurant, evaluationTime);
        restaurant.addOrderToFixedSlot(timeSlot, order);
        return timeSlot.endTime();
    }

    private TimeSlot getAvailableSlot(Order order, Restaurant restaurant, LocalDateTime evaluationTime) {
        if (order == null) throw new IllegalArgumentException("Order cannot be null");
        if (restaurant == null) throw new IllegalArgumentException("Restaurant cannot be null");
        if (evaluationTime == null) throw new IllegalArgumentException("Evaluation time cannot be null");
        if (order.getOrderItems().isEmpty()) throw new IllegalArgumentException("Order cannot be empty");

        int numberOfDishes = order.getOrderItems().stream()
                .mapToInt(OrderItem::amount)
                .sum();

        return capacitiesBySlot.entrySet().stream()
                .filter(entry -> !entry.getKey().startTime().isBefore(evaluationTime))
                .filter(entry -> restaurant.getOpeningSchedule().isOpenDuring(entry.getKey()))
                .filter(entry -> restaurant.getPreparationSchedule().countDishesInFixedSlot(entry.getKey()) + numberOfDishes <= entry.getValue())
                .map(Map.Entry::getKey)
                .findFirst()
                .orElseThrow(() -> new IllegalStateException("No fixed slot has enough capacity"));
    }
}
