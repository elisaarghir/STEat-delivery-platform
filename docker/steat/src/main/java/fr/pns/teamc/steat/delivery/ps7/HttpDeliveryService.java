package fr.pns.teamc.steat.delivery.ps7;

import fr.pns.teamc.steat.capacityPolicy.OpeningSchedule;
import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.delivery.BadDeliveryEvent;
import fr.pns.teamc.steat.delivery.BadDeliveryEventListener;
import fr.pns.teamc.steat.delivery.DeliveryEvent;
import fr.pns.teamc.steat.delivery.DeliveryEventListener;
import fr.pns.teamc.steat.delivery.DeliveryFailureStatus;
import fr.pns.teamc.steat.delivery.DeliveryInfos;
import fr.pns.teamc.steat.delivery.DeliveryRequest;
import fr.pns.teamc.steat.delivery.DeliveryService;
import fr.pns.teamc.steat.delivery.DeliveryStatus;
import fr.pns.teamc.steat.other.Location;
import fr.pns.teamc.steat.persistence.JsonFile;

import java.time.Clock;
import java.time.DayOfWeek;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.LocalTime;
import java.time.ZonedDateTime;
import java.time.format.DateTimeFormatter;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.TimeUnit;
import java.util.logging.Level;
import java.util.logging.Logger;

public class HttpDeliveryService implements DeliveryService {

    private static final Logger LOGGER = Logger.getLogger(HttpDeliveryService.class.getName());

    static final List<Location> CAMPUS_LOCATIONS = List.of(
            JsonFile.readResource("/initial/delivery-points.json", Location[].class));

    static final int SLOT_MINUTES = 30;
    static final int COURIER_MARGIN_MINUTES = 15;
    static final Duration POLLING_INTERVAL = Duration.ofSeconds(5);
    static final Duration GIVE_UP_AFTER = Duration.ofMinutes(30);
    private static final Duration SIMULATED_PREPARATION = Duration.ofSeconds(2);
    static final String UNAVAILABLE_PREFIX = "UNAVAILABLE-";

    private record Tracked(DeliveryInfos infos, Instant giveUpAt, DeliveryStatus demoStage) {
        Tracked withDemoStage(DeliveryStatus stage) {
            return new Tracked(infos, giveUpAt, stage);
        }
    }

    private final Ps7Client ps7;
    private final Clock clock;
    private final List<DeliveryEventListener> deliveryListeners = new CopyOnWriteArrayList<>();
    private final List<BadDeliveryEventListener> badDeliveryListeners = new CopyOnWriteArrayList<>();
    private final Map<String, Tracked> ongoing = new ConcurrentHashMap<>();
    private ScheduledExecutorService poller;

    public HttpDeliveryService(Ps7Client ps7, Clock clock) {
        if (ps7 == null) throw new IllegalArgumentException("The PS7 client cannot be null");
        this.ps7 = ps7;
        this.clock = clock;
    }

    public HttpDeliveryService(Ps7Client ps7) {
        this(ps7, Clock.systemDefaultZone());
    }

    public synchronized void startPolling() {
        if (poller != null) return;
        poller = Executors.newSingleThreadScheduledExecutor(runnable -> {
            Thread thread = new Thread(runnable, "ps7-polling");
            thread.setDaemon(true);
            return thread;
        });
        poller.scheduleWithFixedDelay(this::pollSafely, POLLING_INTERVAL.toMillis(), POLLING_INTERVAL.toMillis(), TimeUnit.MILLISECONDS);
        LOGGER.info("Following the PS7 deliveries every " + POLLING_INTERVAL.toSeconds() + " s");
    }

    public synchronized void stopPolling() {
        if (poller != null) {
            poller.shutdownNow();
            poller = null;
        }
    }

    public List<LocalTime> getAvailableSlots(Restaurant restaurant, Location deliveryLocation, LocalDateTime readyAt) {
        if (restaurant == null) throw new IllegalArgumentException("Restaurant cannot be null");
        if (deliveryLocation == null) throw new IllegalArgumentException("Delivery location cannot be null");
        if (readyAt == null) throw new IllegalArgumentException("Ready time cannot be null");

        int travelMinutes = ps7.requestQuote(quoteRequest(restaurant.getLocation(), deliveryLocation, null)).estimatedDeliveryMinutes();
        LocalDateTime earliest = readyAt.plusMinutes(travelMinutes + COURIER_MARGIN_MINUTES);

        List<LocalTime> slots = new ArrayList<>();
        for (LocalDateTime slot = firstSlotFrom(earliest);
             slot.toLocalDate().equals(readyAt.toLocalDate());
             slot = slot.plusMinutes(SLOT_MINUTES)) {
            if (isOpen(restaurant, slot.minusMinutes(travelMinutes))) {
                slots.add(slot.toLocalTime());
            }
        }
        return slots;
    }

    public List<Location> getDeliveryLocations() {
        return CAMPUS_LOCATIONS;
    }

    public DeliveryInfos askForDelivery(DeliveryRequest request) {
        if (request == null) throw new IllegalArgumentException("Delivery request cannot be null");
        try {
            String requestedTime = deliveryDateTime(request.deliveryDate(), request.requestedTime())
                    .toOffsetDateTime().format(DateTimeFormatter.ISO_OFFSET_DATE_TIME);
            Ps7Quote quote = ps7.requestQuote(quoteRequest(request.pickupLocation(), request.deliveryLocation(), requestedTime));
            Ps7Job job = ps7.acceptQuote(quote.id());
            LOGGER.info("PS7 accepted the delivery for " + request.recipientName() + ": job " + job.id());
            return new DeliveryInfos(request.requestedTime(), request.deliveryLocation(), job.id(), request.deliveryDate());
        } catch (Ps7Exception | IllegalArgumentException e) {
            String reference = UNAVAILABLE_PREFIX + UUID.randomUUID();
            LOGGER.log(Level.WARNING, "PS7 refused or could not take the delivery (" + reference + "): " + e.getMessage());
            return new DeliveryInfos(request.requestedTime(), request.deliveryLocation(), reference, request.deliveryDate());
        }
    }

    public void addDeliveryListener(DeliveryEventListener listener) {
        deliveryListeners.add(listener);
    }

    public void addBadDeliveryListener(BadDeliveryEventListener listener) {
        badDeliveryListeners.add(listener);
    }

    public DeliveryEvent completeDelivery(DeliveryInfos infos) {
        if (infos == null) throw new IllegalArgumentException("Delivery infos cannot be null");
        var started = new DeliveryEvent(infos, null, DeliveryStatus.IN_PROGRESS);
        notifyListeners(started);
        if (infos.deliveryId().startsWith(UNAVAILABLE_PREFIX)) {
            return finish(infos, DeliveryStatus.FAILED, null, DeliveryFailureStatus.DELIVERY_POINT_UNREACHABLE);
        }
        ongoing.put(infos.deliveryId(), track(infos));
        return started;
    }

    public DeliveryEvent simulateDelivery(String deliveryId) {
        Tracked tracked = ongoing.get(deliveryId);
        if (tracked == null || tracked.demoStage() != null || !Ps7Job.PENDING.equals(ps7.getOrder(deliveryId).status())) {
            throw new IllegalStateException("Only a paid delivery waiting for a courier can be simulated.");
        }
        Tracked preparing = tracked.withDemoStage(DeliveryStatus.PREPARING);
        if (!ongoing.replace(deliveryId, tracked, preparing)) {
            throw new IllegalStateException("The delivery has already changed. Refresh its status.");
        }
        Instant readyAt = clock.instant().plus(SIMULATED_PREPARATION);
        var started = new DeliveryEvent(tracked.infos(), null, DeliveryStatus.PREPARING);
        notifyListeners(started);
        CompletableFuture.runAsync(() -> runDemoCourier(deliveryId, readyAt, tracked, preparing));
        return started;
    }

    private void runDemoCourier(String deliveryId, Instant readyAt, Tracked original, Tracked preparing) {
        try {
            Ps7Job job = ps7.runDemoDelivery(deliveryId, readyAt);
            Tracked tracked = ongoing.get(deliveryId);
            if (tracked != null && Ps7Job.DELIVERED.equals(job.status())) {
                finishTracked(deliveryId, tracked, DeliveryStatus.SUCCESS, arrivalTime(job.deliveredAt()), null);
            }
        } catch (Ps7Exception e) {
            LOGGER.log(Level.WARNING, "The demo courier could not complete delivery " + deliveryId, e);
            if (ongoing.replace(deliveryId, preparing, original)) {
                notifyListeners(new DeliveryEvent(original.infos(), null, DeliveryStatus.IN_PROGRESS));
            }
        }
    }

    public boolean resume(DeliveryInfos infos) {
        if (infos == null || !isPs7Job(infos.deliveryId())) {
            return false;
        }
        return ongoing.putIfAbsent(infos.deliveryId(), track(infos)) == null;
    }

    private Tracked track(DeliveryInfos infos) {
        return new Tracked(infos, giveUpAt(infos), null);
    }

    private Instant giveUpAt(DeliveryInfos infos) {
        Instant requested = deliveryDateTime(infos.deliveryDate(), infos.time()).toInstant();
        return requested.plus(GIVE_UP_AFTER);
    }

    private static boolean isPs7Job(String deliveryId) {
        try {
            UUID.fromString(deliveryId);
            return true;
        } catch (IllegalArgumentException | NullPointerException e) {
            return false;
        }
    }

    public void pollOnce() {
        for (Map.Entry<String, Tracked> entry : ongoing.entrySet()) {
            follow(entry.getKey(), entry.getValue());
        }
    }

    int ongoingDeliveries() {
        return ongoing.size();
    }

    private void pollSafely() {
        try {
            pollOnce();
        } catch (RuntimeException e) {
            LOGGER.log(Level.WARNING, "Following the PS7 deliveries failed: " + e.getMessage());
        }
    }

    private void follow(String jobId, Tracked tracked) {
        Ps7Job job = null;
        try {
            job = ps7.getOrder(jobId);
        } catch (Ps7Exception e) {
            LOGGER.warning("Cannot get the job " + jobId + " from PS7: " + e.getMessage());
        }

        if (job != null && Ps7Job.DELIVERED.equals(job.status())) {
            finishTracked(jobId, tracked, DeliveryStatus.SUCCESS, arrivalTime(job.deliveredAt()), null);
        } else if (job != null && Ps7Job.FAILED.equals(job.status())) {
            finishTracked(jobId, tracked, DeliveryStatus.FAILED, null, failureStatus(job.failureReason()));
        } else if (tracked.demoStage() == DeliveryStatus.PREPARING && job != null
                && Ps7Job.ACCEPTED.equals(job.status()) && job.followId() != null
                && ongoing.replace(jobId, tracked, tracked.withDemoStage(DeliveryStatus.IN_PROGRESS))) {
            notifyListeners(new DeliveryEvent(tracked.infos(), null, DeliveryStatus.IN_PROGRESS));
        } else if (clock.instant().isAfter(tracked.giveUpAt())) {
            LOGGER.warning("No news from PS7 for the job " + jobId + " " + GIVE_UP_AFTER.toMinutes() + " min after the requested time: the delivery failed");
            finishTracked(jobId, tracked, DeliveryStatus.FAILED, null, DeliveryFailureStatus.DELIVERY_POINT_UNREACHABLE);
        }
    }

    private void finishTracked(String jobId, Tracked tracked, DeliveryStatus status, LocalTime arrival, DeliveryFailureStatus reason) {
        if (ongoing.remove(jobId, tracked)) {
            finish(tracked.infos(), status, arrival, reason);
        }
    }

    private DeliveryEvent finish(DeliveryInfos infos, DeliveryStatus status, LocalTime arrival, DeliveryFailureStatus reason) {
        DeliveryEvent event = new DeliveryEvent(infos, arrival, status);
        LOGGER.info("Delivery " + infos.deliveryId() + " ended: " + status + (reason != null ? " (" + reason + ")" : ""));
        notifyListeners(event);
        if (status == DeliveryStatus.FAILED) {
            BadDeliveryEvent bad = new BadDeliveryEvent(infos, reason != null ? reason : DeliveryFailureStatus.DELIVERY_POINT_UNREACHABLE);
            for (BadDeliveryEventListener listener : badDeliveryListeners) {
                try {
                    listener.onBadDelivery(bad);
                } catch (RuntimeException e) {
                    LOGGER.log(Level.WARNING, "A bad delivery listener failed: {0}", e.getMessage());
                }
            }
        }
        return event;
    }

    private void notifyListeners(DeliveryEvent event) {
        for (DeliveryEventListener listener : deliveryListeners) {
            try {
                if (event.status() == DeliveryStatus.FAILED) {
                    listener.onDeliveryFailure(event);
                } else {
                    listener.onDeliveryUpdate(event);
                }
            } catch (RuntimeException e) {
                LOGGER.log(Level.WARNING, "A listener failed: {0}", e.getMessage());
            }
        }
    }

    private Ps7DeliveryRequest quoteRequest(Location restaurant, Location destination, String requestedTime) {
        return new Ps7DeliveryRequest(
                List.of(new Ps7DeliveryRequest.Item("STEat order", 1)),
                Ps7AddressMapper.toPs7(restaurant),
                Ps7AddressMapper.toPs7(destination),
                0,
                requestedTime);
    }

    private ZonedDateTime deliveryDateTime(LocalDate date, LocalTime time) {
        return ZonedDateTime.of(date == null ? LocalDate.now(clock) : date, time, clock.getZone());
    }

    private LocalTime arrivalTime(String deliveredAt) {
        if (deliveredAt == null || deliveredAt.isBlank()) return LocalTime.now(clock);
        try {
            return Instant.parse(deliveredAt).atZone(clock.getZone()).toLocalTime().truncatedTo(ChronoUnit.MINUTES);
        } catch (RuntimeException e) {
            return LocalTime.now(clock);
        }
    }

    static DeliveryFailureStatus failureStatus(String ps7Reason) {
        if (ps7Reason == null) return DeliveryFailureStatus.DELIVERY_POINT_UNREACHABLE;
        return Arrays.stream(DeliveryFailureStatus.values())
                .filter(status -> status.name().equals(ps7Reason))
                .findFirst()
                .orElse(DeliveryFailureStatus.DELIVERY_POINT_UNREACHABLE);
    }

    static LocalDateTime firstSlotFrom(LocalDateTime earliest) {
        LocalDateTime slot = earliest.truncatedTo(ChronoUnit.HOURS);
        while (slot.isBefore(earliest)) {
            slot = slot.plusMinutes(SLOT_MINUTES);
        }
        return slot;
    }

    private static boolean isOpen(Restaurant restaurant, LocalDateTime departure) {
        OpeningSchedule schedule = restaurant.getOpeningSchedule();
        boolean hasHours = Arrays.stream(DayOfWeek.values()).anyMatch(day -> !schedule.getOpeningHours(day).isEmpty());
        return !hasHours || schedule.isOpenAt(departure);
    }
}
