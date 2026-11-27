const checkoutContent = `
  <template>
    <link rel="stylesheet" href="/components/checkout-card/checkout-card.css">
    <div class="checkout-card">
      <h2>Checkout</h2>

      <div class="section user-section">
        <span class="label">Customer & Delivery Details</span>
        <form class="user-form" id="user-form" onsubmit="return false;">


          <div class="form-group">
            <label for="adress" class="field-label">Shipping address</label>
            <textarea id="adress" name="adress" rows="2" placeholder="Complete address" autocomplete="street-address"></textarea>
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

      <div class="popup-overlay" id="order-popup" hidden>
        <div class="popup-content">
          <button class="popup-btn">Comfirm the payment</button>
        </div>
      </div>
    </div>
  </template>
`;

async function getUserData(userId) {
  const response = await fetch(`http://localhost:9001/api/user/${userId}/get`);
  if (!response.ok) {
    throw new Error("Failed to fetch user data");
  }
  const data = await response.json();
  return data;
}

class CheckoutCard extends HTMLElement {
  #items = new Map();
  #restaurant = null;
  #user = null;

  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    const templateContent = new DOMParser()
      .parseFromString(checkoutContent, "text/html")
      .querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));
  }

  async connectedCallback() {
    await this.#loadUser();
    this.#loadRestaurant();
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

    const popup = this.shadowRoot.querySelector("#order-popup");
    const popupBtn = this.shadowRoot.querySelector(".popup-btn");
    popupBtn?.addEventListener("click", () => {
      popup?.setAttribute("hidden", "");
      window.location.href = "/pages/orders/index.html";
    });
    popup?.addEventListener("click", (e) => {
      if (e.target === popup) {
        popup.setAttribute("hidden", "");
      }

    });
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

  getOrderItems() {
    return Array.from(this.#items.values());
  }

  async #loadUser() {
    const savedUser = await getUserData(localStorage.getItem("userId"));

    if (savedUser) {
      this.#user = savedUser;
      const adressInput = this.shadowRoot.querySelector("#adress");
      if (adressInput) adressInput.value = savedUser.location.city + ", " + savedUser.location.road + ", " + savedUser.location.number;
    }
  }

  #loadRestaurant() {
    this.#restaurant = JSON.parse(localStorage.getItem("selectedRestaurant"));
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

  async #createOrder(userId, restaurantId) {
    const response = await fetch("http://localhost:9001/api/order/create", {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      },
      body: JSON.stringify({ userId, restaurantId })
    });

    const body = await response.json().catch(() => null);

    if (!response.ok) {
      throw new Error(body?.message ?? `Request failed (${response.status})`);
    }

    return body;
  }

  #handleConfirmOrder() {
    const messageEl = this.shadowRoot.querySelector(".message");
    const popup = this.shadowRoot.querySelector("#order-popup");

    if (this.#items.size === 0) {
      if (messageEl) {
        messageEl.className = "message error";
        messageEl.textContent = "Your cart is empty. Add dishes before confirming.";
      }
      return;
    }

    if (messageEl) {
      this.#createOrder(this.#user.id, this.#restaurant.id)
        .then(() => {
          messageEl.className = "message success";
          messageEl.textContent = `Order confirmed! Delivery to: ${this.#user.location.city + ", " + this.#user.location.road + ", " + this.#user.location.number}.`;
          popup?.removeAttribute("hidden");
        })
        .catch(() => {
          messageEl.className = "message error";
          messageEl.textContent = "Failed to confirm order. Please try again.";
        });
    }

    this.dispatchEvent(new CustomEvent("order-confirmed", {
      detail: {
        user: this.#user,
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
