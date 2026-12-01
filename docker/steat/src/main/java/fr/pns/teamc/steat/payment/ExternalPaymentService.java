package fr.pns.teamc.steat.payment;

import java.util.Random;

public class ExternalPaymentService implements PaymentService {

    private final Random random;
    private final boolean alwaysAcceptPayments;

    public ExternalPaymentService(Random random, boolean alwaysAcceptPayments) {
        this.random = random;
        this.alwaysAcceptPayments = alwaysAcceptPayments;
    }
    public ExternalPaymentService(Random random) {
        this(random, false);
    }
    public ExternalPaymentService() {
        this(new Random());
    }
    public boolean requestPayment() {
        return alwaysAcceptPayments || random.nextBoolean();
    }
    public boolean askForRefund() {
        return random.nextBoolean();
    }
}
