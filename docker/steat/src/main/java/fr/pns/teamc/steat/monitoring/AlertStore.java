package fr.pns.teamc.steat.monitoring;

import fr.pns.teamc.steat.persistence.JsonFile;

import java.util.List;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.logging.Level;
import java.util.logging.Logger;

public class AlertStore implements AdministratorNotifier {

    private static final Logger LOGGER = Logger.getLogger(AlertStore.class.getName());

    private final List<Alert> alerts = new CopyOnWriteArrayList<>();
    private final JsonFile<Alert[]> file;

    public AlertStore(JsonFile<Alert[]> file) {
        this.file = file;
        if (file != null && file.exists()) {
            alerts.addAll(List.of(file.read()));
        }
    }

    public AlertStore() {
        this(null);
    }

    public synchronized void notify(Alert alert) {
        alerts.add(alert);
        save();
    }

    public List<Alert> getAlerts() {
        return List.copyOf(alerts);
    }

    public synchronized void clear() {
        alerts.clear();
        save();
    }

    private void save() {
        if (file == null) {
            return;
        }
        try {
            file.write(alerts.toArray(Alert[]::new));
        } catch (RuntimeException e) {
            LOGGER.log(Level.SEVERE, "Cannot save the alerts", e);
        }
    }
}
