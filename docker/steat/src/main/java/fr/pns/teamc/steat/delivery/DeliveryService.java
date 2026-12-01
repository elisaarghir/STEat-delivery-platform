package fr.pns.teamc.steat.delivery;

import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.other.Location;

import java.time.LocalDateTime;
import java.time.LocalTime;
import java.util.List;

public interface DeliveryService {
    List<LocalTime> getAvailableSlots(Restaurant restaurant, Location deliveryLocation, LocalDateTime readyAt);
    List<Location> getDeliveryLocations();
    DeliveryInfos askForDelivery(DeliveryRequest request);
    void addDeliveryListener(DeliveryEventListener listener);
    void addBadDeliveryListener(BadDeliveryEventListener listener);
    DeliveryEvent completeDelivery(DeliveryInfos infos);
}
