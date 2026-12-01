package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;
import fr.pns.teamc.steat.order.OrderSaver;
import fr.pns.teamc.steat.user.UserManager;

import java.util.Comparator;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.stream.Collectors;

/**
 * Local rule, with no external dependency: suggests the dish most frequently ordered
 * together with a dish already in the order, restricted to the restaurant of the order.
 * The past orders of all the users are used.
 * On a tie, the dish with the smallest name is chosen, so that the result is deterministic.
 */
public class LocalFallbackStrategy implements RecommendationStrategy {

    private final OrderSaver orderSaver;
    private final UserManager userManager;
    private final SuggestionValidator validator;

    public LocalFallbackStrategy(OrderSaver orderSaver, UserManager userManager, SuggestionValidator validator) {
        this.orderSaver = orderSaver;
        this.userManager = userManager;
        this.validator = validator;
    }

    @Override
    public List<Dish> suggest(Order order) {
        Set<Dish> inOrder = dishesOf(order.getOrderItems());
        if (inOrder.isEmpty()) {
            return List.of();
        }

        // number of past orders in which each dish was bought together with a dish of the current order
        Map<Dish, Integer> coOrderCount = new HashMap<>();
        userManager.getUsers()
                .flatMap(orderSaver::getOrders)
                .map(orderInfos -> dishesOf(orderInfos.kart()))
                .filter(pastOrder -> pastOrder.stream().anyMatch(inOrder::contains))
                .forEach(pastOrder -> pastOrder.stream()
                        .filter(dish -> !inOrder.contains(dish))
                        .forEach(dish -> coOrderCount.merge(dish, 1, Integer::sum)));

        List<Dish> candidates = coOrderCount.entrySet().stream()
                .sorted(Map.Entry.<Dish, Integer>comparingByValue().reversed()
                        .thenComparing(entry -> entry.getKey().name(), Comparator.naturalOrder()))
                .map(Map.Entry::getKey)
                .toList();

        // the validator keeps only the dishes of the right restaurant that are available: take the first one
        return validator.validate(order, candidates).stream().limit(1).toList();
    }

    private static Set<Dish> dishesOf(List<OrderItem> items) {
        return items.stream().map(OrderItem::dish).collect(Collectors.toSet());
    }
}
