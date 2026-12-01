package fr.pns.teamc.steat.catalog;

import fr.pns.teamc.steat.other.Location;

import java.util.List;
import java.util.UUID;

public record RestaurantInfos(UUID id, String name, RestaurantType restaurantType, Location location, List<Dish> dishes) {
    public static RestaurantInfos from(Restaurant restaurant) {
        return new RestaurantInfos(
                restaurant.getId(),
                restaurant.getName(),
                restaurant.getRestaurantType(),
                restaurant.getLocation(),
                restaurant.getDishes().toList()
        );
    }
}
