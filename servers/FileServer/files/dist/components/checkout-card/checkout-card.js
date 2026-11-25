const checkoutContent = `
  <template>
    <link rel="stylesheet" href="/components/checkout-card/checkout-card.css">
    <div class="checkout-card">
      <h2>Checkout</h2>

      <div class="section user-section">
        <span class="label">Customer & Delivery Details</span>
        <form class="user-form" id="user-form" onsubmit="return false;">
          <div class="form-row">
            <div class="form-group">
              <label for="prenom" class="field-label">Prénom</label>
              <input type="text" id="prenom" name="prenom" placeholder="Prénom" autocomplete="given-name" />
            </div>
            <div class="form-group">
              <label for="nom" class="field-label">Nom</label>
              <input type="text" id="nom" name="nom" placeholder="Nom" autocomplete="family-name" />
            </div>
          </div>
          <div class="form-group">
            <label for="telephone" class="field-label">Numéro de téléphone</label>
            <input type="tel" id="telephone" name="telephone" placeholder="Téléphone" autocomplete="tel" />
          </div>
          <div class="form-group">
            <label for="adresse" class="field-label">Adresse de livraison</label>
            <textarea id="adresse" name="adresse" rows="2" placeholder="Adresse complète" autocomplete="street-address"></textarea>
          </div>
        </form>
      </div>

      <div class="section order-section">
        <span class="label">Order Items</span>
        <ul class="items"></ul>
        <template id="item-template">
          <li class="item-row">
            <div class="item-main">
              <span class="item-name"></span>
              <span class="item-qty"></span>
            </div>
            <span class="item-price"></span>
          </li>
        </template>
      </div>

      <div class="summary-row">
        <p class="total"></p>
        <p class="time"></p>
      </div>

      <p class="message" role="status" aria-live="polite"></p>
      <button class="confirm-btn">Confirm Order</button>
    </div>
  </template>
`;

class CheckoutCard extends HTMLElement {
  #items = new Map();
  #defaultUser = {
    prenom: "Jean",
    nom: "Dupont",
    telephone: "06 12 34 56 78",
    adresse: "930 Route des Colles, Bâtiment Forum, 06410 Biot"
  };

  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    const templateContent = new DOMParser()
      .parseFromString(checkoutContent, "text/html")
      .querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));
  }

  connectedCallback() {
    this.#loadUser();
    this.#loadItems();
    this.#renderDishes();

    window.addEventListener("cart-change", () => {
      this.#loadItems();
      this.#renderDishes();
    });

    window.addEventListener("storage", (e) => {
      if (e.key === "cart") {
        this.#loadItems();
        this.#renderDishes();
      }
    });

    const confirmBtn = this.shadowRoot.querySelector(".confirm-btn");
    confirmBtn?.addEventListener("click", () => this.#handleConfirmOrder());
  }

  get total() {
    let sum = 0;
    for (const { dish, quantity } of this.#items.values()) {
      if (dish && dish.cost != null) {
        sum += dish.cost * quantity;
      }
    }
    return sum;
  }

  get time() {
    let time = 0;
    for (const { dish, quantity } of this.#items.values()) {
      if (dish && dish.preparationTime != null) {
        time += dish.preparationTime * quantity;
      }
    }
    return time;
  }

  getUserData() {
    return {
      prenom: this.shadowRoot.querySelector("#prenom")?.value.trim() ?? "",
      nom: this.shadowRoot.querySelector("#nom")?.value.trim() ?? "",
      telephone: this.shadowRoot.querySelector("#telephone")?.value.trim() ?? "",
      adresse: this.shadowRoot.querySelector("#adresse")?.value.trim() ?? ""
    };
  }

  getOrderItems() {
    return Array.from(this.#items.values());
  }

  #loadUser() {
    let savedUser = null;
    try {
      savedUser = JSON.parse(localStorage.getItem("profile") ?? "null");
    } catch {
      savedUser = null;
    }

    const user = { ...this.#defaultUser, ...savedUser };
    const prenomInput = this.shadowRoot.querySelector("#prenom");
    const nomInput = this.shadowRoot.querySelector("#nom");
    const telInput = this.shadowRoot.querySelector("#telephone");
    const adresseInput = this.shadowRoot.querySelector("#adresse");

    if (prenomInput) prenomInput.value = user.prenom;
    if (nomInput) nomInput.value = user.nom;
    if (telInput) telInput.value = user.telephone;
    if (adresseInput) adresseInput.value = user.adresse;
  }

  #loadItems() {
    try {
      const saved = JSON.parse(localStorage.getItem("cart") ?? "[]");
      if (Array.isArray(saved)) {
        this.#items = new Map(saved.map((i) => [i.dish.name, i]));
      } else {
        this.#items = new Map();
      }
    } catch {
      this.#items = new Map();
    }
  }

  #renderDishes() {
    const ul = this.shadowRoot.querySelector(".items");
    const itemTemplate = this.shadowRoot.querySelector("#item-template");
    if (!ul || !itemTemplate) return;

    ul.replaceChildren();

    for (const { dish, quantity } of this.#items.values()) {
      if (!dish) continue;
      const itemEl = itemTemplate.content.cloneNode(true);
      itemEl.querySelector(".item-name").textContent = dish.name ?? "Dish";
      itemEl.querySelector(".item-qty").textContent = `x ${quantity}`;
      const itemTotalCost = ((dish.cost ?? 0) * quantity);
      itemEl.querySelector(".item-price").textContent = `${itemTotalCost} €`;
      ul.appendChild(itemEl);
    }

    const totalEl = this.shadowRoot.querySelector(".total");
    const timeEl = this.shadowRoot.querySelector(".time");
    if (totalEl) totalEl.textContent = `${this.total} €`;
    if (timeEl) timeEl.textContent = `${this.time} min`;
  }

  #handleConfirmOrder() {
    const messageEl = this.shadowRoot.querySelector(".message");
    const user = this.getUserData();

    if (!user.prenom || !user.nom || !user.telephone || !user.adresse) {
      if (messageEl) {
        messageEl.className = "message error";
        messageEl.textContent = "Please fill in all customer and delivery details.";
      }
      return;
    }

    if (this.#items.size === 0) {
      if (messageEl) {
        messageEl.className = "message error";
        messageEl.textContent = "Your cart is empty. Add dishes before confirming.";
      }
      return;
    }

    if (messageEl) {
      messageEl.className = "message success";
      messageEl.textContent = `Order confirmed for ${user.prenom} ${user.nom}! Delivery to: ${user.adresse}.`;
    }

    this.dispatchEvent(new CustomEvent("order-confirmed", {
      detail: {
        user,
        items: this.getOrderItems(),
        total: this.total,
        time: this.time
      },
      bubbles: true,
      composed: true
    }));
  }
}

customElements.define("checkout-card", CheckoutCard);
