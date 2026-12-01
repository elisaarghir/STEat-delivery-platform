package fr.pns.teamc.steat.capacityPolicy;

import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;

import java.time.DayOfWeek;
import java.time.Duration;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Optional;

public class WorkloadCapacityPolicy implements CapacityPolicy {

    @Override
    public LocalDateTime getPreparationTime(Order order, Restaurant restaurant, LocalDateTime evaluationTime) {
        validateRequest(order, restaurant, evaluationTime);
        return findPreparationTime(order, restaurant, evaluationTime, false);
    }

    @Override
    public LocalDateTime reservePreparation(Order order, Restaurant restaurant, LocalDateTime evaluationTime) {
        validateRequest(order, restaurant, evaluationTime);
        return findPreparationTime(order, restaurant, evaluationTime, true);
    }

    private void validateRequest(Order order, Restaurant restaurant, LocalDateTime evaluationTime) {
        if (order == null) throw new IllegalArgumentException("Order cannot be null");
        if (restaurant == null) throw new IllegalArgumentException("Restaurant cannot be null");
        if (evaluationTime == null) throw new IllegalArgumentException("Evaluation time cannot be null");
        if (order.getOrderItems().isEmpty()) throw new IllegalArgumentException("Order cannot be empty");
    }

    private LocalDateTime findPreparationTime(Order order, Restaurant restaurant, LocalDateTime evaluationTime, boolean reserve) {
        if (!canFitInAnEmptyOpeningPeriod(order, restaurant.getOpeningSchedule()))
            throw new IllegalStateException("No opening period has enough workload capacity");

        for (LocalDate date = evaluationTime.toLocalDate(); ; date = date.plusDays(1)) {

            for (OpeningHours openingHours : restaurant.getOpeningSchedule().getOpeningHours(date.getDayOfWeek())) {
                LocalDateTime openingTime = date.atTime(openingHours.openingTime());
                LocalDateTime closingTime = date.atTime(openingHours.closingTime());

                if (!closingTime.isAfter(evaluationTime)) continue;

                Optional<LocalDateTime> completionTime = calculateCompletionTime(order, restaurant.getPreparationSchedule(), openingHours.numberOfCooks(), latest(openingTime, evaluationTime), closingTime, reserve);

                if (completionTime.isPresent()) return completionTime.get();
            }
        }
    }

    private boolean canFitInAnEmptyOpeningPeriod(Order order, OpeningSchedule openingSchedule) {
        for (DayOfWeek day : DayOfWeek.values())
            for (OpeningHours openingHours : openingSchedule.getOpeningHours(day))
                if (canFitInEmptyOpeningPeriod(order, openingHours)) return true;

        return false;
    }

    private boolean canFitInEmptyOpeningPeriod(Order order, OpeningHours openingHours) {
        int periodDuration = (int) Duration.between(openingHours.openingTime(), openingHours.closingTime()).toMinutes();
        List<Integer> cookWorkloads = new ArrayList<>();

        for (int cookIndex = 0; cookIndex < openingHours.numberOfCooks(); cookIndex++)
            cookWorkloads.add(0);

        for (OrderItem orderItem : order.getOrderItems()) {
            for (int unit = 0; unit < orderItem.amount(); unit++) {
                int cookIndex = getLeastLoadedCook(cookWorkloads);
                int workload = cookWorkloads.get(cookIndex) + orderItem.dish().preparationTime();

                if (workload > periodDuration) return false;
                cookWorkloads.set(cookIndex, workload);
            }
        }

        return true;
    }

    private Optional<LocalDateTime> calculateCompletionTime(Order order, PreparationSchedule preparationSchedule, int numberOfCooks, LocalDateTime earliestStartTime, LocalDateTime closingTime, boolean reserve) {
        List<LocalDateTime> cookAvailability = new ArrayList<>();
        List<Map<TimeSlot, OrderItem>> plannedPreparations = new ArrayList<>();

        for (int cookIndex = 0; cookIndex < numberOfCooks; cookIndex++) {
            cookAvailability.add(getCookAvailability(preparationSchedule.getCookSchedule(cookIndex), earliestStartTime, closingTime));
            plannedPreparations.add(new LinkedHashMap<>());
        }

        LocalDateTime completionTime = earliestStartTime;

        for (OrderItem orderItem : order.getOrderItems()) {
            for (int unit = 0; unit < orderItem.amount(); unit++) {
                int cookIndex = getFirstAvailableCook(cookAvailability);
                LocalDateTime preparationStart = cookAvailability.get(cookIndex);
                LocalDateTime preparationEnd = preparationStart.plusMinutes(orderItem.dish().preparationTime());

                if (preparationEnd.isAfter(closingTime)) return Optional.empty();

                plannedPreparations.get(cookIndex).put(new TimeSlot(preparationStart, preparationEnd), orderItem);
                cookAvailability.set(cookIndex, preparationEnd);
                if (preparationEnd.isAfter(completionTime)) completionTime = preparationEnd;
            }
        }

        if (reserve)
            for (int cookIndex = 0; cookIndex < plannedPreparations.size(); cookIndex++)
                for (Map.Entry<TimeSlot, OrderItem> preparation : plannedPreparations.get(cookIndex).entrySet())
                    preparationSchedule.addPreparation(cookIndex, preparation.getKey(), preparation.getValue());

        return Optional.of(completionTime);
    }

    private LocalDateTime getCookAvailability(Map<TimeSlot, OrderItem> cookSchedule, LocalDateTime earliestStartTime, LocalDateTime closingTime) {
        return cookSchedule.keySet().stream()
                .filter(timeSlot -> timeSlot.startTime().isBefore(closingTime) && timeSlot.endTime().isAfter(earliestStartTime))
                .map(TimeSlot::endTime)
                .max(LocalDateTime::compareTo)
                .map(endTime -> latest(endTime, earliestStartTime))
                .orElse(earliestStartTime);
    }

    private int getFirstAvailableCook(List<LocalDateTime> cookAvailability) {
        int firstAvailableCook = 0;

        for (int cookIndex = 1; cookIndex < cookAvailability.size(); cookIndex++)
            if (cookAvailability.get(cookIndex).isBefore(cookAvailability.get(firstAvailableCook)))
                firstAvailableCook = cookIndex;

        return firstAvailableCook;
    }

    private int getLeastLoadedCook(List<Integer> cookWorkloads) {
        int leastLoadedCook = 0;

        for (int cookIndex = 1; cookIndex < cookWorkloads.size(); cookIndex++)
            if (cookWorkloads.get(cookIndex) < cookWorkloads.get(leastLoadedCook))
                leastLoadedCook = cookIndex;

        return leastLoadedCook;
    }

    private LocalDateTime latest(LocalDateTime first, LocalDateTime second) {
        return first.isAfter(second) ? first : second;
    }

}
