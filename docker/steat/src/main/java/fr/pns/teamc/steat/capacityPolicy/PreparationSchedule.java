package fr.pns.teamc.steat.capacityPolicy;

import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;

import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.stream.Stream;

public class PreparationSchedule {

    private final Map<TimeSlot, List<OrderItem>> fixedSlotPreparations = new LinkedHashMap<>();
    private final List<Map<TimeSlot, OrderItem>> cookSchedules = new ArrayList<>();

    public PreparationSchedule() {
    }

    public PreparationSchedule(int numberOfCooks) {
        ensureNumberOfCooks(numberOfCooks);
    }

    public int getNumberOfCooks() {
        return cookSchedules.size();
    }

    public void addCook() {
        cookSchedules.add(new LinkedHashMap<>());
    }

    public void ensureNumberOfCooks(int numberOfCooks) {
        if (numberOfCooks <= 0) throw new IllegalArgumentException("Number of cooks must be strictly positive");

        while (cookSchedules.size() < numberOfCooks) addCook();
    }

    public boolean isEmpty() {
        return fixedSlotPreparations.isEmpty() && cookSchedules.stream().allMatch(Map::isEmpty);
    }

    public void addOrderToFixedSlot(TimeSlot timeSlot, Order order) {
        if (timeSlot == null) throw new IllegalArgumentException("Time slot cannot be null");
        if (order == null) throw new IllegalArgumentException("Order cannot be null");
        if (order.getOrderItems().isEmpty()) throw new IllegalArgumentException("Order cannot be empty");
        if (isOrderScheduled(order)) throw new IllegalArgumentException("Order is already scheduled");

        fixedSlotPreparations.computeIfAbsent(timeSlot, ignored -> new ArrayList<>())
                .addAll(order.getOrderItems());
    }

    public List<OrderItem> getFixedSlotPreparations(TimeSlot timeSlot) {
        if (timeSlot == null) throw new IllegalArgumentException("Time slot cannot be null");

        return List.copyOf(fixedSlotPreparations.getOrDefault(timeSlot, List.of()));
    }

    public int countDishesInFixedSlot(TimeSlot timeSlot) {
        return getFixedSlotPreparations(timeSlot).stream()
                .mapToInt(OrderItem::amount)
                .sum();
    }

    public void addPreparation(int cookIndex, TimeSlot timeSlot, OrderItem orderItem) {
        Map<TimeSlot, OrderItem> cookSchedule = getMutableCookSchedule(cookIndex);
        if (timeSlot == null) throw new IllegalArgumentException("Time slot cannot be null");
        if (orderItem == null) throw new IllegalArgumentException("Order item cannot be null");
        boolean belongsToOrder = orderItem.order().getOrderItems().stream().anyMatch(item -> item == orderItem);
        if (!belongsToOrder) throw new IllegalArgumentException("Order item must belong to its order");
        if (isOrderScheduledInFixedSlot(orderItem.order())) throw new IllegalArgumentException("Order is already scheduled in a fixed slot");
        if (!isCookAvailable(cookIndex, timeSlot)) throw new IllegalArgumentException("Cook is unavailable during this time slot");
        if (getScheduledUnitCount(orderItem) >= orderItem.amount())
            throw new IllegalArgumentException("All ordered units are already scheduled");

        cookSchedule.put(timeSlot, orderItem);
    }

    public boolean isCookAvailable(int cookIndex, TimeSlot timeSlot) {
        if (timeSlot == null) throw new IllegalArgumentException("Time slot cannot be null");

        return getMutableCookSchedule(cookIndex).keySet().stream()
                .noneMatch(existingSlot -> existingSlot.overlaps(timeSlot));
    }

    public Map<TimeSlot, OrderItem> getCookSchedule(int cookIndex) {
        return Collections.unmodifiableMap(new LinkedHashMap<>(getMutableCookSchedule(cookIndex)));
    }

    public int getScheduledUnitCount(OrderItem orderItem) {
        if (orderItem == null) throw new IllegalArgumentException("Order item cannot be null");

        return (int) cookSchedules.stream()
                .flatMap(schedule -> schedule.values().stream())
                .filter(scheduledItem -> scheduledItem == orderItem)
                .count();
    }

    public List<OrderItem> getPreparationsOverlapping(TimeSlot timeSlot) {
        if (timeSlot == null) throw new IllegalArgumentException("Time slot cannot be null");

        Stream<OrderItem> fixedSlotItems = fixedSlotPreparations.entrySet().stream()
                .filter(entry -> entry.getKey().overlaps(timeSlot))
                .flatMap(entry -> entry.getValue().stream());

        Stream<OrderItem> workloadItems = cookSchedules.stream()
                .flatMap(schedule -> schedule.entrySet().stream())
                .filter(entry -> entry.getKey().overlaps(timeSlot))
                .map(Map.Entry::getValue);

        return Stream.concat(fixedSlotItems, workloadItems)
                .toList();
    }

    public LocalDateTime getOrderCompletionTime(Order order) {
        if (order == null) throw new IllegalArgumentException("Order cannot be null");

        Stream<LocalDateTime> fixedSlotEndTimes = fixedSlotPreparations.entrySet().stream()
                .filter(entry -> entry.getValue().stream().anyMatch(item -> item.order() == order))
                .map(entry -> entry.getKey().endTime());

        Stream<LocalDateTime> workloadEndTimes = cookSchedules.stream()
                .flatMap(schedule -> schedule.entrySet().stream())
                .filter(entry -> entry.getValue().order() == order)
                .map(entry -> entry.getKey().endTime());

        return Stream.concat(fixedSlotEndTimes, workloadEndTimes)
                .max(LocalDateTime::compareTo)
                .orElseThrow(() -> new IllegalArgumentException("Order has no scheduled preparation"));
    }

    private boolean isOrderScheduled(Order order) {
        if (isOrderScheduledInFixedSlot(order)) return true;

        return cookSchedules.stream()
                .flatMap(schedule -> schedule.values().stream())
                .anyMatch(item -> item.order() == order);
    }

    private boolean isOrderScheduledInFixedSlot(Order order) {
        return fixedSlotPreparations.values().stream()
                .flatMap(List::stream)
                .anyMatch(item -> item.order() == order);
    }

    private Map<TimeSlot, OrderItem> getMutableCookSchedule(int cookIndex) {
        if (cookIndex < 0 || cookIndex >= cookSchedules.size())
            throw new IllegalArgumentException("Unknown cook index: " + cookIndex);

        return cookSchedules.get(cookIndex);
    }
}
