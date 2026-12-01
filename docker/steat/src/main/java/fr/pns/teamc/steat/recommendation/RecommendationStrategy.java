package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.user.UserProfile;

import java.util.List;

public interface RecommendationStrategy {
    List<Dish> suggest(Order order);

    /** Same as suggest(order), but a strategy may also use the habits of the user. By default the user is ignored. */
    default List<Dish> suggest(UserProfile user, Order order) {
        return suggest(order);
    }
}
