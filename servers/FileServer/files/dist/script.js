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

if (!userID) {
  localStorage.setItem("userId", "ae435a56-91a6-5190-af73-e38aec0a6b6d");
  window.location.reload();
  userID = localStorage.getItem("userId");
}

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

getRestaurants().then(async (data) => {
  const userLocation = (await getUser(userID)).location;

  data.forEach(async ({ id, name, restaurantType, location, dishes }) => {
    const card = document.createElement("restaurant-card");
    card.setAttribute("id", id);
    card.setAttribute("name", name);
    card.setAttribute("type", restaurantType);
    card.setAttribute("location", location.city);
    const priceRange = getPriceRange(dishes);
    card.setAttribute("priceRange", priceRange);
    let { minutes } = await getDeliveryDurationMinutes(location, userLocation);
    minutes = Math.round(minutes);
    card.setAttribute("timeRange", `${minutes} Min`);
    card.setAttribute("dishes", JSON.stringify(dishes));

    list.appendChild(card);
  });
});
