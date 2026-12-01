package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.delivery.DeliveryStatus;
import fr.pns.teamc.steat.monitoring.delivery.ResolutionStatus;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.server.JaxsonUtils;

import java.io.IOException;
import java.util.UUID;
import java.util.logging.Logger;

import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.readBody;
import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.requireMethod;

/**
 * GET /api/incident/{deliveryId}/status returns the resolution, if any.
 * POST /api/incident/{deliveryId}/resolve accepts {"action":"CANCEL"} or {"action":"REFUND"}.
 * Both routes use X-User-Id and the delivery ID from the customer's order history.
 */
public class IncidentHttpHandler implements HttpHandler {
    public static final String BASE_PATH = "/api/incident";
    private static final Logger LOGGER = Logger.getLogger("IncidentHandler");
    private final Session session;

    public IncidentHttpHandler(Session session) {
        this.session = session;
    }

    public record ResolveRequest(String action) {}
    public record IncidentResponse(String deliveryId, ResolutionStatus status) {}

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        HttpRequests.dispatch(exchange, BASE_PATH, LOGGER, this::route);
    }

    private void route(HttpExchange exchange, String method, String sub) throws IOException {
        if (!sub.startsWith("/")) {
            throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown incident route.");
        }
        var route = HttpRequests.IdRoute.parse(sub);
        switch (route.action()) {
            case "status" -> requireMethod(method, "GET");
            case "resolve" -> requireMethod(method, "POST");
            default -> throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown incident route.");
        }

        OrderInfos order = findCustomerOrder(exchange, route.id());
        if (route.action().equals("resolve")) {
            String action = readBody(exchange, ResolveRequest.class).action();
            switch (action == null ? "" : action) {
                case "CANCEL" -> cancel(order);
                case "REFUND" -> refund(order);
                default -> throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Action must be CANCEL or REFUND.");
            }
        }
        var response = new IncidentResponse(route.id(), session.getIncidentStatus(order).orElse(null));
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(response));
    }

    private OrderInfos findCustomerOrder(HttpExchange exchange, String deliveryId) {
        if (!deliveryId.matches("[A-Za-z0-9-]+")) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Invalid delivery ID.");
        }
        String header = exchange.getRequestHeaders().getFirst("X-User-Id");
        if (header == null || header.isBlank()) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "The X-User-Id header is required.");
        }
        UUID customerId;
        try {
            customerId = UUID.fromString(header);
        } catch (IllegalArgumentException e) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "X-User-Id must be a valid UUID.");
        }
        var customer = session.getUserManager().findById(customerId)
                .orElseThrow(() -> new ApiException(HttpUtils.NOT_FOUND_CODE, "Customer not found."));
        return session.getPreviousOrders(customer)
                .filter(order -> deliveryId.equals(order.deliveryInfos().deliveryId()))
                .findFirst()
                .orElseThrow(() -> new ApiException(HttpUtils.NOT_FOUND_CODE, "Order not found for this customer."));
    }

    private void cancel(OrderInfos order) {
        if (session.getIncidentStatus(order).isPresent()) {
            throw new ApiException(409, "An incident resolution already exists for this order.");
        }
        if (order.deliveryStatus() == DeliveryStatus.SUCCESS || order.deliveryStatus() == DeliveryStatus.FAILED) {
            throw new ApiException(409, "A completed or failed delivery cannot be cancelled.");
        }
        session.cancelOrder(order);
        ResolutionStatus status = session.getIncidentStatus(order).orElseThrow();
        if (status == ResolutionStatus.CLOSED_NO_REFUND) {
            throw new ApiException(409, "The delivery was closed without a refund because the customer was absent.");
        }
        if (status == ResolutionStatus.REFUND_FAILED) {
            throw refundRefused();
        }
    }

    private void refund(OrderInfos order) {
        ResolutionStatus status = session.getIncidentStatus(order)
                .orElseThrow(() -> new ApiException(409, "There is no failed refund to retry for this order."));
        if (status == ResolutionStatus.CLOSED_NO_REFUND) {
            throw new ApiException(409, "A refund is unavailable because the customer was absent.");
        }
        if (status == ResolutionStatus.CANCELLED_REFUNDED) {
            throw new ApiException(409, "This order has already been refunded.");
        }
        if (!session.requestRefund(order)) {
            if (session.getIncidentStatus(order).orElseThrow() == ResolutionStatus.CANCELLED_REFUNDED) {
                throw new ApiException(409, "This order has already been refunded.");
            }
            throw refundRefused();
        }
    }

    private ApiException refundRefused() {
        return new ApiException(402, "The payment service refused the refund. You can try again.");
    }
}
