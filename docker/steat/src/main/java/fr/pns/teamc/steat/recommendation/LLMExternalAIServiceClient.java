package fr.pns.teamc.steat.recommendation;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderItem;

import java.io.IOException;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.util.ArrayList;
import java.util.List;
import java.util.logging.Logger;

/**
 * Real client of an external AI service (any "OpenAI-compatible" chat API:
 * a local Ollama, or an online provider with an API key).
 * It sends the restaurant name and a numbered list of candidate dishes (the menu without the dishes
 * already in the cart) and asks the model for numbers. A small model easily invents dish names,
 * but a number outside the list is ignored.
 * Any failure throws a RuntimeException: ResilientRecommendationStrategy then uses the fallback.
 */
public class LLMExternalAIServiceClient implements ExternalAIServiceClient {

    private static final ObjectMapper MAPPER = new ObjectMapper();
    private static final Logger logger = Logger.getLogger("LLMExternalAIServiceClient");

    private final HttpClient http;
    private final URI endpoint;
    private final String apiKey; // may be null (e.g. local Ollama)
    private final String model;
    private final Duration timeout;

    public LLMExternalAIServiceClient(URI endpoint, String apiKey, String model, Duration timeout) {
        this.http = HttpClient.newBuilder().connectTimeout(timeout).build();
        this.endpoint = endpoint;
        this.apiKey = apiKey;
        this.model = model;
        this.timeout = timeout;
    }

    @Override
    public List<Dish> getSuggestions(Order order) {
        return getSuggestions(order, UserTasteProfile.EMPTY);
    }

    @Override
    public List<Dish> getSuggestions(Order order, UserTasteProfile profile) {
        List<Dish> candidates = candidatesOf(order);
        if (candidates.isEmpty()) {
            return List.of();
        }
        try {
            HttpRequest.Builder request = HttpRequest.newBuilder(endpoint)
                    .timeout(timeout)
                    .header("Content-Type", "application/json")
                    .POST(HttpRequest.BodyPublishers.ofString(buildBody(order, candidates, profile)));
            if (apiKey != null && !apiKey.isBlank()) {
                request.header("Authorization", "Bearer " + apiKey);
            }
            HttpResponse<String> response = http.send(request.build(), HttpResponse.BodyHandlers.ofString());
            if (response.statusCode() != 200) {
                throw new IllegalStateException("AI service returned HTTP " + response.statusCode());
            }
            String answer = extractAnswer(response.body());
            List<Dish> dishes = toDishes(answer, candidates);
            logger.info("AI answer: " + answer.replaceAll("\\s+", " ") + " -> kept: "
                    + dishes.stream().map(Dish::name).toList());
            return dishes;
        } catch (IOException e) {
            throw new IllegalStateException("AI service unreachable: " + e.getMessage(), e);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt(); // timeout of the resilience layer
            throw new IllegalStateException("AI call interrupted", e);
        }
    }

    /** The menu of the restaurant without the dishes already in the cart. */
    static List<Dish> candidatesOf(Order order) {
        List<Dish> inCart = order.getOrderItems().stream().map(OrderItem::dish).toList();
        return order.getRestaurant().getDishes().filter(d -> !inCart.contains(d)).toList();
    }

    private String buildBody(Order order, List<Dish> candidates, UserTasteProfile profile) throws IOException {
        String inCart = String.join(", ", order.getOrderItems().stream().map(i -> i.dish().name()).toList());
        StringBuilder list = new StringBuilder();
        for (int i = 0; i < candidates.size(); i++) {
            Dish d = candidates.get(i);
            list.append(i + 1).append(". ").append(d.name())
                    .append(" (").append(d.category()).append(", ").append(d.cost()).append(" EUR)\n");
        }
        String prompt = "A customer is ordering at the restaurant \"" + order.getRestaurant().getName() + "\". "
                + "Dishes already in the cart: " + inCart + ".\n"
                + habits(order, profile)
                + "Candidate dishes:\n" + list
                + "Choose up to 2 candidate dishes that go well with the cart"
                + (profile == null || profile.isEmpty() ? ". " : " and fit the habits of the customer. ")
                + "Answer ONLY with a JSON array of the numbers of the chosen dishes, for example [1]. "
                + "Use only numbers from the list above.";
        var body = MAPPER.createObjectNode();
        body.put("model", model);
        body.put("temperature", 0.2);
        body.putArray("messages").addObject().put("role", "user").put("content", prompt);
        return MAPPER.writeValueAsString(body);
    }

    /** Describes the habits of the customer; empty text for a customer without history. */
    static String habits(Order order, UserTasteProfile profile) {
        if (profile == null || profile.isEmpty()) {
            return "";
        }
        int cartTotal = order.getOrderItems().stream().mapToInt(OrderItem::getTotalPrice).sum();
        return "Habits of the customer: " + profile.orderCount() + " past orders, "
                + "average order price " + profile.averageOrderPrice() + " EUR, "
                + "average dish price " + profile.averageDishPrice() + " EUR, "
                + "most ordered dishes " + profile.favoriteDishes() + ", "
                + "favorite categories " + profile.favoriteCategories() + ". "
                + "Current cart total: " + cartTotal + " EUR.\n";
    }

    private String extractAnswer(String json) throws IOException {
        JsonNode content = MAPPER.readTree(json).path("choices").path(0).path("message").path("content");
        if (content.isMissingNode() || content.isNull()) {
            throw new IllegalStateException("Unexpected AI response format");
        }
        return content.asText();
    }

    /**
     * Parses the model answer (a JSON array, possibly surrounded by text) into candidate dishes.
     * An element is a 1-based number in the candidate list, or (tolerated) a dish name.
     * Anything else is ignored.
     */
    static List<Dish> toDishes(String answer, List<Dish> candidates) throws IOException {
        int start = answer.indexOf('[');
        int end = answer.lastIndexOf(']');
        if (start < 0 || end < start) {
            throw new IllegalStateException("AI answer is not a list");
        }
        List<Dish> dishes = new ArrayList<>();
        for (JsonNode element : MAPPER.readTree(answer.substring(start, end + 1))) {
            Dish dish = fromElement(element, candidates);
            if (dish != null && !dishes.contains(dish)) {
                dishes.add(dish);
            }
        }
        return dishes;
    }

    private static Dish fromElement(JsonNode element, List<Dish> candidates) {
        String text = element.asText().trim();
        if (text.matches("\\d+")) {
            int number = Integer.parseInt(text);
            return number >= 1 && number <= candidates.size() ? candidates.get(number - 1) : null;
        }
        return candidates.stream().filter(d -> d.name().equalsIgnoreCase(text)).findFirst().orElse(null);
    }
}
