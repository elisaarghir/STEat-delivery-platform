package fr.pns.teamc.steat.monitoring.delivery;

import fr.pns.teamc.steat.delivery.BadDeliveryEvent;
import fr.pns.teamc.steat.delivery.BadDeliveryEventListener;
import fr.pns.teamc.steat.delivery.DeliveryFailureStatus;
import fr.pns.teamc.steat.payment.PaymentService;

import java.util.HashMap;
import java.util.Map;
import java.util.Optional;

public class BadDeliveryMonitor implements BadDeliveryEventListener {
    private final RefundPolicy refundPolicy;
    private final Map<DeliveryFailureStatus, IncidentStrategy> strategies;
    private final Map<String, ResolutionStatus> resolutions = new HashMap<>();

    public BadDeliveryMonitor(PaymentService paymentService) {
        refundPolicy = new RefundPolicy(paymentService);
        strategies = Map.of(
                DeliveryFailureStatus.CLIENT_NOT_FOUND, new NoShowStrategy(),
                DeliveryFailureStatus.DELIVERY_POINT_UNREACHABLE, new UnreachablePointStrategy(refundPolicy),
                DeliveryFailureStatus.CANCELLED_BY_USER, new UserCancellationStrategy(refundPolicy),
                DeliveryFailureStatus.CANCELLED_BY_STAFF, new StaffCancellationStrategy(refundPolicy));
    }

    @Override
    public synchronized void onBadDelivery(BadDeliveryEvent event) {
        resolutions.computeIfAbsent(event.infos().deliveryId(),
                id -> strategies.get(event.failureStatus()).resolve(event));
    }

    public synchronized boolean requestRefund(String deliveryId) {
        if (resolutions.get(deliveryId) != ResolutionStatus.REFUND_FAILED) {
            return false;
        }
        ResolutionStatus resolution = refundPolicy.fullRefund();
        resolutions.put(deliveryId, resolution);
        return resolution == ResolutionStatus.CANCELLED_REFUNDED;
    }

    public synchronized Optional<ResolutionStatus> getStatus(String deliveryId) {
        return Optional.ofNullable(resolutions.get(deliveryId));
    }
}
