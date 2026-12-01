package fr.pns.teamc.steat.recommendation;

import fr.pns.teamc.steat.catalog.CatalogService;

import java.net.URI;
import java.time.Duration;
import java.util.function.Function;

/**
 * Chooses the external AI client from environment variables:
 * STEATS_AI_URL (required to use a real AI), STEATS_AI_MODEL, STEATS_AI_KEY (optional).
 * Without STEATS_AI_URL, the mock is used (tests, CI, demo without AI).
 */
public final class AIClientFactory {

    static final Duration CLIENT_TIMEOUT = Duration.ofMillis(1800); // < 2 s bound of ResilientRecommendationStrategy

    private AIClientFactory() {}

    public static ExternalAIServiceClient create(CatalogService catalogService) {
        return create(catalogService, System::getenv);
    }

    static ExternalAIServiceClient create(CatalogService catalogService, Function<String, String> env) {
        String url = env.apply("STEATS_AI_URL");
        if (url == null || url.isBlank()) {
            return new MockExternalAIServiceClient(catalogService);
        }
        String model = env.apply("STEATS_AI_MODEL");
        return new LLMExternalAIServiceClient(URI.create(url), env.apply("STEATS_AI_KEY"),
                model == null || model.isBlank() ? "llama3.2" : model, CLIENT_TIMEOUT);
    }

    /**
     * If the AI is a local one (STEATS_AI_URL on localhost), starts Ollama if needed and loads the model
     * in the background. Disabled with STEATS_AI_AUTOSTART=false. Does nothing without STEATS_AI_URL.
     */
    public static void startLocalModel() {
        startLocalModel(System::getenv);
    }

    static Thread startLocalModel(Function<String, String> env) {
        String url = env.apply("STEATS_AI_URL");
        if (url == null || url.isBlank() || "false".equalsIgnoreCase(env.apply("STEATS_AI_AUTOSTART"))) {
            return null;
        }
        String model = env.apply("STEATS_AI_MODEL");
        return LocalModelStarter.startInBackground(URI.create(url), env.apply("STEATS_AI_KEY"),
                model == null || model.isBlank() ? "llama3.2" : model);
    }
}
