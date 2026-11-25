async function getRestaurants() {
  const response = await fetch("http://localhost:9001/api/catalog/get");

  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}
async function getAllUser() {
  const response = await fetch(`http://localhost:9001/api/user/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}

async function getUser(id) {
  const response = await fetch(`http://localhost:9001/api/user/${id}/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}

const list = document.getElementById("list");

getAllUser().then((data) => {
  const userId = data[0].id;
  localStorage.setItem("userId", userId);
});

getRestaurants().then((data) => {
  console.log(data);
  data.forEach(({ id, name, type, location, priceRange, timeRange, dishes }) => {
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
});
