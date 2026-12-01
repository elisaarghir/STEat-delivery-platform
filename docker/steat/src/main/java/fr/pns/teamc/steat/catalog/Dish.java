package fr.pns.teamc.steat.catalog;

public record Dish(String name, int cost, String description, int preparationTime, DishCategory category) {

    private static final int DEFAULT_PREPARATION_TIME = 1;

    public Dish {
        if (preparationTime <= 0) throw new IllegalArgumentException("Preparation time must be strictly positive");
    }

    public Dish(String name, int cost, String description) {
        this(name, cost, description, DEFAULT_PREPARATION_TIME, DishCategory.OTHER);
    }

    public Dish(String name, int cost, String description, int preparationTime) {
        this(name, cost, description, preparationTime, DishCategory.OTHER);
    }

    public Dish(String name, int cost, String description, DishCategory category) {
        this(name, cost, description, DEFAULT_PREPARATION_TIME, category);
    }
}
