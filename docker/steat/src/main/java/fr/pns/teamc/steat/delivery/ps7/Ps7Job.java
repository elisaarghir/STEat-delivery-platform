package fr.pns.teamc.steat.delivery.ps7;

import com.fasterxml.jackson.annotation.JsonIgnoreProperties;

@JsonIgnoreProperties(ignoreUnknown = true)
public record Ps7Job(String id, String status, String courierId, String followId,
                     String deliverBy, String deliveredAt, String failureReason, String failedAt) {

    public static final String PENDING = "PENDING";
    public static final String ACCEPTED = "ACCEPTED";
    public static final String DELIVERED = "DELIVERED";
    public static final String FAILED = "FAILED";
}
