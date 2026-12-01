package fr.pns.teamc.steat.monitoring;

import fr.pns.teamc.steat.delivery.DeliveryEvent;
import fr.pns.teamc.steat.delivery.DeliveryEventListener;
import fr.pns.teamc.steat.delivery.DeliveryStatus;

import java.util.List;

public class DeliveryMonitor implements DeliveryEventListener {

    private final List<AlertRule> rules;
    private final AdministratorNotifier notifier;

    public DeliveryMonitor(List<AlertRule> rules, AdministratorNotifier notifier) {
        this.rules = rules;
        this.notifier = notifier;
    }

    public void onDeliveryUpdate(DeliveryEvent event) {
        checkRules(event);
    }

    public void onDeliveryFailure(DeliveryEvent event) {
        checkRules(event);
    }

    private void checkRules(DeliveryEvent event) {
        if (event.status() != DeliveryStatus.SUCCESS && event.status() != DeliveryStatus.FAILED) {
            return;
        }
        for (AlertRule rule : rules) {
            Alert alert = rule.evaluate(event);
            if (alert != null) {
                notifier.notify(alert);
            }
        }
    }
}
