package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.monitoring.AlertStore;
import fr.pns.teamc.steat.monitoring.FailureRateRule;
import fr.pns.teamc.steat.server.JaxsonUtils;

import java.io.IOException;
import java.util.logging.Logger;

import static fr.pns.teamc.steat.server.httphandlers.HttpRequests.requireMethod;

/**
 * Handler for the "/api/admin" context (delivery monitoring for the campus administrators):
 * - GET    /api/admin/alerts            : returns the alerts sent to the administrators
 * - DELETE /api/admin/alerts            : removes all the alerts
 * - GET    /api/admin/deliveries/stats  : returns the current failure rate of the deliveries
 */
public class AdminHttpHandler implements HttpHandler {

    private static final String BASE_PATH = "/api/admin";

    private final AlertStore alerts;
    private final FailureRateRule failureRate;
    private final Logger logger = Logger.getLogger("AdminHandler");

    public AdminHttpHandler(Session session) {
        this.alerts = session.getAlertStore();
        this.failureRate = session.getFailureRateRule();
    }

    public record StatsResponse(int deliveries, int failures, double rate, double threshold,
                                int window, int minDeliveries, boolean alert) {}

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        HttpRequests.dispatch(exchange, BASE_PATH, logger, this::route);
    }

    private void route(HttpExchange exchange, String method, String sub) throws IOException {
        switch (sub) {
            case "/alerts" -> {
                if (method.equals("DELETE")) {
                    alerts.clear();
                } else {
                    requireMethod(method, "GET");
                }
                HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(alerts.getAlerts()));
            }
            case "/deliveries/stats" -> {
                requireMethod(method, "GET");
                HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(stats()));
            }
            default -> throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown route");
        }
    }

    private StatsResponse stats() {
        return new StatsResponse(failureRate.deliveries(), failureRate.failures(), failureRate.rate(),
                failureRate.threshold(), failureRate.window(), failureRate.minDeliveries(), failureRate.isAboveThreshold());
    }
}
