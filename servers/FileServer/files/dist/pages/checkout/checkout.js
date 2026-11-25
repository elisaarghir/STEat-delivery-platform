const list = document.getElementById("list");
let items = [];

try {
  const savedItems = JSON.parse(localStorage.getItem("cart") ?? "[]");
  if (Array.isArray(savedItems)) items = savedItems;
} catch {
  items = [];
}

if (items.length === 0) {
  list.textContent = "Your cart is empty.";
} else {
  for (const { dish, quantity } of items) {
    if (!dish) continue;

    const dishCard = document.createElement("dish-card");
    dishCard.setAttribute("name", dish.name ?? "");
    dishCard.setAttribute("cost", `${dish.cost ?? ""} €`);
    dishCard.setAttribute("description", dish.description ?? "");
    dishCard.setAttribute("preparationTime", `${dish.preparationTime ?? ""} Min`);
    dishCard.setAttribute("category", dish.category ?? "");
    dishCard.setAttribute("quantity", quantity ?? 0);
    list.appendChild(dishCard);
  }
}
