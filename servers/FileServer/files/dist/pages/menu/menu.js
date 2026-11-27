const list = document.getElementById("list");
const cart = document.getElementById("cart");
const params = new URLSearchParams(window.location.search);
const restaurantID = params.get("restaurant");
const decodedRestaurantID = Number(decodeURIComponent(restaurantID)) || 1; // Default to PolyPizza if not specified

const restaurant = JSON.parse(localStorage.getItem("selectedRestaurant"));


if (!restaurant || String(restaurant.id) !== restaurantID) {
  console.error("Selected restaurant is missing or doesn't match the URL");
} else {
  document.getElementById("name").textContent = `${restaurant.name}'s Menu`;
  for (const menuDish of restaurant.dishes) {
    const dish = { ...menuDish, restaurantId: restaurant.id, restaurantName: restaurant.name };
    const dishCard = document.createElement("dish-card-menu");
    dishCard.setAttribute("name", dish.name);
    dishCard.setAttribute("restaurantid", dish.restaurantId);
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
