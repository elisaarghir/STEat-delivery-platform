package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;

import java.util.List;

public interface ExternalAIServiceClient {
    List<Dish> getSuggestions(Order order);

    /** Same as getSuggestions(order), but the AI may also use the habits of the user. By default they are ignored. */
    default List<Dish> getSuggestions(Order order, UserTasteProfile profile) {
        return getSuggestions(order);
    }
}
