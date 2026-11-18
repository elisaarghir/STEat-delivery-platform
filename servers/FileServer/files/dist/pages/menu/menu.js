const dishs = [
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

const list = document.getElementById("list");

dishs.forEach(dish => {
  const dishCard = document.createElement("dish-card");
  dishCard.setAttribute("name", dish.name);
  dishCard.setAttribute("cost", dish.cost + " €");
  dishCard.setAttribute("description", dish.description);
  dishCard.setAttribute("preparationTime", dish.preparationTime + " Min");
  dishCard.setAttribute("category", dish.category);
  list.appendChild(dishCard);
});
