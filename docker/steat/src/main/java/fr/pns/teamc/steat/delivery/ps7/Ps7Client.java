package fr.pns.teamc.steat.delivery.ps7;

import com.fasterxml.jackson.databind.DeserializationFeature;
import com.fasterxml.jackson.databind.ObjectMapper;

import java.io.IOException;
import java.net.URI;
import java.net.URLEncoder;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.time.Instant;

public class Ps7Client {

    static final Duration TIMEOUT = Duration.ofSeconds(60);
    private static final int MAX_ERROR_LENGTH = 300;

    private final String coreUrl;
    private final String orderUrl;
    private final HttpClient http;
    private final ObjectMapper mapper = new ObjectMapper()
            .disable(DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES);

    public Ps7Client(String coreUrl, String orderUrl) {
        this(coreUrl, orderUrl, HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(5)).build());
    }

    public Ps7Client(String coreUrl, String orderUrl, HttpClient http) {
        if (coreUrl == null || coreUrl.isBlank()) throw new IllegalArgumentException("The PS7 Core URL is missing");
        if (orderUrl == null || orderUrl.isBlank()) throw new IllegalArgumentException("The PS7 Order URL is missing");
        this.coreUrl = withoutTrailingSlash(coreUrl);
        this.orderUrl = withoutTrailingSlash(orderUrl);
        this.http = http;
    }

    public Ps7Quote requestQuote(Ps7DeliveryRequest request) {
        if (request == null) throw new IllegalArgumentException("The delivery request cannot be null");
        return send(post(coreUrl + "/delivery/request", toJson(request)), Ps7Quote.class);
    }

    public Ps7Job acceptQuote(String quoteId) {
        return send(post(coreUrl + "/quotes/" + encode(quoteId) + "/accept", ""), Ps7Job.class);
    }

    public Ps7Job runDemoDelivery(String jobId, Instant readyAt) {
        String url = orderUrl + "/orders/" + encode(jobId) + "/demo?readyAt=" + encode(readyAt.toString());
        return send(post(url, "", Duration.ofMinutes(3)), Ps7Job.class);
    }

    public Ps7Job getOrder(String jobId) {
        HttpRequest request = HttpRequest.newBuilder(URI.create(orderUrl + "/orders/" + encode(jobId)))
                .timeout(TIMEOUT)
                .GET()
                .build();
        return send(request, Ps7Job.class);
    }

    private HttpRequest post(String url, String body) {
        return post(url, body, TIMEOUT);
    }

    private HttpRequest post(String url, String body, Duration timeout) {
        return HttpRequest.newBuilder(URI.create(url))
                .timeout(timeout)
                .header("Content-Type", "application/json")
                .POST(HttpRequest.BodyPublishers.ofString(body, StandardCharsets.UTF_8))
                .build();
    }

    private <T> T send(HttpRequest request, Class<T> type) {
        HttpResponse<String> response;
        try {
            response = http.send(request, HttpResponse.BodyHandlers.ofString(StandardCharsets.UTF_8));
        } catch (IOException e) {
            throw new Ps7Exception("PS7 cannot be reached at " + request.uri(), e);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            throw new Ps7Exception("The call to PS7 was interrupted: " + request.uri(), e);
        }

        if (response.statusCode() < 200 || response.statusCode() >= 300) {
            throw new Ps7Exception(response.statusCode(),
                    "PS7 answered " + response.statusCode() + " to " + request.method() + " " + request.uri().getPath()
                            + ": " + shorten(response.body()));
        }
        try {
            return mapper.readValue(response.body(), type);
        } catch (IOException e) {
            throw new Ps7Exception(response.statusCode(), "PS7 sent an answer that cannot be read: " + shorten(response.body()));
        }
    }

    private String toJson(Object value) {
        try {
            return mapper.writeValueAsString(value);
        } catch (IOException e) {
            throw new IllegalArgumentException("The request cannot be written as JSON", e);
        }
    }

    private static String encode(String id) {
        if (id == null || id.isBlank()) throw new IllegalArgumentException("The PS7 id cannot be empty");
        return URLEncoder.encode(id, StandardCharsets.UTF_8).replace("+", "%20");
    }

    private static String withoutTrailingSlash(String url) {
        return url.endsWith("/") ? url.substring(0, url.length() - 1) : url;
    }

    private static String shorten(String body) {
        if (body == null) return "";
        String text = body.strip();
        return text.length() > MAX_ERROR_LENGTH ? text.substring(0, MAX_ERROR_LENGTH) + "..." : text;
    }
}
