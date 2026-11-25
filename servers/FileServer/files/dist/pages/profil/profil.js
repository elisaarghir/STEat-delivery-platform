const userId = localStorage.getItem("userId");

async function getUserData() {
  const response = await fetch(`http://localhost:9001/api/user/${userId}/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch user data");
  }
  const data = await response.json();
  return data;
}

const username = document.getElementById("username");
const adress = document.getElementById("adress");

document.addEventListener("DOMContentLoaded", async () => {
  const data = await getUserData();
  console.log(data);
  username.value = data.name;
  adress.textContent = data.location.city + ", " + data.location.road + ", " + data.location.number;
});

document.addEventListener("DOMContentLoaded", () => {
  const form = document.getElementById("profile-form");
  form?.addEventListener("submit", (event) => event.preventDefault());
});
