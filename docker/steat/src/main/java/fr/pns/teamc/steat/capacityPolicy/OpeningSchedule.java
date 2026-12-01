package fr.pns.teamc.steat.capacityPolicy;

import java.time.DayOfWeek;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.util.*;

public class OpeningSchedule {
    private final Map<DayOfWeek, List<OpeningHours>> hoursByDay;

    public OpeningSchedule() {
        hoursByDay = new EnumMap<>(DayOfWeek.class);
    }

    public void setOpeningHours(DayOfWeek day, List<OpeningHours> openingHours) {
        if (day == null) throw new IllegalArgumentException("Day cannot be null");
        if (openingHours == null) throw new IllegalArgumentException("Opening hours cannot be null");
        if (openingHours.stream().anyMatch(Objects::isNull)) throw new IllegalArgumentException("Opening hours cannot contain null");

        List<OpeningHours> sortedHours = openingHours.stream()
                .sorted(Comparator.comparing(OpeningHours::openingTime))
                .toList();

        for (int i = 1; i < sortedHours.size(); i++) {
            OpeningHours previous = sortedHours.get(i - 1);
            OpeningHours current = sortedHours.get(i);

            if (current.openingTime().isBefore(previous.closingTime()))
                throw new IllegalArgumentException("Opening hours cannot overlap");
        }

        hoursByDay.put(day, sortedHours);
    }

    public List<OpeningHours> getOpeningHours(DayOfWeek day) {
        return hoursByDay.getOrDefault(day, List.of());
    }

    public boolean isOpenAt(LocalDateTime dateTime) {
        if (dateTime == null) throw new IllegalArgumentException("Date and time cannot be null");

        return getOpeningHours(dateTime.getDayOfWeek())
                .stream()
                .anyMatch(hours -> hours.isOpenAt(dateTime));
    }

    public boolean isOpenDuring(TimeSlot timeSlot) {
        if (timeSlot == null) throw new IllegalArgumentException("Time slot cannot be null");
        if (!timeSlot.startTime().toLocalDate().equals(timeSlot.endTime().toLocalDate())) return false;

        LocalTime startTime = timeSlot.startTime().toLocalTime();
        LocalTime endTime = timeSlot.endTime().toLocalTime();

        return getOpeningHours(timeSlot.startTime().getDayOfWeek()).stream()
                .anyMatch(hours -> !startTime.isBefore(hours.openingTime())
                        && !endTime.isAfter(hours.closingTime()));
    }

    public LocalDateTime getNextOpeningDateTime(LocalDateTime dateTime) {
        if (dateTime == null) throw new IllegalArgumentException("Date and time cannot be null");
        if (isOpenAt(dateTime)) return dateTime;

        for (int offset = 0; offset <= 7; offset++) {
            LocalDate date = dateTime.toLocalDate().plusDays(offset);
            LocalTime minimumTime = offset == 0 ? dateTime.toLocalTime() : LocalTime.MIN;

            for (OpeningHours hours : getOpeningHours(date.getDayOfWeek())) {
                if (!hours.openingTime().isBefore(minimumTime))
                    return date.atTime(hours.openingTime());
            }
        }

        throw new IllegalStateException("No opening hours configured");
    }
}
