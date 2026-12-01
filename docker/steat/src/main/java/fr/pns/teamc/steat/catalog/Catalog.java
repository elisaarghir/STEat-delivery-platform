package fr.pns.teamc.steat.catalog;

import fr.pns.teamc.steat.other.Location;

import java.util.List;
import java.util.Optional;
import java.util.UUID;
import java.util.stream.Stream;

public class Catalog {
    private final List<RestaurantInfos> restaurants;

    public Catalog(List<RestaurantInfos> restaurants){
        this.restaurants = List.copyOf(restaurants);
    }
    public Catalog(Stream<RestaurantInfos> restaurants){
        this.restaurants = List.copyOf(restaurants.toList());
    }

    public Stream<RestaurantInfos> all(){
        return restaurants.stream();
    }

    public Stream<RestaurantInfos> byName(String name){
        return restaurants.stream().filter(r -> r.name().equalsIgnoreCase(name));
    }

    public Optional<RestaurantInfos> byId(UUID id) {
        return restaurants.stream()
                .filter(r -> r.id().equals(id))
                .findFirst();
    }

    public Stream<RestaurantInfos> byType(RestaurantType type) {
        return restaurants.stream()
                .filter(r -> r.restaurantType() == type);
    }

    public Stream<RestaurantInfos> byCity(String city) {
        return restaurants.stream()
                .filter(r -> r.location().city().equalsIgnoreCase(city));
    }

    public Stream<RestaurantInfos> withMaxPrice(double maxPrice) {
        return restaurants.stream()
                .filter(r -> r.dishes().stream()
                        .anyMatch(d -> d.cost() <= maxPrice));
    }

    public Stream<RestaurantInfos> withDishName(String dishName) {
        return restaurants.stream()
                .filter(r -> r.dishes().stream()
                        .anyMatch(d -> d.name().equalsIgnoreCase(dishName)));
    }

}
