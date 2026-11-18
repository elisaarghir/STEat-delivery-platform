const restaurants = [
  { id: 1, name: "PolyPizza", type: "Pizza", location: "Lyon", priceRange: "€€", timeRange: "18-23" },
  { id: 2, name: "PolyChinese", type: "Chinese", location: "Lyon", priceRange: "€€€", timeRange: "18-23" },
  { id: 3, name: "PolyIndian", type: "Indian", location: "Lyon", priceRange: "€€", timeRange: "18-23" },
  { id: 4, name: "PolyVietnamese", type: "Vietnamese", location: "Lyon", priceRange: "€", timeRange: "18-23" },
];

const list = document.getElementById("list");

restaurants.forEach(({ id, name, type, location, priceRange, timeRange }) => {
  const card = document.createElement("restaurant-card");
  card.setAttribute("id", id);
  card.setAttribute("name", name);
  card.setAttribute("type", type);
  card.setAttribute("location", location);
  card.setAttribute("priceRange", priceRange);
  card.setAttribute("timeRange", timeRange + " Min");


  list.appendChild(card);
});
