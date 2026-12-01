package fr.pns.teamc.steat.order;

import fr.pns.teamc.steat.catalog.Dish;
import fr.pns.teamc.steat.catalog.Restaurant;

public class OrderItem {
    private final Order order;
    private final Dish dish;
    private final int amount;

    public int getTotalPrice() {
        return totalPrice;
    }

    public int getAmount() {
        return amount;
    }

    public Restaurant getRestaurant() {
        return order.getRestaurant();
    }

    private final int totalPrice;

    public OrderItem(Order order, Dish dish, int amount) {
        if (order == null) throw new IllegalArgumentException("Order cannot be null");
        if (dish == null) throw new IllegalArgumentException("Dish cannot be null");
        if (amount <= 0) throw new IllegalArgumentException("Amount must be strictly positive");
        this.order = order;
        this.dish = dish;
        this.amount = amount;
        this.totalPrice = computePrice(order.getPreviousOrderSameRestaurant());
    }

    public OrderItem(Dish dish, int amount, Restaurant restaurant, int nbPreviousOrder){
        this(new Order(nbPreviousOrder, restaurant), dish, amount);
    }

    OrderItem(Order order, Dish dish, int amount, int totalPrice) {
        this.order = order; this.dish = dish; this.amount = amount; this.totalPrice = totalPrice;
    }

    private int computePrice(int nbPreviousOrder){
        return dish.cost()*amount*(100-getRestaurant().getTotalDiscount(nbPreviousOrder))/100;
    }

    public Order order() {
        return order;
    }

    public Dish dish() {
        return dish;
    }

    public int amount() {
        return amount;
    }
}
