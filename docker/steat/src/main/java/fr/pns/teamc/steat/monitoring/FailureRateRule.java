package fr.pns.teamc.steat.monitoring;

import fr.pns.teamc.steat.delivery.DeliveryEvent;
import fr.pns.teamc.steat.delivery.DeliveryStatus;

import java.time.Clock;
import java.time.LocalDateTime;
import java.util.ArrayDeque;
import java.util.Deque;
import java.util.List;

public class FailureRateRule implements AlertRule {

    static final double THRESHOLD = 20.0;
    static final int WINDOW = 20;
    static final int MIN_DELIVERIES = 10;

    private final Deque<Boolean> history = new ArrayDeque<>();
    private final Clock clock;
    private boolean aboveThreshold;

    public FailureRateRule(Clock clock) {
        this.clock = clock;
    }

    public FailureRateRule() {
        this(Clock.systemDefaultZone());
    }

    public synchronized Alert evaluate(DeliveryEvent event) {
        history.addLast(event.status() == DeliveryStatus.FAILED);
        if (history.size() > WINDOW) {
            history.removeFirst();
        }
        if (history.size() < MIN_DELIVERIES) {
            return null;
        }
        double rate = rate();
        if (rate <= THRESHOLD) {
            aboveThreshold = false;
            return null;
        }
        if (aboveThreshold) {
            return null;
        }
        aboveThreshold = true;
        return new Alert(AlertType.FAILURE_RATE, rate, THRESHOLD, LocalDateTime.now(clock), event.infos().deliveryId());
    }

    public synchronized void restore(List<DeliveryStatus> finishedDeliveries) {
        history.clear();
        int from = Math.max(0, finishedDeliveries.size() - WINDOW);
        for (DeliveryStatus status : finishedDeliveries.subList(from, finishedDeliveries.size())) {
            history.addLast(status == DeliveryStatus.FAILED);
        }
        aboveThreshold = history.size() >= MIN_DELIVERIES && rate() > THRESHOLD;
    }

    public synchronized int deliveries() {
        return history.size();
    }

    public synchronized int failures() {
        int failures = 0;
        for (boolean failed : history) {
            if (failed) {
                failures++;
            }
        }
        return failures;
    }

    public synchronized double rate() {
        if (history.isEmpty()) {
            return 0;
        }
        return failures() * 100.0 / history.size();
    }

    public synchronized boolean isAboveThreshold() {
        return aboveThreshold;
    }

    public double threshold() {
        return THRESHOLD;
    }

    public int window() {
        return WINDOW;
    }

    public int minDeliveries() {
        return MIN_DELIVERIES;
    }
}
