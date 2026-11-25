document.addEventListener("DOMContentLoaded", () => {
  const form = document.getElementById("profile-form");
  const profileName = document.querySelector(".profile-name");
  const prenomInput = document.getElementById("prenom");
  const nomInput = document.getElementById("nom");

  if (form) {
    form.addEventListener("submit", (e) => {
      e.preventDefault();

      const prenom = prenomInput?.value.trim() || "";
      const nom = nomInput?.value.trim() || "";
      if (profileName && (prenom || nom)) {
        profileName.textContent = `${prenom} ${nom}`.trim();
      }
    });
  }
});
