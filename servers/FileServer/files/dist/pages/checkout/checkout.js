const list = document.getElementById("list");
let items = [];

function loadItems() {
  try {
    const savedItems = JSON.parse(localStorage.getItem("cart") ?? "[]");
    items = Array.isArray(savedItems) ? savedItems : [];
  } catch {
    items = [];
  }
}

function renderItems() {
  list.replaceChildren();

  if (items.length === 0) {
    const emptyState = document.createElement("div");
    emptyState.className = "empty-cart";

    const message = document.createElement("p");
    message.className = "empty-cart-message";
    message.textContent = "Your cart is empty.";

    const browseButton = document.createElement("a");
    browseButton.className = "empty-cart-btn";
    browseButton.href = "/index.html";
    browseButton.textContent = "Discover Restaurants";

    emptyState.append(message, browseButton);
    list.appendChild(emptyState);
    return;
  }

  for (const { dish, quantity } of items) {
    if (!dish) continue;

    const dishCard = document.createElement("dish-card");
    dishCard.setAttribute("name", dish.name ?? "");
    dishCard.setAttribute("restaurantid", dish.restaurantId ?? "");
    dishCard.setAttribute("cost", `${dish.cost ?? ""} €`);
    dishCard.setAttribute("description", dish.description ?? "");
    dishCard.setAttribute("preparationTime", `${dish.preparationTime ?? ""} Min`);
    dishCard.setAttribute("category", dish.category ?? "");
    dishCard.setAttribute("quantity", quantity ?? 0);
    list.appendChild(dishCard);
  }
}

list.addEventListener("quantity-change", (event) => {
  const dishName = event.target.getAttribute("name");
  const itemIndex = items.findIndex(({ dish }) => dish?.name === dishName);
  if (itemIndex === -1) return;

  const quantity = Math.max(0, Number(event.detail?.quantity) || 0);
  const dish = items[itemIndex].dish;
  if (quantity === 0) {
    items.splice(itemIndex, 1);
  } else {
    items[itemIndex] = { ...items[itemIndex], quantity };
  }

  localStorage.setItem("cart", JSON.stringify(items));
  renderItems();
  window.dispatchEvent(new CustomEvent("cart-change", {
    detail: { dish, quantity },
  }));
});

loadItems();
renderItems();
