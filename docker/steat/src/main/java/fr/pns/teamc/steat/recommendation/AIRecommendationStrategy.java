package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.user.UserProfile;

import java.util.List;

/**
 * Asks the external AI service for raw suggestions, then keeps only the valid ones.
 * Failures of the external service are not handled here: they are propagated,
 * ResilientRecommendationStrategy is in charge of the fallback.
 * When a UserTasteProfileProvider is given, the habits of the user are sent to the AI too.
 */
public class AIRecommendationStrategy implements RecommendationStrategy {

    private final ExternalAIServiceClient aiServiceClient;
    private final SuggestionValidator validator;
    private final UserTasteProfileProvider profiles; // may be null: no user habits

    public AIRecommendationStrategy(ExternalAIServiceClient aiServiceClient, SuggestionValidator validator,
                                    UserTasteProfileProvider profiles) {
        this.aiServiceClient = aiServiceClient;
        this.validator = validator;
        this.profiles = profiles;
    }

    public AIRecommendationStrategy(ExternalAIServiceClient aiServiceClient, SuggestionValidator validator) {
        this(aiServiceClient, validator, null);
    }

    @Override
    public List<Dish> suggest(Order order) {
        List<Dish> rawSuggestions = aiServiceClient.getSuggestions(order);
        return validator.validate(order, rawSuggestions);
    }

    @Override
    public List<Dish> suggest(UserProfile user, Order order) {
        if (profiles == null) {
            return suggest(order);
        }
        List<Dish> rawSuggestions = aiServiceClient.getSuggestions(order, profiles.profileOf(user));
        return validator.validate(order, rawSuggestions);
    }
}
