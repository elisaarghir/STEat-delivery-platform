package fr.pns.teamc.steat.app;

import fr.pns.teamc.steat.catalog.Catalog;
import fr.pns.teamc.steat.catalog.CatalogService;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.catalog.RestaurantInfos;
import fr.pns.teamc.steat.delivery.BadDeliveryEvent;
import fr.pns.teamc.steat.delivery.DeliveryFailureStatus;
import fr.pns.teamc.steat.delivery.DeliveryService;
import fr.pns.teamc.steat.monitoring.AlertStore;
import fr.pns.teamc.steat.monitoring.FailureRateRule;
import fr.pns.teamc.steat.monitoring.delivery.ResolutionStatus;
import fr.pns.teamc.steat.order.Order;
import fr.pns.teamc.steat.order.OrderController;
import fr.pns.teamc.steat.order.OrderInfos;
import fr.pns.teamc.steat.other.Location;
import fr.pns.teamc.steat.user.UserFactory;
import fr.pns.teamc.steat.user.UserManager;
import fr.pns.teamc.steat.user.UserProfile;

import java.time.LocalTime;
import java.util.UUID;
import java.util.List;
import java.util.Optional;
import java.util.stream.Stream;

public class Session {
    private final App APP_INSTANCE;

    public Session(App appInstance){
        APP_INSTANCE = appInstance;
    }

    public Order order(UserProfile userProfile, Restaurant restaurant){
        return APP_INSTANCE.getOrderController().createOrder(userProfile,restaurant);
    }

    public List<LocalTime> getAvailableDeliveryTimes(Order order){
        return APP_INSTANCE.getOrderController().getAvailableDeliveryTimes(order);
    }

    public List<Location> getDeliveryLocations(){
        return APP_INSTANCE.getOrderController().getDeliveryLocations();
    }

    public void chooseDeliveryTime(Order order, LocalTime deliveryTime){
        APP_INSTANCE.getOrderController().chooseDeliveryTime(order, deliveryTime);
    }

    public void chooseDeliveryLocation(Order order, Location deliveryLocation){
        APP_INSTANCE.getOrderController().chooseDeliveryLocation(order, deliveryLocation);
    }

    public void validateOrder(Order order){
        APP_INSTANCE.getOrderController().validateOrder(order);
    }

    public boolean completeOrder(UserProfile userProfile, Order order){
        return APP_INSTANCE.getOrderController().processOrder(userProfile, order);
    }

    public void cancelOrder(OrderInfos order) {
        APP_INSTANCE.getBadDeliveryMonitor().onBadDelivery(
                new BadDeliveryEvent(order.deliveryInfos(), DeliveryFailureStatus.CANCELLED_BY_USER));
    }

    public boolean requestRefund(OrderInfos order) {
        return APP_INSTANCE.getBadDeliveryMonitor().requestRefund(order.deliveryInfos().deliveryId());
    }

    public Optional<ResolutionStatus> getIncidentStatus(OrderInfos order) {
        return APP_INSTANCE.getBadDeliveryMonitor().getStatus(order.deliveryInfos().deliveryId());
    }

    public UserManager getUserManager() {
        return APP_INSTANCE.getUserManager();
    }

    public CatalogService getCatalogService() {
        return APP_INSTANCE.getCatalogService();
    }

    public DeliveryService getDeliveryService() {
        return APP_INSTANCE.getDeliveryService();
    }

    public FailureRateRule getFailureRateRule() {
        return APP_INSTANCE.getFailureRateRule();
    }

    public AlertStore getAlertStore() {
        return APP_INSTANCE.getAlertStore();
    }

    public List<Dish> getRecommendations(Order order){
        return APP_INSTANCE.getOrderController().getRecommendations(order);
    }

    public List<Dish> getRecommendations(UserProfile user, Order order){
        return APP_INSTANCE.getOrderController().getRecommendations(user, order);
    }

    public UserProfile register(String name, Location location) {
        return APP_INSTANCE.getUserManager().factory().createUser(name, location);
    }

    public UserProfile registerStaff(String name, Location location, RestaurantInfos restaurantInfos) {
        return APP_INSTANCE.getUserManager().factory().createStaff(name, location, restaurantInfos);
    }

    public Stream<OrderInfos> getPreviousOrders(UserProfile userProfile){
        return APP_INSTANCE.getOrderController().getOrderSaver().getOrders(userProfile);
    }

    public Catalog getCatalog() {
        return APP_INSTANCE.getCatalogService().getCatalog();
    }

    public Restaurant getRestaurant(UUID id) {
        return APP_INSTANCE.getCatalogService().getRestaurant(id);
    }

    public Restaurant getRestaurant(String name) {
        return APP_INSTANCE.getCatalogService().getRestaurant(name);
    }

    public void addDish(UserProfile staff, Dish dish) {
        APP_INSTANCE.getCatalogService().addDish(staff, dish);
    }

    public void updateDish(UserProfile staff, String dishName, Dish updatedDish) {
        APP_INSTANCE.getCatalogService().updateDish(staff, dishName, updatedDish);
    }

    public void removeDish(UserProfile staff, String dishName) {
        APP_INSTANCE.getCatalogService().removeDish(staff, dishName);
    }
}
