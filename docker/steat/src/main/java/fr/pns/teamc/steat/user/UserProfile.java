package fr.pns.teamc.steat.user;

import fr.pns.teamc.steat.catalog.RestaurantInfos;
import fr.pns.teamc.steat.other.Location;

import java.util.UUID;

public interface UserProfile {
    UUID id();              // AJOUT
    String name();
    Location location();
    RestaurantInfos restaurantInfos();
}