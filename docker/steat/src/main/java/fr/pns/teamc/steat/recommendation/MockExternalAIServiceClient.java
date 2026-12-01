package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.CatalogService;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Random;

/**
 * Mock of the external AI service.
 * Like a real external service, it knows nothing about the menu rules:
 * it returns raw suggestions (at most 3, picked randomly in the whole catalog)
 * that may be from another restaurant or of the same category.
 * Filtering them is the job of SuggestionValidator.
 */
public class MockExternalAIServiceClient implements ExternalAIServiceClient {

    static final int MAX_RAW_SUGGESTIONS = 3;

    private final CatalogService catalogService;
    private final Random random;

    public MockExternalAIServiceClient(CatalogService catalogService, Random random) {
        this.catalogService = catalogService;
        this.random = random;
    }

    public MockExternalAIServiceClient(CatalogService catalogService) {
        this(catalogService, new Random());
    }

    @Override
    public List<Dish> getSuggestions(Order order) {
        List<Dish> alreadyOrdered = order.getOrderItems().stream()
                .map(OrderItem::dish)
                .toList();

        List<Dish> candidates = new ArrayList<>(catalogService.getRestaurants()
                .flatMap(restaurant -> restaurant.getDishes())
                .filter(dish -> !alreadyOrdered.contains(dish))
                .distinct()
                .toList());

        Collections.shuffle(candidates, random);
        return List.copyOf(candidates.subList(0, Math.min(MAX_RAW_SUGGESTIONS, candidates.size())));
    }
}
