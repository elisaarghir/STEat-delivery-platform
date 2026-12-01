package fr.pns.teamc.steat.monitoring;

import java.util.logging.Logger;

public class LoggerAdministratorNotifier implements AdministratorNotifier {

    private static final Logger LOGGER = Logger.getLogger(LoggerAdministratorNotifier.class.getName());

    public void notify(Alert alert) {
        LOGGER.warning("Alert " + alert.type() + " on delivery " + alert.deliveryId() + ": measured value " + alert.measuredValue()
                + ", threshold " + alert.threshold() + ", at " + alert.timestamp());
    }
}
