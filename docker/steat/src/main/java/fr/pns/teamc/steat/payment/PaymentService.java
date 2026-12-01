package fr.pns.teamc.steat.payment;

public interface PaymentService {
    boolean requestPayment();
    boolean askForRefund();
}
