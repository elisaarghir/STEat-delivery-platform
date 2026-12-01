package fr.pns.teamc.steat.delivery.ps7;

import com.fasterxml.jackson.annotation.JsonIgnoreProperties;

@JsonIgnoreProperties(ignoreUnknown = true)
public record Ps7Quote(String id, double price, String currency, int estimatedDeliveryMinutes, double distanceMeters,
                       String validUntil, String requestedDeliveryTime) {
}
