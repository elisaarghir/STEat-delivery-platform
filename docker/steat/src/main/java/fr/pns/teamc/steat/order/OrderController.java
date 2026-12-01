package fr.pns.teamc.steat.order;

import fr.pns.teamc.steat.app.App;
import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.Restaurant;
import fr.pns.teamc.steat.delivery.DeliveryInfos;
import fr.pns.teamc.steat.delivery.DeliveryRequest;
import fr.pns.teamc.steat.delivery.DeliveryService;
import fr.pns.teamc.steat.other.Location;
import fr.pns.teamc.steat.payment.PaymentService;
import fr.pns.teamc.steat.user.UserProfile;

import java.time.LocalDateTime;
import java.time.LocalTime;
import java.util.List;

public class OrderController {

    private final App APP_INSTANCE;
    private final OrderSaver orderSaver;


    public OrderController(App appInstance){
        APP_INSTANCE = appInstance;
        orderSaver = new OrderSaver();
    }

    public Order createOrder(UserProfile userProfile,Restaurant restaurant ){
        int previousOrderSameRestaurant = (int) orderSaver.getOrders(userProfile).filter(orderInfos -> orderInfos.restaurant().equals(restaurant)).count();
        return new Order(previousOrderSameRestaurant,restaurant);
    };

    /** Suggestions for an order; empty while no dish has been added. Never fails the order. */
    public List<Dish> getRecommendations(Order order){
        if (order.getOrderItems().isEmpty()){
            return List.of();
        }
        return APP_INSTANCE.getRecommendationStrategy().suggest(order);
    }

    /** Same, but the strategy may use the habits of the user (past orders). */
    public List<Dish> getRecommendations(UserProfile user, Order order){
        if (order.getOrderItems().isEmpty()){
            return List.of();
        }
        return APP_INSTANCE.getRecommendationStrategy().suggest(user, order);
    }

    public OrderSaver getOrderSaver(){
        return orderSaver;
    }

    public List<LocalTime> getAvailableDeliveryTimes(Order order){
        return getAvailableDeliveryTimes(order, LocalDateTime.now());
    }

    public List<LocalTime> getAvailableDeliveryTimes(Order order, LocalDateTime evaluationTime){
        Location deliveryLocation = order.getDeliveryLocation();
        if (deliveryLocation == null){
            throw new IllegalStateException("Choose the delivery location before the delivery time");
        }
        Restaurant restaurant = order.getRestaurant();
        LocalDateTime readyAt = evaluationTime;
        if (restaurant.getCapacityPolicy() != null) readyAt = restaurant.getPreparationTime(order, evaluationTime);
        return APP_INSTANCE.getDeliveryService().getAvailableSlots(restaurant, deliveryLocation, readyAt);
    }

    public List<Location> getDeliveryLocations(){
        return APP_INSTANCE.getDeliveryService().getDeliveryLocations();
    }

    public void chooseDeliveryTime(Order order, LocalTime deliveryTime){
        chooseDeliveryTime(order, deliveryTime, LocalDateTime.now());
    }

    public void chooseDeliveryTime(Order order, LocalTime deliveryTime, LocalDateTime evaluationTime){
        if (!getAvailableDeliveryTimes(order, evaluationTime).contains(deliveryTime)){
            throw new IllegalArgumentException("This delivery time is not available");
        }
        order.setDeliveryTime(deliveryTime);
    }

    public void chooseDeliveryLocation(Order order, Location deliveryLocation){
        if (!getDeliveryLocations().contains(deliveryLocation)){
            throw new IllegalArgumentException("This delivery location is not available");
        }
        order.setDeliveryLocation(deliveryLocation);
    }

    public void validateOrder(Order order){
        order.validate();
    }

    public boolean processOrder(UserProfile userProfile, Order order){
        return processOrder(userProfile, order, LocalDateTime.now());
    }

    public boolean processOrder(UserProfile userProfile, Order order, LocalDateTime evaluationTime){
        if (!order.isValidated()){
            throw new IllegalStateException("The order must be validated before payment");
        }

        Restaurant restaurant = order.getRestaurant();
        if (restaurant.getCapacityPolicy() != null) restaurant.getPreparationTime(order, evaluationTime);

        PaymentService paymentService = APP_INSTANCE.getPaymentService();
        if (!paymentService.requestPayment()){
            System.out.println("The payment was refused, the order is not completed.");
            return false;
        }
        if (restaurant.getCapacityPolicy() != null) order.setPreparationTime(restaurant.reservePreparation(order, evaluationTime));

        DeliveryService deliveryService = APP_INSTANCE.getDeliveryService();
        LocalDateTime preparationTime = order.getPreparationTime();
        DeliveryRequest request = new DeliveryRequest(restaurant.getLocation(), order.getDeliveryLocation(),
                order.getDeliveryTime(), userProfile.name(), preparationTime == null ? null : preparationTime.toLocalDate());
        DeliveryInfos infos = deliveryService.askForDelivery(request);

        System.out.println("The order is completed.");
        getOrderSaver().saveOrder(order, infos, userProfile);
        deliveryService.completeDelivery(infos);
        return true;
    }
}
