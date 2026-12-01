package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.catalog.RestaurantInfos;
import fr.pns.teamc.steat.other.Location;
import fr.pns.teamc.steat.server.JaxsonUtils;
import fr.pns.teamc.steat.user.UserManager;
import fr.pns.teamc.steat.user.UserProfile;

import java.io.IOException;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.UUID;
import java.util.logging.Level;
import java.util.logging.Logger;

/**
 * Handler du contexte "/api/user" :
 * - POST /api/user/create    : crée un utilisateur (ou un staff si restaurantInfos est fourni)
 * - GET  /api/user/get       : renvoie tous les utilisateurs
 * - GET  /api/user/{id}/get  : renvoie l'utilisateur d'identifiant {id} (UUID)
 */
public class UserHttpHandler implements HttpHandler {

    private static final String BASE_PATH = "/api/user";
    private static final String JSON = "application/json";
    private static final String TEXT = "text/plain";

    private final UserManager userManager;
    private final Logger logger = Logger.getLogger("UserHandler");

    public UserHttpHandler(UserManager userManager) {
        this.userManager = userManager;
    }

    /** Corps attendu pour /create. restaurantInfos est optionnel (absent => utilisateur simple). */
    public record CreateUserRequest(String name, Location location, RestaurantInfos restaurantInfos) {}

    /** Représentation JSON renvoyée au client (évite de sérialiser le record privé de la factory). */
    public record UserResponse(String id, String name, Location location, RestaurantInfos restaurantInfos) {
        static UserResponse from(UserProfile u) {
            return new UserResponse(u.id().toString(), u.name(), u.location(), u.restaurantInfos());
        }
    }

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        // CORS
        exchange.getResponseHeaders().add("Access-Control-Allow-Origin", "*");
        exchange.getResponseHeaders().add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
        exchange.getResponseHeaders().add("Access-Control-Allow-Headers", "Accept, X-Requested-With, Content-Type, Content-Length, Accept-Encoding, X-CSRF-Token, Authorization");

        String method = exchange.getRequestMethod();
        String path = exchange.getRequestURI().getPath();
        logger.log(Level.INFO, "UserHandler called: " + method + " " + path);

        try {
            if (method.equals("OPTIONS")) { // requête preflight CORS
                exchange.sendResponseHeaders(HttpUtils.OK_CODE, -1);
                return;
            }

            String sub = path.substring(BASE_PATH.length());
            if (sub.endsWith("/")) sub = sub.substring(0, sub.length() - 1);

            if (sub.equals("/create")) {
                if (!requireMethod(exchange, method, "POST")) return;
                createUser(exchange);
            } else if (sub.equals("/get")) {
                if (!requireMethod(exchange, method, "GET")) return;
                getAllUsers(exchange);
            } else if (sub.matches("/[^/]+/get")) {
                if (!requireMethod(exchange, method, "GET")) return;
                String id = sub.substring(1, sub.length() - "/get".length());
                getUserById(exchange, id);
            } else {
                send(exchange, HttpUtils.NOT_FOUND_CODE, TEXT, error("Route inconnue"));
            }
        } catch (Exception e) {
            logger.log(Level.SEVERE, "Erreur interne", e);
            send(exchange, HttpUtils.INTERNAL_SERVER_ERROR_CODE, JSON, error("Internal Server Error"));
        }
    }

    private void createUser(HttpExchange exchange) throws IOException {
        String body = new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8);
        logger.log(Level.FINE, "Request body: " + body);

        CreateUserRequest request;
        try {
            request = JaxsonUtils.fromJson(body, CreateUserRequest.class);
        } catch (Exception e) {
            send(exchange, HttpUtils.BAD_REQUEST_CODE, JSON, error("JSON invalide"));
            return;
        }
        if (request == null || request.name() == null || request.name().isBlank() || request.location() == null) {
            send(exchange, HttpUtils.BAD_REQUEST_CODE, JSON, error("Les champs 'name' et 'location' sont obligatoires"));
            return;
        }

        UserProfile user = (request.restaurantInfos() == null)
                ? userManager.factory().createUser(request.name(), request.location())
                : userManager.factory().createStaff(request.name(), request.location(), request.restaurantInfos());

        send(exchange, HttpUtils.CREATED_CODE, JSON, JaxsonUtils.toJson(UserResponse.from(user)));
    }

    private void getAllUsers(HttpExchange exchange) throws IOException {
        List<UserResponse> users = userManager.getUsers().map(UserResponse::from).toList();
        send(exchange, HttpUtils.OK_CODE, JSON, JaxsonUtils.toJson(users));
    }

    private void getUserById(HttpExchange exchange, String rawId) throws IOException {
        UUID id;
        try {
            id = UUID.fromString(rawId);
        } catch (IllegalArgumentException e) {
            send(exchange, HttpUtils.BAD_REQUEST_CODE, JSON, error("Identifiant invalide (UUID attendu)"));
            return;
        }
        var user = userManager.findById(id);
        if (user.isEmpty()) {
            send(exchange, HttpUtils.NOT_FOUND_CODE, JSON, error("Utilisateur introuvable"));
            return;
        }
        send(exchange, HttpUtils.OK_CODE, JSON, JaxsonUtils.toJson(UserResponse.from(user.get())));
    }

    /* ***** Utilitaires ***** */

    private boolean requireMethod(HttpExchange exchange, String actual, String expected) throws IOException {
        if (actual.equals(expected)) return true;
        exchange.getResponseHeaders().set("Allow", expected);
        send(exchange, 405, JSON, error("Méthode non autorisée, utiliser " + expected));
        return false;
    }

    private static String error(String message) {
        return "{\"error\": \"" + message.replace("\"", "'") + "\"}";
    }

    private void send(HttpExchange exchange, int status, String contentType, String body) throws IOException {
        byte[] bytes = body.getBytes(StandardCharsets.UTF_8); // longueur en octets, pas en caractères
        exchange.getResponseHeaders().set(HttpUtils.CONTENT_TYPE, contentType + "; charset=utf-8");
        exchange.sendResponseHeaders(status, bytes.length);
        try (OutputStream os = exchange.getResponseBody()) {
            os.write(bytes);
        }
    }
}