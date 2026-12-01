package fr.pns.teamc.steat.server.httphandlers;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpHandler;
import fr.pns.teamc.steat.catalog.CatalogService;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.DishCategory;
import fr.pns.teamc.steat.catalog.RestaurantInfos;
import fr.pns.teamc.steat.catalog.RestaurantType;
import fr.pns.teamc.steat.server.JaxsonUtils;
import fr.pns.teamc.steat.user.UserManager;
import fr.pns.teamc.steat.user.UserProfile;

import java.io.IOException;
import java.net.URLDecoder;
import java.nio.charset.StandardCharsets;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.UUID;
import java.util.function.Function;
import java.util.logging.Level;
import java.util.logging.Logger;
import java.util.stream.Collectors;
import java.util.stream.Stream;

/**
 * Handler du contexte "/api/catalog".
 *
 * Lecture :
 * - GET    /api/catalog/get                  : tous les restaurants
 * - GET    /api/catalog/{id}/get             : un restaurant (UUID)
 * - GET    /api/catalog/search?name=&city=&type=&maxPrice=&dish=   : recherche (filtres combinables, tous optionnels)
 *
 * Écriture (header "X-User-Id: <uuid d'un utilisateur staff>" requis) :
 * - POST   /api/catalog/dish/add             : body = DishRequest
 * - PUT    /api/catalog/dish/update          : body = {"dishName": "...", "dish": DishRequest}
 * - DELETE /api/catalog/dish/remove?name=... : supprime le plat
 * - POST   /api/catalog/discount             : body = {"amount": 20}
 * - POST   /api/catalog/loyalty-discount     : body = {"amount": 5, "nbPreviousOrder": 3}
 */
public class CatalogHttpHandler implements HttpHandler {

    private static final String BASE_PATH = "/api/catalog";
    private static final String USER_HEADER = "X-User-Id";

    private final CatalogService catalogService;
    private final UserManager userManager;
    private final Logger logger = Logger.getLogger("CatalogHandler");

    public CatalogHttpHandler(CatalogService catalogService, UserManager userManager) {
        this.catalogService = catalogService;
        this.userManager = userManager;
    }

    /* ***** DTO de requête ***** */

    /** preparationTime et category sont optionnels : on retombe sur les constructeurs par défaut de Dish. */
    public record DishRequest(String name, Integer cost, String description, Integer preparationTime, DishCategory category) {}

    public record UpdateDishRequest(String dishName, DishRequest dish) {}

    public record DiscountRequest(Integer amount) {}

    public record LoyaltyDiscountRequest(Integer amount, Integer nbPreviousOrder) {}

    /* ***** Routage ***** */

    @Override
    public void handle(HttpExchange exchange) throws IOException {
        HttpResponses.addCors(exchange);

        String method = exchange.getRequestMethod();
        String path = exchange.getRequestURI().getPath();
        logger.log(Level.INFO, "CatalogHandler called: " + method + " " + path);

        try {
            if (method.equals("OPTIONS")) { // preflight CORS
                exchange.sendResponseHeaders(HttpUtils.OK_CODE, -1);
                return;
            }

            String sub = path.substring(BASE_PATH.length());
            if (sub.endsWith("/")) sub = sub.substring(0, sub.length() - 1);

            switch (sub) {
                case "/get" -> { requireMethod(method, "GET"); getAll(exchange); }
                case "/search" -> { requireMethod(method, "GET"); search(exchange); }
                case "/dish/add" -> { requireMethod(method, "POST"); addDish(exchange); }
                case "/dish/update" -> { requireMethod(method, "PUT"); updateDish(exchange); }
                case "/dish/remove" -> { requireMethod(method, "DELETE"); removeDish(exchange); }
                case "/discount" -> { requireMethod(method, "POST"); setDiscount(exchange); }
                case "/loyalty-discount" -> { requireMethod(method, "POST"); setLoyaltyDiscount(exchange); }
                default -> {
                    if (sub.matches("/[^/]+/get")) {
                        requireMethod(method, "GET");
                        getById(exchange, sub.substring(1, sub.length() - "/get".length()));
                    } else {
                        throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Route inconnue");
                    }
                }
            }
        } catch (ApiException e) {
            HttpResponses.sendError(exchange, e.status, e.getMessage());
        } catch (SecurityException e) {      // levée par CatalogService si l'utilisateur n'est pas staff
            HttpResponses.sendError(exchange, 403, e.getMessage());
        } catch (IllegalArgumentException e) { // restaurant ou plat inconnu côté CatalogService
            HttpResponses.sendError(exchange, HttpUtils.NOT_FOUND_CODE, e.getMessage());
        } catch (Exception e) {
            logger.log(Level.SEVERE, "Erreur interne", e);
            HttpResponses.sendError(exchange, HttpUtils.INTERNAL_SERVER_ERROR_CODE, "Internal Server Error");
        }
    }

    /* ***** Lecture ***** */

    private void getAll(HttpExchange exchange) throws IOException {
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(allRestaurants()));
    }

    private void getById(HttpExchange exchange, String rawId) throws IOException {
        UUID id = parseUuid(rawId, "Identifiant de restaurant invalide (UUID attendu)");
        RestaurantInfos infos = catalogService.getCatalog() == null ? null
                : catalogService.getCatalog().byId(id).orElse(null);
        if (infos == null) {
            throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Restaurant introuvable");
        }
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(infos));
    }

    /** Applique les filtres présents dans la query string (intersection) en réutilisant les méthodes de Catalog. */
    private void search(HttpExchange exchange) throws IOException {
        Map<String, String> params = queryParams(exchange);
        List<RestaurantInfos> result = allRestaurants();

        if (catalogService.getCatalog() != null) {
            var catalog = catalogService.getCatalog();
            if (params.containsKey("name"))
                result = intersect(result, catalog.byName(params.get("name")));
            if (params.containsKey("city"))
                result = intersect(result, catalog.byCity(params.get("city")));
            if (params.containsKey("type"))
                result = intersect(result, catalog.byType(parseType(params.get("type"))));
            if (params.containsKey("maxPrice"))
                result = intersect(result, catalog.withMaxPrice(parseDouble(params.get("maxPrice"))));
            if (params.containsKey("dish"))
                result = intersect(result, catalog.withDishName(params.get("dish")));
        }
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(result));
    }

    /* ***** Écriture : plats ***** */

    private void addDish(HttpExchange exchange) throws IOException {
        UserProfile staff = resolveStaff(exchange);
        Dish dish = toDish(readBody(exchange, DishRequest.class));
        catalogService.addDish(staff, dish);
        HttpResponses.sendJson(exchange, HttpUtils.CREATED_CODE, JaxsonUtils.toJson(restaurantOf(staff)));
    }

    private void updateDish(HttpExchange exchange) throws IOException {
        UserProfile staff = resolveStaff(exchange);
        UpdateDishRequest request = readBody(exchange, UpdateDishRequest.class);
        if (request.dishName() == null || request.dishName().isBlank()) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Le champ 'dishName' est obligatoire");
        }
        catalogService.updateDish(staff, request.dishName(), toDish(request.dish()));
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(restaurantOf(staff)));
    }

    private void removeDish(HttpExchange exchange) throws IOException {
        UserProfile staff = resolveStaff(exchange);
        String name = queryParams(exchange).get("name");
        if (name == null || name.isBlank()) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Le paramètre 'name' est obligatoire");
        }
        catalogService.removeDish(staff, name);
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(restaurantOf(staff)));
    }

    /* ***** Écriture : remises ***** */

    private void setDiscount(HttpExchange exchange) throws IOException {
        UserProfile staff = resolveStaff(exchange);
        DiscountRequest request = readBody(exchange, DiscountRequest.class);
        requirePercentage(request.amount(), "amount");
        catalogService.addDiscount(staff, request.amount());
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(Map.of("message", "Discount updated")));
    }

    private void setLoyaltyDiscount(HttpExchange exchange) throws IOException {
        UserProfile staff = resolveStaff(exchange);
        LoyaltyDiscountRequest request = readBody(exchange, LoyaltyDiscountRequest.class);
        requirePercentage(request.amount(), "amount");
        // nbPreviousOrder sert de diviseur dans Restaurant.getTotalDiscount : 0 provoquerait une ArithmeticException
        if (request.nbPreviousOrder() == null || request.nbPreviousOrder() <= 0) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "'nbPreviousOrder' doit être un entier strictement positif");
        }
        catalogService.addLoyaltyDiscount(staff, request.amount(), request.nbPreviousOrder());
        HttpResponses.sendJson(exchange, HttpUtils.OK_CODE, JaxsonUtils.toJson(Map.of("message", "Loyalty discount updated")));
    }

    /* ***** Utilitaires ***** */

    private static void requireMethod(String actual, String expected) {
        if (!actual.equals(expected)) {
            throw new ApiException(405, "Méthode non autorisée, utiliser " + expected);
        }
    }

    private List<RestaurantInfos> allRestaurants() {
        // getCatalog() est null tant qu'aucun restaurant n'a été ajouté (CatalogService(false))
        return catalogService.getCatalog() == null ? List.of() : catalogService.getCatalog().all().toList();
    }

    private static List<RestaurantInfos> intersect(List<RestaurantInfos> current, Stream<RestaurantInfos> filtered) {
        Set<UUID> ids = filtered.map(RestaurantInfos::id).collect(Collectors.toSet());
        return current.stream().filter(r -> ids.contains(r.id())).toList();
    }

    private UserProfile resolveStaff(HttpExchange exchange) {
        String header = exchange.getRequestHeaders().getFirst(USER_HEADER);
        if (header == null || header.isBlank()) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Header '" + USER_HEADER + "' manquant");
        }
        UUID userId = parseUuid(header, "Header '" + USER_HEADER + "' invalide (UUID attendu)");
        return userManager.findById(userId)
                .orElseThrow(() -> new ApiException(HttpUtils.NOT_FOUND_CODE, "Utilisateur introuvable"));
    }

    private RestaurantInfos restaurantOf(UserProfile staff) {
        return catalogService.getCatalog().byId(staff.restaurantInfos().id())
                .orElseThrow(() -> new ApiException(HttpUtils.NOT_FOUND_CODE, "Restaurant introuvable"));
    }

    private <T> T readBody(HttpExchange exchange, Class<T> type) throws IOException {
        String body = new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8);
        logger.log(Level.FINE, "Request body: " + body);
        T parsed;
        try {
            parsed = JaxsonUtils.fromJson(body, type);
        } catch (Exception e) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "JSON invalide");
        }
        if (parsed == null) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Body manquant");
        }
        return parsed;
    }

    private static Dish toDish(DishRequest r) {
        if (r == null || r.name() == null || r.name().isBlank() || r.cost() == null || r.cost() < 0) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Un plat nécessite 'name' et 'cost' (>= 0)");
        }
        try {
            if (r.preparationTime() == null && r.category() == null)
                return new Dish(r.name(), r.cost(), r.description());
            if (r.preparationTime() == null)
                return new Dish(r.name(), r.cost(), r.description(), r.category());
            if (r.category() == null)
                return new Dish(r.name(), r.cost(), r.description(), r.preparationTime());
            return new Dish(r.name(), r.cost(), r.description(), r.preparationTime(), r.category());
        } catch (IllegalArgumentException e) { // preparationTime <= 0
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, e.getMessage());
        }
    }

    private static void requirePercentage(Integer amount, String field) {
        if (amount == null || amount < 0 || amount > 100) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "'" + field + "' doit être un pourcentage entre 0 et 100");
        }
    }

    private static UUID parseUuid(String raw, String errorMessage) {
        try {
            return UUID.fromString(raw);
        } catch (IllegalArgumentException e) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, errorMessage);
        }
    }

    private static RestaurantType parseType(String raw) {
        try {
            return RestaurantType.valueOf(raw.toUpperCase());
        } catch (IllegalArgumentException e) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE,
                    "Type invalide, valeurs possibles : ITALIAN, AMERICAN, MIDDLE_EASTERN");
        }
    }

    private static double parseDouble(String raw) {
        try {
            return Double.parseDouble(raw);
        } catch (NumberFormatException e) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "'maxPrice' doit être un nombre");
        }
    }

    private static Map<String, String> queryParams(HttpExchange exchange) {
        Map<String, String> params = new HashMap<>();
        String query = exchange.getRequestURI().getRawQuery();
        if (query == null || query.isBlank()) return params;
        for (String pair : query.split("&")) {
            int eq = pair.indexOf('=');
            String key = eq < 0 ? pair : pair.substring(0, eq);
            String value = eq < 0 ? "" : pair.substring(eq + 1);
            params.put(decode(key), decode(value));
        }
        return params;
    }

    private static String decode(String s) {
        return URLDecoder.decode(s, StandardCharsets.UTF_8);
    }
}