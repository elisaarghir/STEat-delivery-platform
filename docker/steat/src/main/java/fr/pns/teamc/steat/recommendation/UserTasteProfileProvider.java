package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.order.OrderSaver;
import fr.pns.teamc.steat.user.UserProfile;

/** Builds the taste profile of a user from the orders saved in the OrderSaver. */
public class UserTasteProfileProvider {

    private final OrderSaver orderSaver;

    public UserTasteProfileProvider(OrderSaver orderSaver) {
        this.orderSaver = orderSaver;
    }

    public UserTasteProfile profileOf(UserProfile user) {
        if (user == null) {
            return UserTasteProfile.EMPTY;
        }
        return UserTasteProfile.from(orderSaver.getOrders(user).toList());
    }
}
