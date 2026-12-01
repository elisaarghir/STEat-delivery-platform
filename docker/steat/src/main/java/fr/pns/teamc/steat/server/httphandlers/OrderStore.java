package fr.pns.teamc.steat.server.httphandlers;

import fr.pns.teamc.steat.app.Session;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.user.UserProfile;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.ConcurrentHashMap;
import java.util.logging.Logger;
import java.util.stream.Stream;

public class OrderStore {

    private static final Logger LOGGER = Logger.getLogger(OrderStore.class.getName());

    public record Entry(UUID id, UserProfile user, Order order) {}

    private final Map<UUID, Entry> entries = new ConcurrentHashMap<>();
    private final List<StoredEntry> orphanedDrafts = new ArrayList<>();
    private final Session session;
    private final fr.pns.teamc.steat.persistence.JsonFile<Data> file;
    @com.fasterxml.jackson.annotation.JsonIgnoreProperties("deliveryId")
    public record StoredEntry(UUID id, UUID userId, Order.Data order) {}
    public record Data(java.util.List<StoredEntry> entries) {}

    public OrderStore(Session session) {
        this.session = session;
        file = Boolean.getBoolean("steat.persistence") ? new fr.pns.teamc.steat.persistence.JsonFile<>(
                java.nio.file.Path.of(System.getProperty("steat.dataDir", "data"), "draft-orders.json"), Data.class) : null;
        if (file != null && file.exists()) for (var data : file.read().entries()) {
            var user = session.getUserManager().findById(data.userId()).orElse(null);
            if (user == null) {
                LOGGER.warning("Skipping draft order " + data.id() + " because its user is missing");
                orphanedDrafts.add(data);
                continue;
            }
            var paid = session.getPreviousOrders(user).filter(o -> o.kart().getFirst().order().getId().equals(data.order().id())).findFirst();
            var order = paid.isPresent() ? paid.get().kart().getFirst().order()
                    : data.order().restore(session.getRestaurant(data.order().restaurantId()));
            entries.put(data.id(), new Entry(data.id(), user, order));
            order.addChangeListener(this::save);
        }
    }

    Entry add(UserProfile user, Order order) {
        Entry entry = new Entry(UUID.randomUUID(), user, order);
        entries.put(entry.id(), entry);
        order.addChangeListener(this::save);
        save();
        return entry;
    }

    Entry get(String rawId) {
        UUID id;
        try {
            id = UUID.fromString(rawId);
        } catch (IllegalArgumentException e) {
            throw new ApiException(HttpUtils.BAD_REQUEST_CODE, "Invalid order id (UUID expected)");
        }
        Entry entry = entries.get(id);
        if (entry == null) {
            throw new ApiException(HttpUtils.NOT_FOUND_CODE, "Order not found");
        }
        return entry;
    }

    OrderInfos saved(Entry entry) {
        return session.getPreviousOrders(entry.user())
                .filter(infos -> !infos.kart().isEmpty() && infos.kart().getFirst().order().getId().equals(entry.order().getId()))
                .findFirst()
                .orElse(null);
    }

    private synchronized void save() {
        if (file == null) return;
        var activeDrafts = entries.values().stream().map(e -> new StoredEntry(e.id(), e.user().id(), e.order().snapshot()));
        file.write(new Data(Stream.concat(activeDrafts, orphanedDrafts.stream()).toList()));
    }

    OrderResponse toResponse(Entry entry) {
        return OrderResponse.from(entry, saved(entry));
    }
}
