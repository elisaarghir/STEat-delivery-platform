package fr.pns.teamc.steat.delivery;

import fr.pns.teamc.steat.other.Location;

import java.time.LocalDate;
import java.time.LocalTime;

public record DeliveryInfos(LocalTime time, Location location, String deliveryId, LocalDate deliveryDate) {
    public DeliveryInfos(LocalTime time, Location location, String deliveryId) {
        this(time, location, deliveryId, null);
    }
}
