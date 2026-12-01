package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.server.JaxsonUtils;
import fr.pns.teamc.steat.user.UserProfile;

import java.io.IOException;
import java.util.UUID;
import java.util.logging.Logger;

import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.readBody;
import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.requireMethod;

/**
 * Handler for the "/api/order" context:
 * - POST /api/order/create                : starts an order, body = {"userId": "...", "restaurantId": "..."}
 * - GET  /api/order/{id}/get              : returns the order
 * - POST /api/order/{id}/dish/add         : adds a dish to the order, body = {"dishName": "...", "amount": 2}
 * - GET  /api/order/{id}/recommendations  : returns the dishes recommended for the order
 * - POST /api/order/{id}/validate         : validates the order (delivery time and location must be chosen first)
 */
public class OrderHttpHandler implements HttpHandler {

    private static final String BASE_PATH = "/api/order";

    private final Session session;
    private final OrderStore orders;
    private final Logger logger = Logger.getLogger("OrderHandler");

    public OrderHttpHandler(Session session, OrderStore orders) {
        this.session = session;
        this.orders = orders;
    }

    public record CreateOrderRequest(UUID userId, UUID restaurantId) {}

    public record AddDishRequest(String dishName, Integer amount) {}

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        HttpRequests.dispatch(exchange, BASE_PATH, logger, this::route);
    }

    private void route(HttpExchange exchange, String method, String sub) throws IOException {
        if (sub.startsWith("/history/")) {
            requireMethod(method, "GET");
            var user = session.getUserManager().findById(UUID.fromString(sub.substring("/history/".length())))
                    .orElseThrow(() -> new ApiException(HttpUtils.NOT_FOUND_CODE, "User not found"));
            HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(
                    session.getPreviousOrders(user).map(OrderHistoryResponse::from).toList()));
            return;
        }
        if (sub.equals("/create")) {
            requireMethod(method, "POST");
            create(exchange);
            return;
        }

        HttpRequests.IdRoute route = HttpRequests.IdRoute.parse(sub);
        switch (route.action()) {
            case "get" -> { requireMethod(method, "GET"); sendOrder(exchange, HttpUtils.OK_CODE, orders.get(route.id())); }
            case "dish/add" -> { requireMethod(method, "POST"); addDish(exchange, orders.get(route.id())); }
            case "recommendations" -> { requireMethod(method, "GET"); recommendations(exchange, orders.get(route.id())); }
            case "validate" -> { requireMethod(method, "POST"); validate(exchange, orders.get(route.id())); }
            default -> throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown route");
        }
    }

    private void create(HttpExchange exchange) throws IOException {
        CreateOrderRequest request = readBody(exchange, CreateOrderRequest.class);
        if (request.userId() == null || request.restaurantId() == null) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Fields 'userId' and 'restaurantId' are required");
        }
        UserProfile user = session.getUserManager().findById(request.userId())
                .orElseThrow(() -> new ApiException(HttpUtils.NOT_FOUND_CODE, "User not found"));
        Restaurant restaurant = findRestaurant(request.restaurantId());

        OrderStore.Entry entry = orders.add(user, session.order(user, restaurant));
        sendOrder(exchange, HttpUtils.CREATED_CODE, entry);
    }

    private void addDish(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        AddDishRequest request = readBody(exchange, AddDishRequest.class);
        if (request.dishName() == null || request.dishName().isBlank() || request.amount() == null || request.amount() <= 0) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Fields 'dishName' and 'amount' (> 0) are required");
        }
        Dish dish = entry.order().getRestaurant().getDish(request.dishName());
        if (dish == null) {
            throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Dish not found: " + request.dishName());
        }
        entry.order().addDish(dish, request.amount());
        sendOrder(exchange, HttpUtils.OK_CODE, entry);
    }

    private void recommendations(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(session.getRecommendations(entry.user(), entry.order())));
    }

    private void validate(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        session.validateOrder(entry.order());
        sendOrder(exchange, HttpUtils.OK_CODE, entry);
    }

    private Restaurant findRestaurant(UUID id) {
        try {
            return session.getRestaurant(id);
        } catch (IllegalArgumentException e) {
            throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Restaurant not found");
        }
    }

    private void sendOrder(HttpExchange exchange, int status, OrderStore.Entry entry) throws IOException {
        HttpResponses.sendJson(exchange, status, JaxsonUtils.toJson(orders.toResponse(entry)));
    }
}
