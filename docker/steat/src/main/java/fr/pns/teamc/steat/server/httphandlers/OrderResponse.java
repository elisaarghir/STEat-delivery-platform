package fr.pns.teamc.steat.server.httphandlers;

import fr.pns.teamc.steat.delivery.DeliveryStatus;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.order.OrderItem;
import fr.pns.teamc.steat.other.Location;

import java.time.LocalTime;
import java.util.List;
import java.util.UUID;

public record OrderResponse(UUID id,
                            UUID userId,
                            String userName,
                            UUID restaurantId,
                            String restaurantName,
                            List<Item> items,
                            int totalPrice,
                            LocalTime deliveryTime,
                            Location deliveryLocation,
                            boolean validated,
                            boolean paid,
                            String deliveryId,
                            DeliveryStatus deliveryStatus) {

    public record Item(String dishName, int amount, int totalPrice) {
        static Item from(OrderItem item) {
            return new Item(item.dish().name(), item.amount(), item.getTotalPrice());
        }
    }

    static OrderResponse from(OrderStore.Entry entry, OrderInfos saved) {
        Order order = entry.order();
        return new OrderResponse(
                entry.id(),
                entry.user().id(),
                entry.user().name(),
                order.getRestaurant().getId(),
                order.getRestaurant().getName(),
                order.getOrderItems().stream().map(Item::from).toList(),
                order.getOrderItems().stream().mapToInt(OrderItem::getTotalPrice).sum(),
                order.getDeliveryTime(),
                order.getDeliveryLocation(),
                order.isValidated(),
                saved != null,
                saved == null ? null : saved.deliveryInfos().deliveryId(),
                saved == null ? null : saved.deliveryStatus());
    }
}
