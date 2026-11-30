import { fetchSuggestions } from "/helpers/suggestions-api.js";

const list = document.getElementById("list");
const cart = document.getElementById("cart");
const suggestions = document.getElementById("suggestions");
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

// --- Suggestions du backend (AI3) ---------------------------------------------------------
let suggestionRequest = 0;

async function refreshSuggestions() {
  if (!cart || !suggestions || !restaurant) return;
  const request = ++suggestionRequest; // ignore les réponses qui arrivent après un changement du panier
  try {
    const items = cart.getItems().filter(({ dish }) => dish.restaurantId === restaurant.id);
    const dishes = await fetchSuggestions(restaurant, items);
    if (request !== suggestionRequest) return;
    const inCart = new Set(items.map(({ dish }) => dish.name));
    suggestions.dishes = dishes.filter(dish => !inCart.has(dish.name));
  } catch (error) {
    if (request !== suggestionRequest) return;
    console.warn("Suggestions unavailable:", error);
    suggestions.dishes = []; // backend éteint ou erreur : le menu continue de fonctionner sans le bloc
  }
}

if (suggestions) {
  suggestions.addEventListener("suggestion-add", (e) => {
    const menuDish = restaurant.dishes.find(d => d.name.trim().toLowerCase() === e.detail.dish.name.trim().toLowerCase());
    const dish = { ...(menuDish ?? e.detail.dish), restaurantId: restaurant.id, restaurantName: restaurant.name };
    cart.set(dish, cart.getQuantity(dish) + 1);
  });
}

if (cart) {
  cart.addEventListener("cart-change", refreshSuggestions);
}
refreshSuggestions();
