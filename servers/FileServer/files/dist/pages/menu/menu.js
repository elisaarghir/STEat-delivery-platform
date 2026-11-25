const dishs_for_PolyPizza = [
  {
    name: 'Spaghetti Carbonara',
    cost: 12,
    description: 'Classic Italian pasta with creamy sauce, crisp guanciale & pecorino',
    preparationTime: 15,
    category: 'Main'
  },
  {
    name: 'Margarita',
    cost: 8,
    description: 'Classic Italian margarita with San Marzano tomato & fior di latte',
    preparationTime: 5,
    category: 'Main'
  },
  {
    name: 'Tiramisu',
    cost: 5,
    description: 'Homemade espresso savoiardi, mascarpone cream & dark cocoa powder',
    preparationTime: 2,
    category: 'Dessert'
  },
  {
    name: 'Pizza Diavola ',
    cost: 11,
    description: 'Spicy calabrese salami, fior di latte, roasted chili flakes & basil oil',
    preparationTime: 7,
    category: 'Main'
  },
  {
    name: 'Truffle Tagliatelle',
    cost: 14,
    description: 'Artisanal fresh egg pasta, black truffle cream & aged parmigiano',
    preparationTime: 12,
    category: 'Main'
  },
  {
    name: 'Panna Cotta',
    cost: 4.5,
    description: 'Velvety bourbon vanilla cream topped with tart wild raspberry coulis',
    preparationTime: 1,
    category: 'Dessert'
  }
];

const dishs_for_PolyIndian = [
  {
    name: 'Naan',
    cost: 5,
    description: 'Soft, fluffy naan bread',
    preparationTime: 5,
    category: 'Main'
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
const decodedRestaurantID = Number(decodeURIComponent(restaurantID)) || 1; // Default to PolyPizza if not specified

restaurants.forEach(restaurant => {
  if (decodedRestaurantID === restaurant.id) {
    const name = restaurant.name;
    const nameElement = document.getElementById("name");
    if (nameElement) {
      nameElement.textContent = name + "'s Menu";
    }

    for (const menuDish of restaurant.dishs) {
      const dish = { ...menuDish, restaurantId: restaurant.id, restaurantName: restaurant.name };
      const dishCard = document.createElement("dish-card-menu");
      dishCard.setAttribute("name", dish.name);
      dishCard.setAttribute("cost", dish.cost + " €");
      dishCard.setAttribute("description", dish.description);
      dishCard.setAttribute("preparationTime", dish.preparationTime + " MIN");
      dishCard.setAttribute("category", dish.category);
      dishCard.setAttribute("quantity", cart ? cart.getQuantity(dish) : 0);

      dishCard.addEventListener("quantity-change", (e) => {
        if (cart && !cart.set(dish, e.detail.quantity)) {
          e.preventDefault();
        }
      });
      list.appendChild(dishCard);
    }
  }
});

if (cart) {
  cart.addEventListener("cart-change", (e) => {
    const cards = list.querySelectorAll("dish-card-menu, dish-card");
    for (const card of cards) {
      if (card.getAttribute("name") === e.detail.dish.name) {
        card.setAttribute("quantity", e.detail.quantity);
      }
    }
  });
}
