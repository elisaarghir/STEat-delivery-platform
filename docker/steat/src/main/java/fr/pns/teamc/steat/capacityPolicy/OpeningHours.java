package fr.pns.teamc.steat.capacityPolicy;

import java.time.LocalDateTime;
import java.time.LocalTime;

public record OpeningHours(LocalTime openingTime, LocalTime closingTime, int numberOfCooks) {
    public OpeningHours {
        if (openingTime == null) throw new IllegalArgumentException("Opening time cannot be null");
        if (closingTime == null) throw new IllegalArgumentException("Closing time cannot be null");
        if (!openingTime.isBefore(closingTime)) throw new IllegalArgumentException("Opening time must be before closing time");
        if (numberOfCooks <= 0) throw new IllegalArgumentException("Number of cooks must be strictly positive");
    }

    public boolean isOpenAt(LocalDateTime dateTime) {
        if (dateTime == null) throw new IllegalArgumentException("Date and time cannot be null");

        LocalTime time = dateTime.toLocalTime();

        return !time.isBefore(openingTime) && time.isBefore(closingTime);
    }
}
