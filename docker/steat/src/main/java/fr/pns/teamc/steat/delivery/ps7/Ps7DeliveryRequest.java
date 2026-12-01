package fr.pns.teamc.steat.delivery.ps7;

import com.fasterxml.jackson.annotation.JsonInclude;

import java.util.List;

@JsonInclude(JsonInclude.Include.NON_NULL)
public record Ps7DeliveryRequest(List<Item> items, Ps7Address restaurantAddress, Ps7Address userAddress,
                                 int preparationTimeMinutes, String requestedDeliveryTime) {

    public record Item(String name, int quantity) {}
}
