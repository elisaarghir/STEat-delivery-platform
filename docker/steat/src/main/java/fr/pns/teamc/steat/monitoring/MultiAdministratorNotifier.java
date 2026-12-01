package fr.pns.teamc.steat.monitoring;

import java.util.List;
import java.util.logging.Level;
import java.util.logging.Logger;

public class MultiAdministratorNotifier implements AdministratorNotifier {

    private static final Logger LOGGER = Logger.getLogger(MultiAdministratorNotifier.class.getName());

    private final List<AdministratorNotifier> notifiers;

    public MultiAdministratorNotifier(List<AdministratorNotifier> notifiers) {
        this.notifiers = notifiers;
    }

    public void notify(Alert alert) {
        for (AdministratorNotifier notifier : notifiers) {
            try {
                notifier.notify(alert);
            } catch (RuntimeException e) {
                LOGGER.log(Level.SEVERE, "Alert " + alert.type() + " could not be sent: " + e.getMessage());
            }
        }
    }
}
