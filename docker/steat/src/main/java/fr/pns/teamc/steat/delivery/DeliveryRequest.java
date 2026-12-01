package fr.pns.teamc.steat.delivery;

import fr.pns.teamc.steat.other.Location;

import java.time.LocalDate;
import java.time.LocalTime;

public record DeliveryRequest(Location pickupLocation, Location deliveryLocation, LocalTime requestedTime, String recipientName,
                              LocalDate deliveryDate) {
    public DeliveryRequest(Location pickupLocation, Location deliveryLocation, LocalTime requestedTime, String recipientName) {
        this(pickupLocation, deliveryLocation, requestedTime, recipientName, null);
    }

    public DeliveryRequest {
        if (pickupLocation == null) throw new IllegalArgumentException("Pickup location cannot be null");
        if (deliveryLocation == null) throw new IllegalArgumentException("Delivery location cannot be null");
        if (requestedTime == null) throw new IllegalArgumentException("Requested time cannot be null");
        if (recipientName == null || recipientName.isBlank()) throw new IllegalArgumentException("Recipient name cannot be empty");
    }
}
