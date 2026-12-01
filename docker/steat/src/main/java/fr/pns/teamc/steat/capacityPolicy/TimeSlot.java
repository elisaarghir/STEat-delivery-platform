package fr.pns.teamc.steat.capacityPolicy;

import java.time.LocalDateTime;

public record TimeSlot(LocalDateTime startTime, LocalDateTime endTime) {
    public TimeSlot {
        if (startTime == null) throw new IllegalArgumentException("Start time cannot be null");
        if (endTime == null) throw new IllegalArgumentException("End time cannot be null");
        if (!startTime.isBefore(endTime)) throw new IllegalArgumentException("Start time must be before end time");
    }

    public boolean overlaps(TimeSlot other) {
        if (other == null) throw new IllegalArgumentException("Time slot cannot be null");

        return startTime.isBefore(other.endTime()) && endTime.isAfter(other.startTime());
    }
}
