package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.DishCategory;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.order.OrderItem;

import java.util.Comparator;
import java.util.EnumMap;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/**
 * What we know about the habits of a user, computed from the past orders:
 * number of orders, average price of an order and of a dish, most ordered dishes and categories.
 * A user without history has the EMPTY profile.
 */
public record UserTasteProfile(int orderCount,
                               int averageOrderPrice,
                               int averageDishPrice,
                               List<String> favoriteDishes,
                               List<DishCategory> favoriteCategories) {

    static final int MAX_FAVORITE_DISHES = 3;
    static final int MAX_FAVORITE_CATEGORIES = 2;

    public static final UserTasteProfile EMPTY = new UserTasteProfile(0, 0, 0, List.of(), List.of());

    public boolean isEmpty() {
        return orderCount == 0;
    }

    public static UserTasteProfile from(List<OrderInfos> history) {
        if (history == null || history.isEmpty()) {
            return EMPTY;
        }
        int totalOrdersPrice = 0;
        int totalDishPrice = 0;
        int totalDishes = 0;
        Map<String, Integer> dishCount = new HashMap<>();
        Map<DishCategory, Integer> categoryCount = new EnumMap<>(DishCategory.class);

        for (OrderInfos pastOrder : history) {
            for (OrderItem item : pastOrder.kart()) {
                Dish dish = item.dish();
                totalOrdersPrice += item.getTotalPrice();
                totalDishPrice += dish.cost() * item.amount();
                totalDishes += item.amount();
                dishCount.merge(dish.name(), item.amount(), Integer::sum);
                categoryCount.merge(dish.category(), item.amount(), Integer::sum);
            }
        }
        if (totalDishes == 0) {
            return EMPTY;
        }
        List<String> favoriteDishes = dishCount.entrySet().stream()
                .sorted(Map.Entry.<String, Integer>comparingByValue().reversed()
                        .thenComparing(Map.Entry.comparingByKey()))
                .limit(MAX_FAVORITE_DISHES)
                .map(Map.Entry::getKey)
                .toList();
        List<DishCategory> favoriteCategories = categoryCount.entrySet().stream()
                .sorted(Map.Entry.<DishCategory, Integer>comparingByValue().reversed()
                        .thenComparing(Map.Entry.comparingByKey(Comparator.naturalOrder())))
                .limit(MAX_FAVORITE_CATEGORIES)
                .map(Map.Entry::getKey)
                .toList();
        return new UserTasteProfile(history.size(),
                Math.round((float) totalOrdersPrice / history.size()),
                Math.round((float) totalDishPrice / totalDishes),
                favoriteDishes, favoriteCategories);
    }
}
