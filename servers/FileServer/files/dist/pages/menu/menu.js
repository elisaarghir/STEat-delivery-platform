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
  { "id": 1, dishs: dishs_for_PolyPizza },
  { "id": 3, dishs: dishs_for_PolyIndian }
];

const list = document.getElementById("list");
const params = new URLSearchParams(window.location.search);
const restaurantID = params.get("restaurant");
const decodedRestaurantID = Number(decodeURIComponent(restaurantID));

restaurants.forEach(restaurant => {
  console.log(restaurant.id, "decodedRestaurantID", decodedRestaurantID);

  if (decodedRestaurantID === restaurant.id) {
    for (const dish of restaurant.dishs) {
      const dishCard = document.createElement("dish-card");
      dishCard.setAttribute("name", dish.name);
      dishCard.setAttribute("cost", dish.cost + " €");
      dishCard.setAttribute("description", dish.description);
      dishCard.setAttribute("preparationTime", dish.preparationTime + " Min");
      dishCard.setAttribute("category", dish.category);
      list.appendChild(dishCard);
    }
  }
});
