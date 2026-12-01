package fr.pns.teamc.steat.server.httphandlers;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.delivery.DeliveryInfos;
import fr.pns.teamc.steat.delivery.DeliveryStatus;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.order.OrderTiming;
import fr.pns.teamc.steat.other.Location;
import java.util.List;

/** DTO sans les références circulaires des objets métier OrderItem/Restaurant. */
public record OrderHistoryResponse(DeliveryInfos deliveryInfos, List<Item> kart,
                                   Restaurant restaurant, DeliveryStatus deliveryStatus, OrderTiming timing) {
    public record Item(Dish dish, int amount) {}
    public record Restaurant(String name, Location location) {}

    static OrderHistoryResponse from(OrderInfos order) {
        return new OrderHistoryResponse(order.deliveryInfos(),
                order.kart().stream().map(item -> new Item(item.dish(), item.amount())).toList(),
                new Restaurant(order.restaurant().getName(), order.restaurant().getLocation()), order.deliveryStatus(), order.timing());
    }
}
