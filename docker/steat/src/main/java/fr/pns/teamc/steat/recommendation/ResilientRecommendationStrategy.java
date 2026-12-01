package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.user.UserProfile;

import java.time.Duration;
import java.util.List;
import java.util.concurrent.atomic.AtomicReference;
import java.util.function.Function;
import java.util.logging.Logger;

/**
 * Isolates the rest of the application from the AI path.
 * The primary strategy (AI) is always called first, in its own thread, and we wait for it
 * at most "timeout". On exception, timeout or empty result, the fallback strategy is used instead.
 * suggest never throws: if everything fails, it returns an empty list (no recommendation).
 */
public class ResilientRecommendationStrategy implements RecommendationStrategy {

    static final Duration DEFAULT_TIMEOUT = Duration.ofSeconds(2);
    private static final Logger logger = Logger.getLogger("ResilientRecommendationStrategy");

    private final RecommendationStrategy primary;
    private final RecommendationStrategy fallback;
    private final Duration timeout;

    public ResilientRecommendationStrategy(RecommendationStrategy primary, RecommendationStrategy fallback,
                                           Duration timeout) {
        this.primary = primary;
        this.fallback = fallback;
        this.timeout = timeout;
    }

    public ResilientRecommendationStrategy(RecommendationStrategy primary, RecommendationStrategy fallback) {
        this(primary, fallback, DEFAULT_TIMEOUT);
    }

    @Override
    public List<Dish> suggest(Order order) {
        return suggestWith(strategy -> strategy.suggest(order));
    }

    @Override
    public List<Dish> suggest(UserProfile user, Order order) {
        return suggestWith(strategy -> strategy.suggest(user, order));
    }

    // "ask" tells how a strategy is called (with or without the user)
    private List<Dish> suggestWith(Function<RecommendationStrategy, List<Dish>> ask) {
        List<Dish> suggestions = trySuggestWithPrimary(ask);
        if (suggestions != null && !suggestions.isEmpty()) {
            return suggestions;
        }
        if (suggestions != null) {
            logger.info("AI gave no valid suggestion, using the fallback");
        }
        return suggestWithFallback(ask);
    }

    // returns null when the primary strategy failed or did not answer in time
    private List<Dish> trySuggestWithPrimary(Function<RecommendationStrategy, List<Dish>> ask) {
        // box to get the answer out of the thread (a lambda cannot assign a local variable)
        AtomicReference<List<Dish>> answer = new AtomicReference<>();

        Runnable askPrimary = () -> {
            try {
                answer.set(ask.apply(primary));
            } catch (RuntimeException e) {
                // the AI path failed: the answer stays null, the fallback will be used
                logger.warning("AI recommendation failed, using the fallback: " + e.getMessage());
            }
        };

        Thread thread = new Thread(askPrimary);
        thread.setDaemon(true); // a blocked AI call must never prevent the application from stopping
        thread.start();

        try {
            thread.join(timeout.toMillis()); // wait for the thread, at most "timeout"
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }

        if (thread.isAlive()) { // still running after the timeout: we stop waiting for it
            thread.interrupt();
            logger.warning("AI recommendation timed out after " + timeout.toMillis() + " ms, using the fallback");
            return null;
        }
        return answer.get();
    }

    private List<Dish> suggestWithFallback(Function<RecommendationStrategy, List<Dish>> ask) {
        try {
            List<Dish> suggestions = ask.apply(fallback);
            return suggestions == null ? List.of() : suggestions;
        } catch (RuntimeException e) {
            return List.of();
        }
    }
}
