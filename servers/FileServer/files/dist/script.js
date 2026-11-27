//default staff user to fake a discount
const staffId = window.discountVisual.staffId;

async function getRestaurants() {
  const response = await fetch("/api/catalog/get");

  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}


const discount = window.discountVisual.discount;
async function postDiscount() {
  const response = await fetch("/api/catalog/discount", {
    method: "POST",
    headers: {
      "X-User-Id": staffId,
      "Content-Type": "application/json",
    },
    body: JSON.stringify(discount),
  });

  if (!response.ok) {
    throw new Error("Failed to post discount");
  }
}

const loyaltyDiscount = { amount: 20, nbPreviousOrder: 3 };
async function postLoyaltyDiscount() {
  const response = await fetch("/api/catalog/loyalty-discount", {
    method: "POST",
    headers: {
      "X-User-Id": staffId,
      "Content-Type": "application/json",
    },
    body: JSON.stringify(loyaltyDiscount),
  });

  if (!response.ok) {
    throw new Error("Failed to post loyalty discount");
  }

}

const list = document.getElementById("list");

try {
  await postDiscount();
  await postLoyaltyDiscount();

} catch (error) {
  console.error(error);
}

const restaurants = await getRestaurants();

restaurants.forEach(({ id, name, type, location, priceRange, timeRange, dishes }) => {
  const card = document.createElement("restaurant-card");
  card.setAttribute("id", id);
  card.setAttribute("name", name);
  card.setAttribute("type", type);
  card.setAttribute("location", location.city);
  card.setAttribute("priceRange", priceRange);
  card.setAttribute("timeRange", timeRange + " Min");
  card.setAttribute("dishes", JSON.stringify(dishes));

  list.appendChild(card);
});
