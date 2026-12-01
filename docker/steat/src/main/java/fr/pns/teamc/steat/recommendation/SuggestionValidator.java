package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.CatalogService;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.DishCategory;
import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;

import java.util.ArrayList;
import java.util.EnumSet;
import java.util.List;
import java.util.Optional;
import java.util.Set;

/**
 * Keeps only the raw suggestions that respect the business rules:
 * same restaurant as the order,
 * at most one dish per category, at most 2 dishes.
 * The order of the raw suggestions is preserved.
 */
public class SuggestionValidator {

    static final int MAX_SUGGESTIONS = 2;

    private final CatalogService catalogService;

    public SuggestionValidator(CatalogService catalogService) {
        this.catalogService = catalogService;
    }

    public List<Dish> validate(Order order, List<Dish> rawSuggestions) {
        if (rawSuggestions == null || rawSuggestions.isEmpty()) {
            return List.of();
        }
        Optional<Restaurant> restaurant = findRestaurantOf(order);
        if (restaurant.isEmpty()) {
            return List.of();
        }

        List<Dish> validated = new ArrayList<>();
        Set<DishCategory> usedCategories = EnumSet.noneOf(DishCategory.class);
        for (Dish dish : rawSuggestions) {
            if (validated.size() == MAX_SUGGESTIONS) {
                break;
            }
            if (dish != null
                    && restaurant.get().getDishes().anyMatch(dish::equals)
                    && usedCategories.add(dish.category())) {
                validated.add(dish);
            }
        }
        return List.copyOf(validated);
    }

    // The order does not know its restaurant: it is the one whose menu contains the ordered dishes
    private Optional<Restaurant> findRestaurantOf(Order order) {
        List<OrderItem> items = order.getOrderItems();
        if (items.isEmpty()) {
            return Optional.empty();
        }
        Dish firstDish = items.getFirst().dish();
        return catalogService.getRestaurants()
                .filter(restaurant -> restaurant.getDishes().anyMatch(firstDish::equals))
                .findFirst();
    }
}
