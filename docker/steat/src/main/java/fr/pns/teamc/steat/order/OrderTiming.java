package fr.pns.teamc.steat.order;

import java.time.Instant;

public record OrderTiming(Instant sentAt, Instant preparationStartedAt, Instant deliveryStartedAt,
                          Instant estimatedArrivalAt, Instant failedAt) {
}
