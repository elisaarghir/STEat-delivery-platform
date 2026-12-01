package fr.pns.teamc.steat.monitoring;

import fr.pns.teamc.steat.delivery.DeliveryEvent;

import java.time.Clock;
import java.time.Duration;
import java.time.LocalDateTime;

public class DelayRule implements AlertRule {

    static final int MAX_DELAY_MINUTES = 15;
    private final Clock clock;

    public DelayRule(Clock clock) {
        this.clock = clock;
    }

    public DelayRule() {
        this(Clock.systemDefaultZone());
    }

    public Alert evaluate(DeliveryEvent event) {
        if (event.actualArrivalTime() == null) {
            return null;
        }
        long delay = Duration.between(event.infos().time(), event.actualArrivalTime()).toMinutes();
        if (delay > MAX_DELAY_MINUTES) {
            return new Alert(AlertType.MAJOR_DELAY, delay, MAX_DELAY_MINUTES, LocalDateTime.now(clock), event.infos().deliveryId());
        }
        return null;
    }
}
