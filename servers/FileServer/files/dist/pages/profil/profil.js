const loginView = document.getElementById("login-view");
const profileView = document.getElementById("profile-view");

async function getAllUser() {
  const response = await fetch(`${API_URL}/api/user/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}

async function getUser(id) {
  const response = await fetch(`${API_URL}/api/user/${id}/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch restaurants");
  }

  const data = await response.json();
  return data;
}

function showLogin() {
  loginView.style.display = "block";
  profileView.style.display = "none";
}

function showProfile() {
  loginView.style.display = "none";
  profileView.style.display = "block";
}

async function getUserData() {
  const userId = localStorage.getItem("userId");
  const response = await fetch(`${API_URL}/api/user/${userId}/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch user data");
  }
  return await response.json();
}

document.addEventListener("DOMContentLoaded", async () => {
  const userId = localStorage.getItem("userId");

  if (!userId) {
    showLogin();
  } else {
    showProfile();
    try {
      const data = await getUserData();
      document.getElementById("username").value = data.name;
      document.getElementById("adress").textContent =
        data.location.city + ", " + data.location.road + ", " + data.location.number;
    } catch (e) {
      console.error("Error loading user data:", e);
    }
  }


  const loginForm = document.getElementById("login-form");
  loginForm?.addEventListener("submit", async (event) => {
    event.preventDefault();
    const loginUsername = document.getElementById("login-username").value.trim();
    if (loginUsername) {
      const users = await getAllUser();
      console.log(users, loginUsername);
      const user = users.find((user) => user.name === loginUsername);
      console.log(user);
      if (user) {
        localStorage.setItem("userId", user.id);
        location.reload();
      }
    }
  });

  const profileForm = document.getElementById("profile-form");
  profileForm?.addEventListener("submit", (event) => event.preventDefault());

  const btnLogout = document.getElementById("btn-logout");
  btnLogout?.addEventListener("click", () => {
    localStorage.clear();
    location.reload();
  });
});
