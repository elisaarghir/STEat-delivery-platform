package fr.pns.teamc.steat.monitoring.delivery;

import fr.pns.teamc.steat.payment.PaymentService;

final class RefundPolicy {
    private final PaymentService paymentService;

    RefundPolicy(PaymentService paymentService) {
        this.paymentService = paymentService;
    }

    ResolutionStatus fullRefund() {
        return paymentService.askForRefund() ? ResolutionStatus.CANCELLED_REFUNDED : ResolutionStatus.REFUND_FAILED;
    }
}
