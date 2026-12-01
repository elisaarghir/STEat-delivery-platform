package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.server.JaxsonUtils;

import java.io.IOException;
import java.util.logging.Logger;

import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.requireMethod;

/**
 * Handler for the "/api/payment" context:
 * - POST /api/payment/{orderId}/pay : pays the order and requests its delivery
 *                                     (402 if the payment is refused, 409 if the order is not validated or already paid)
 */
public class PaymentHttpHandler implements HttpHandler {

    private static final String BASE_PATH = "/api/payment";

    private final Session session;
    private final OrderStore orders;
    private final Logger logger = Logger.getLogger("PaymentHandler");

    public PaymentHttpHandler(Session session, OrderStore orders) {
        this.session = session;
        this.orders = orders;
    }

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        HttpRequests.dispatch(exchange, BASE_PATH, logger, this::route);
    }

    private void route(HttpExchange exchange, String method, String sub) throws IOException {
        HttpRequests.IdRoute route = HttpRequests.IdRoute.parse(sub);
        if (!route.action().equals("pay")) {
            throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown route");
        }
        requireMethod(method, "POST");
        pay(exchange, orders.get(route.id()));
    }

    private void pay(HttpExchange exchange, OrderStore.Entry entry) throws IOException {
        if (orders.saved(entry) != null) {
            throw new ApiException(409, "The order is already paid");
        }
        if (!session.completeOrder(entry.user(), entry.order())) {
            throw new ApiException(402, "The payment was refused");
        }
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(orders.toResponse(entry)));
    }
}
