const dishs_for_PolyPizza = [
  {
    name: 'Spaghetti Carbonara', cost: 12,
    description: 'Classic Italian pasta with creamy sauce',
    preparationTime: 15, category: 'Main'
  },
  {
    name: 'Margarita', cost: 8,
    description: 'Classic Italian margarita',
    preparationTime: 5, category: 'Main'
  },
  {
    name: 'Tiramisu', cost: 5,
    description: 'Classic Italian tiramisu',
    preparationTime: 10, category: 'Dessert'
  },
  {
    name: 'Bolognese', cost: 10,
    description: 'Classic Italian bolognese',
    preparationTime: 15, category: 'Main'
  }

];

const dishs_for_PolyIndian = [
  {
    name: 'Naan', cost: 5,
    description: 'Soft, fluffy naan bread',
    preparationTime: 5, category: 'main'
  }
];

const restaurants = [
  { "id": 1, name: "PolyPizza", dishs: dishs_for_PolyPizza },
  { "id": 3, name: "PolyIndian", dishs: dishs_for_PolyIndian }
];

const list = document.getElementById("list");
const cart = document.getElementById("cart");
const params = new URLSearchParams(window.location.search);
const restaurantID = params.get("restaurant");
const decodedRestaurantID = Number(decodeURIComponent(restaurantID));

restaurants.forEach(restaurant => {
  if (decodedRestaurantID === restaurant.id) {
    const name = restaurant.name;
    const nameElement = document.getElementById("name");
    nameElement.textContent = name + "'s Menu";
    for (const menuDish of restaurant.dishs) {
      const dish = { ...menuDish, restaurantId: restaurant.id, restaurantName: restaurant.name };
      const dishCard = document.createElement("dish-card");
      dishCard.setAttribute("name", dish.name);
      dishCard.setAttribute("cost", dish.cost + " €");
      dishCard.setAttribute("description", dish.description);
      dishCard.setAttribute("preparationTime", dish.preparationTime + " Min");
      dishCard.setAttribute("category", dish.category);
      dishCard.setAttribute("quantity", cart.getQuantity(dish));

      dishCard.addEventListener("quantity-change", (e) => {
        if (!cart.set(dish, e.detail.quantity)) e.preventDefault();
      });
      list.appendChild(dishCard);
    }
  }
});
