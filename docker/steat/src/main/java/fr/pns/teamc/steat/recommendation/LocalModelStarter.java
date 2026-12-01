package fr.pns.teamc.steat.recommendation;

import com.fasterxml.jackson.databind.ObjectMapper;

import java.io.IOException;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.util.logging.Logger;

/**
 * When the AI service is local (Ollama on localhost), makes it ready when the backend starts, in a background thread:
 * 1. if the service does not answer, starts "ollama serve" (if "ollama" is in the PATH);
 * 2. sends a tiny request so that the model is loaded in memory (otherwise the first recommendation
 *    would be too slow and use the fallback).
 * Nothing here can make the backend fail: errors are only logged.
 */
public class LocalModelStarter {

    private static final Logger logger = Logger.getLogger("LocalModelStarter");
    private static final ObjectMapper MAPPER = new ObjectMapper();
    static final int MAX_WAIT_FOR_SERVICE_MS = 15_000;
    static final int POLL_MS = 500;

    private final URI endpoint;
    private final String model;
    private final String apiKey;
    private final Runnable serviceLauncher;
    private final HttpClient http = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(1)).build();

    LocalModelStarter(URI endpoint, String apiKey, String model, Runnable serviceLauncher) {
        this.endpoint = endpoint;
        this.apiKey = apiKey;
        this.model = model;
        this.serviceLauncher = serviceLauncher;
    }

    /** Starts the preparation in a daemon thread; returns null when the AI is not local. */
    public static Thread startInBackground(URI endpoint, String apiKey, String model) {
        if (!isLocal(endpoint)) {
            return null;
        }
        LocalModelStarter starter = new LocalModelStarter(endpoint, apiKey, model, LocalModelStarter::launchOllama);
        Thread thread = new Thread(starter::prepare, "local-model-starter");
        thread.setDaemon(true);
        thread.start();
        return thread;
    }

    static boolean isLocal(URI endpoint) {
        String host = endpoint.getHost();
        return "localhost".equalsIgnoreCase(host) || "127.0.0.1".equals(host);
    }

    /** Synchronous version (used by the thread and by the tests). Returns true when the model answered. */
    boolean prepare() {
        try {
            if (!isServiceUp() && !startService()) {
                return false;
            }
            return warmUp();
        } catch (RuntimeException e) {
            logger.warning("Local AI preparation failed: " + e.getMessage());
            return false;
        }
    }

    private boolean startService() {
        try {
            serviceLauncher.run();
        } catch (RuntimeException e) {
            logger.warning("Cannot start Ollama (is it installed and in the PATH?): " + e.getMessage());
            return false;
        }
        for (int waited = 0; waited < MAX_WAIT_FOR_SERVICE_MS; waited += POLL_MS) {
            if (isServiceUp()) {
                return true;
            }
            try {
                Thread.sleep(POLL_MS);
            } catch (InterruptedException e) {
                Thread.currentThread().interrupt();
                return false;
            }
        }
        logger.warning("Ollama did not answer after " + MAX_WAIT_FOR_SERVICE_MS + " ms");
        return false;
    }

    static void launchOllama() {
        try {
            new ProcessBuilder("ollama", "serve")
                    .redirectErrorStream(true)
                    .redirectOutput(ProcessBuilder.Redirect.DISCARD)
                    .start();
            logger.info("Started 'ollama serve'");
        } catch (IOException e) {
            throw new IllegalStateException(e.getMessage(), e);
        }
    }

    private boolean isServiceUp() {
        try {
            URI root = URI.create(endpoint.getScheme() + "://" + endpoint.getAuthority() + "/");
            HttpResponse<Void> response = http.send(
                    HttpRequest.newBuilder(root).timeout(Duration.ofSeconds(1)).GET().build(),
                    HttpResponse.BodyHandlers.discarding());
            return response.statusCode() == 200;
        } catch (IOException e) {
            return false;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            return false;
        }
    }

    private boolean warmUp() {
        try {
            var body = MAPPER.createObjectNode();
            body.put("model", model);
            body.put("max_tokens", 1);
            body.putArray("messages").addObject().put("role", "user").put("content", "hi");
            HttpRequest.Builder request = HttpRequest.newBuilder(endpoint)
                    .timeout(Duration.ofSeconds(60))
                    .header("Content-Type", "application/json")
                    .POST(HttpRequest.BodyPublishers.ofString(MAPPER.writeValueAsString(body)));
            if (apiKey != null && !apiKey.isBlank()) {
                request.header("Authorization", "Bearer " + apiKey);
            }
            HttpResponse<Void> response = http.send(request.build(), HttpResponse.BodyHandlers.discarding());
            boolean ok = response.statusCode() == 200;
            logger.info(ok ? "Local AI model '" + model + "' is ready"
                    : "Warm-up of model '" + model + "' returned HTTP " + response.statusCode());
            return ok;
        } catch (IOException e) {
            logger.warning("Warm-up of the local AI model failed: " + e.getMessage());
            return false;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            return false;
        }
    }
}
