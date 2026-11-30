function getPriceRange(dishes) {
  const prices = (Array.isArray(dishes) ? dishes : [])
    .map((dish) => {
      const cost = dish?.cost;
      if (cost == null || cost === "") return NaN;
      return typeof cost === "number"
        ? cost
        : Number.parseFloat(String(cost).trim().replace(",", "."));
    })
    .filter((price) => Number.isFinite(price) && price >= 0);

  if (prices.length === 0) return "N/A";

  const min = Math.min(...prices);
  const max = Math.max(...prices);
  const format = (price) => `${Number.isInteger(price) ? price : price.toFixed(2)} €`;
  return min === max ? format(min) : `${format(min)} – ${format(max)}`;
}

const userID = localStorage.getItem("userId");

async function getUser(id) {
  const response = await fetch(`/api/user/${id}/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch user");
  }
  const data = await response.json();
  return data;
}

async function getRestaurants() {
  const response = await fetch("/api/catalog/get");

  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}


async function getDeliveryDurationMinutes(origin, destination) {
  const response = await fetch('/ps7/itinerary/itinerary', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ origin, destination }),
    signal: AbortSignal.timeout(60000)
  });

  if (!response.ok) {
    throw new Error(`PS7 : HTTP ${response.status}`);
  }

  const route = await response.json();
  return {
    minutes: route.totalDistanceSeconds / 60,
  };
}

const list = document.getElementById("list");
const listMessage = document.getElementById("list-message");
const filters = document.getElementById("filters");
const typeFilter = document.getElementById("filter-type");
const priceFilter = document.getElementById("filter-price");
const nameFilter = document.getElementById("filter-name");
let userLocation = null;
let searchVersion = 0;

function cuisineLabel(type) {
  return String(type).toLowerCase().split("_").map((word) => word[0].toUpperCase() + word.slice(1)).join(" ");
}

async function searchRestaurants() {
  const params = new URLSearchParams();
  if (typeFilter.value) params.set("type", typeFilter.value);
  const maxPrice = Number.parseFloat(priceFilter.value);
  if (Number.isFinite(maxPrice) && maxPrice >= 0) params.set("maxPrice", String(maxPrice));
  const response = await fetch(`/api/catalog/search?${params}`);
  const body = await response.json().catch(() => null);
  if (!response.ok) {
    throw new Error(body?.error ?? `Search failed (${response.status})`);
  }
  const name = nameFilter.value.trim().toLowerCase();
  return name ? body.filter((restaurant) => restaurant.name.toLowerCase().includes(name)) : body;
}

function renderRestaurants(restaurants) {
  list.replaceChildren();
  restaurants.forEach(({ id, name, restaurantType, location, dishes }) => {
    const card = document.createElement("restaurant-card");
    card.setAttribute("id", id);
    card.setAttribute("name", name);
    card.setAttribute("type", cuisineLabel(restaurantType));
    card.setAttribute("location", location.city);
    card.setAttribute("priceRange", getPriceRange(dishes));
    card.setAttribute("timeRange", userLocation ? "…" : "–");
    card.setAttribute("dishes", JSON.stringify(dishes));
    list.appendChild(card);
    if (userLocation) {
      getDeliveryDurationMinutes(location, userLocation)
        .then(({ minutes }) => card.setAttribute("timeRange", `${Math.round(minutes)} Min`))
        .catch(() => card.setAttribute("timeRange", "–"));
    }
  });
  listMessage.textContent = restaurants.length === 0 ? "No restaurant matches these filters." : "";
}

async function applyFilters() {
  const version = ++searchVersion;
  try {
    const restaurants = await searchRestaurants();
    if (version === searchVersion) renderRestaurants(restaurants);
  } catch (error) {
    if (version === searchVersion) listMessage.textContent = error.message;
  }
}

async function start() {
  if (userID) {
    try {
      userLocation = (await getUser(userID)).location;
    } catch {
      userLocation = null;
    }
  }
  try {
    const restaurants = await getRestaurants();
    const types = [...new Set(restaurants.map((restaurant) => restaurant.restaurantType).filter(Boolean))].sort();
    types.forEach((type) => {
      const option = document.createElement("option");
      option.value = type;
      option.textContent = cuisineLabel(type);
      typeFilter.appendChild(option);
    });
    renderRestaurants(restaurants);
  } catch (error) {
    listMessage.textContent = error.message;
  }
}

typeFilter.addEventListener("change", applyFilters);
priceFilter.addEventListener("input", applyFilters);
nameFilter.addEventListener("input", applyFilters);
filters.addEventListener("reset", () => setTimeout(applyFilters));
filters.addEventListener("submit", (event) => event.preventDefault());

start();
