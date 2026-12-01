package fr.pns.teamc.steat.monitoring;

import java.time.LocalDateTime;

public record Alert(AlertType type, double measuredValue, double threshold, LocalDateTime timestamp, String deliveryId) {
}
