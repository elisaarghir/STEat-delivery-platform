package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import fr.pns.teamc.steat.delivery.ps7.Ps7Exception;
import fr.pns.teamc.steat.server.JaxsonUtils;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.logging.Level;
import java.util.logging.Logger;

final class HttpRequests {

    @FunctionalInterface
    interface Router {
        void route(HttpExchange exchange, String method, String sub) throws IOException;
    }

    record IdRoute(String id, String action) {
        static IdRoute parse(String sub) {
            String[] parts = sub.split("/", 3);
            if (parts.length < 3 || parts[1].isBlank()) {
                throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Unknown route");
            }
            return new IdRoute(parts[1], parts[2]);
        }
    }

    private HttpRequests() {}

    static void dispatch(HttpExchange exchange, String basePath, Logger logger, Router router) throws IOException {
        HttpResponses.addCors(exchange);

        String method = exchange.getRequestMethod();
        String path = exchange.getRequestURI().getPath();
        logger.log(Level.INFO, logger.getName() + " called: " + method + " " + path);

        try {
            if (method.equals("OPTIONS")) {
                exchange.sendResponseHeaders(HttpUtils.OK_CODE, -1);
                return;
            }

            String sub = path.substring(basePath.length());
            if (sub.endsWith("/")) sub = sub.substring(0, sub.length() - 1);
            router.route(exchange, method, sub);
        } catch (ApiException e) {
            HttpResponses.sendError(exchange, e.status, e.getMessage());
        } catch (Ps7Exception e) {
            logger.log(Level.WARNING, "PS7 error: " + e.getMessage());
            HttpResponses.sendError(exchange, 502, "The delivery service could not answer: " + e.getMessage());
        } catch (IllegalStateException e) {
            HttpResponses.sendError(exchange, 409, e.getMessage());
        } catch (IllegalArgumentException e) {
            HttpResponses.sendError(exchange, HttpUtils.BAD_REQUEST_CODE, e.getMessage());
        } catch (Exception e) {
            logger.log(Level.SEVERE, "Internal error", e);
            HttpResponses.sendError(exchange, HttpUtils.INTERNAL_SERVER_ERROR_CODE, "Internal Server Error");
        }
    }

    static void requireMethod(String actual, String expected) {
        if (!actual.equals(expected)) {
            throw new ApiException(405, "Method not allowed, use " + expected);
        }
    }

    static <T> T readBody(HttpExchange exchange, Class<T> type) throws IOException {
        String body = new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8);
        T parsed = JaxsonUtils.fromJson(body, type);
        if (parsed == null) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Invalid or missing JSON body");
        }
        return parsed;
    }
}
