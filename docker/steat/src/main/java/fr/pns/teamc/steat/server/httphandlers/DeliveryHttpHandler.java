package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.delivery.DeliveryEvent;
import fr.pns.teamc.steat.delivery.DeliveryStatus;
import fr.pns.teamc.steat.delivery.ps7.HttpDeliveryService;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.other.Location;
import fr.pns.teamc.steat.server.JaxsonUtils;

import java.io.IOException;
import java.time.LocalTime;
import java.util.UUID;
import java.util.logging.Logger;

import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.readBody;
import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.requireMethod;

/**
 * Handler for the "/api/delivery" context:
 * - GET  /api/delivery/locations           : returns the delivery locations
 * - POST /api/delivery/{orderId}/location  : chooses the delivery location (to do before asking for the times),
 *                                            body = {"city": "...", "road": "...", "number": 1}
 * - GET  /api/delivery/{orderId}/times     : returns the delivery times available for the chosen location (409 if no location yet)
 * - POST /api/delivery/{orderId}/time      : chooses the delivery time, body = {"time": "12:30"}
 * - POST /api/delivery/{orderId}/choose    : chooses the delivery location then the time in one call,
 *                                            body = {"time": "12:30", "location": {"city": "...", "road": "...", "number": 1}}
 * - GET  /api/delivery/{orderId}/tracking  : returns the delivery id and status of a paid order
 * - POST /api/delivery/{deliveryId}/simulate : accelerates a paid delivery waiting for a courier
 */
public class DeliveryHttpHandler implements HttpHandler {

    private static final String BASE_PATH = "/api/delivery";

    private final Session session;
    private final OrderStore orders;
    private final Logger logger = Logger.getLogger("DeliveryHandler");

    public DeliveryHttpHandler(Session session, OrderStore orders) {
        this.session = session;
        this.orders = orders;
    }

    public record DeliveryChoiceRequest(LocalTime time, Location location) {}

    public record TimeChoiceRequest(LocalTime time) {}

    public record TrackingResponse(UUID orderId, String deliveryId, DeliveryStatus status) {}

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        HttpRequests.dispatch(exchange, BASE_PATH, logger, this::route);
    }

    private void route(HttpExchange exchange, String method, String sub) throws IOException {
        if (sub.equals("/locations")) {
            requireMethod(method, "GET");
            HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(session.getDeliveryLocations()));
            return;
        }

        HttpRequests.IdRoute route = HttpRequests.IdRoute.parse(sub);
        switch (route.action()) {
            case "location" -> { requireMethod(method, "POST"); chooseLocation(exchange, orders.get(route.id())); }
            case "times" -> { requireMethod(method, "GET"); times(exchange, orders.get(route.id())); }
            case "time" -> { requireMethod(method, "POST"); chooseTime(exchange, orders.get(route.id())); }
            case "choose" -> { requireMethod(method, "POST"); choose(exchange, orders.get(route.id())); }
            case "tracking" -> { requireMethod(method, "GET"); tracking(exchange, orders.get(route.id())); }
            case "simulate" -> { requireMethod(method, "POST"); simulate(exchange, route.id()); }
            default -> throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown route");
        }
    }

    private void simulate(HttpExchange exchange, String deliveryId) throws IOException {
        if (!(session.getDeliveryService() instanceof HttpDeliveryService ps7)) {
            throw new ApiException(409, "This delivery is not handled by PS7.");
        }
        DeliveryEvent event = ps7.simulateDelivery(deliveryId);
        HttpResponses.sendJson(exchange, 202, JaxsonUtils.toJson(event.status()));
    }

    private void times(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(session.getAvailableDeliveryTimes(entry.order())));
    }

    private void choose(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        DeliveryChoiceRequest request = readBody(exchange, DeliveryChoiceRequest.class);
        if (request.time() == null || request.location() == null) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Fields 'time' and 'location' are required");
        }
        session.chooseDeliveryLocation(entry.order(), request.location());
        session.chooseDeliveryTime(entry.order(), request.time());
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(orders.toResponse(entry)));
    }

    private void chooseLocation(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        Location location = readBody(exchange, Location.class);
        session.chooseDeliveryLocation(entry.order(), location);
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(orders.toResponse(entry)));
    }

    private void chooseTime(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        TimeChoiceRequest request = readBody(exchange, TimeChoiceRequest.class);
        if (request.time() == null) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Field 'time' is required");
        }
        session.chooseDeliveryTime(entry.order(), request.time());
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(orders.toResponse(entry)));
    }

    private void tracking(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        OrderInfos saved = orders.saved(entry);
        if (saved == null) {
            throw new ApiException(409, "The order is not paid yet");
        }
        TrackingResponse response = new TrackingResponse(entry.id(), saved.deliveryInfos().deliveryId(), saved.deliveryStatus());
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(response));
    }
}
