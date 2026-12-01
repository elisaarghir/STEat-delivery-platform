package fr.pns.teamc.steat.user;

import fr.pns.teamc.steat.other.ChangeListener;

import java.util.List;
import java.util.Optional;
import java.util.UUID;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.stream.Stream;

public class UserManager {

    // MODIFIÉ : liste thread-safe (le serveur HTTP peut traiter plusieurs requêtes en parallèle)
    private final List<UserProfile> users = new CopyOnWriteArrayList<>();
    private final UserFactory factory;
    private final List<ChangeListener> changeListeners = new CopyOnWriteArrayList<>();

    public void addChangeListener(ChangeListener listener) {
        changeListeners.add(listener);
    }
    public void restore(List<UserProfile> values) { users.clear(); users.addAll(values); }

    public UserManager() {
        this(true);
    }

    public UserManager(boolean seed) {
        factory = new UserFactory(this);
        if (seed) users.addAll(UserFactory.initialUsers());
    }

    public UserFactory factory(){
        return factory;
    }

    void addUser(UserProfile user) {
        users.add(user);
        changeListeners.forEach(ChangeListener::onChange);
    }

    public Stream<UserProfile> getUsers() {
        return users.stream();
    }

    // AJOUT
    public Optional<UserProfile> findById(UUID id) {
        return users.stream().filter(u -> u.id().equals(id)).findFirst();
    }

}
