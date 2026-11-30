const checkoutContent = `
  <template>
    <link rel="stylesheet" href="/components/checkout-card/checkout-card.css?v=2">
    <link rel="stylesheet" href="/helpers/discount-visuals.css">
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


      <button class="confirm-btn" disabled>Confirm Order</button>
      <p class="message" role="status"></p>

      <div class="popup-overlay" id="order-popup" hidden>
        <div class="popup-content">
          <span class="popup-label">Choose delivery time</span>
          <div class="delivery-times"></div>
          <button class="popup-btn" hidden>Confirm the payment</button>
          <div class="payment-loading" hidden role="status" aria-live="polite">
            <span class="payment-spinner" aria-hidden="true"></span>
            <span>Processing payment...</span>
          </div>
          <p class="payment-message" role="status"></p>
        </div>
      </div>
    </div>
  </template>
`;

async function getUserData(userId) {
  const response = await fetch(`/api/user/${userId}/get`);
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
  #selectedTime = null;
  #orderId = null;
  #validated = false;
  #isPaymentPending = false;

  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    const templateContent = new DOMParser()
      .parseFromString(checkoutContent, "text/html")
      .querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));
  }

  async connectedCallback() {
    const confirmBtn = this.shadowRoot.querySelector(".confirm-btn");
    const message = this.shadowRoot.querySelector(".message");
    try {
      await this.#loadUser();
    } catch (error) {
      message.textContent = error.message;
      return;
    }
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

    confirmBtn.disabled = false;
    confirmBtn.addEventListener("click", () => this.#handleConfirmOrder());

    const popup = this.shadowRoot.querySelector("#order-popup");
    const popupBtn = this.shadowRoot.querySelector(".popup-btn");
    const paymentLoading = this.shadowRoot.querySelector(".payment-loading");
    popupBtn?.addEventListener("click", async () => {
      if (!this.#orderId || !this.#selectedTime || this.#isPaymentPending) return;
      const message = this.shadowRoot.querySelector(".payment-message");
      this.#isPaymentPending = true;
      popupBtn.hidden = true;
      paymentLoading.hidden = false;
      message.textContent = "";
      try {
        if (!this.#validated) {
          await this.postDeliveryTime(this.#orderId, this.#selectedTime);
          await this.postValidation(this.#orderId);
          this.#validated = true;
          this.shadowRoot.querySelectorAll(".time-btn").forEach(button => { button.disabled = true; });
        }
        const paid = await this.postPayment(this.#orderId);
        popup.hidden = true;
        localStorage.removeItem("cart");
        window.location.href = paid?.deliveryId
          ? `/pages/tracking/?id=${encodeURIComponent(paid.deliveryId)}`
          : "/pages/orders/";
      } catch (error) {
        message.textContent = error.message;
        popupBtn.hidden = false;
      } finally {
        paymentLoading.hidden = true;
        this.#isPaymentPending = false;
      }
    });
    popup?.addEventListener("click", (e) => {
      if (e.target === popup && !this.#isPaymentPending) {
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

  async #loadUser() {
    const userId = localStorage.getItem("userId");
    if (!userId) throw new Error("Select a user in Profile before placing an order.");
    const savedUser = await getUserData(userId);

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
      itemEl.querySelector(".item-price").replaceChildren(
        window.discountVisual.createPriceDisplay(itemTotalCost, dish.restaurantId),
      );
      ul.appendChild(itemEl);
    }

    const totalEl = this.shadowRoot.querySelector(".total");
    const timeEl = this.shadowRoot.querySelector(".time");
    if (totalEl) {
      totalEl.replaceChildren(window.discountVisual.createTotalPriceDisplay(Array.from(this.#items.values())));
    }
    if (timeEl) timeEl.textContent = `${this.time} min`;
  }

  async #createOrder(userId, restaurantId) {
    const response = await fetch("/api/order/create", {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      },
      body: JSON.stringify({ userId, restaurantId })
    });

    const body = await response.json().catch(() => null);

    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }

    return body;
  }

  async #addDish(orderId, name, quantity) {
    const response = await fetch(`/api/order/${orderId}/dish/add`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      },
      body: JSON.stringify({ dishName: name, amount: quantity })
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async postPayment(orderId) {
    const response = await fetch(`/api/payment/${orderId}/pay`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      }
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async postValidation(orderId) {
    const response = await fetch(`/api/order/${orderId}/validate`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      }
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async postDeliveryTime(orderId, time) {
    const response = await fetch(`/api/delivery/${orderId}/time`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      },
      body: JSON.stringify({ time })
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async postLocation(orderId, location) {
    const response = await fetch(`/api/delivery/${orderId}/location`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json"
      },
      body: JSON.stringify(location)
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async getDeliveryTimes(orderId) {
    const response = await fetch(`/api/delivery/${orderId}/times`, {
      method: "GET",
      headers: {
        "Content-Type": "application/json"
      }
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async #handleConfirmOrder() {
    const popup = this.shadowRoot.querySelector("#order-popup");
    const popupBtn = this.shadowRoot.querySelector(".popup-btn");
    const paymentLoading = this.shadowRoot.querySelector(".payment-loading");
    const timesContainer = this.shadowRoot.querySelector(".delivery-times");
    const confirmBtn = this.shadowRoot.querySelector(".confirm-btn");
    const message = this.shadowRoot.querySelector(".message");

    if (!this.#items.size || !this.#restaurant?.id) {
      message.textContent = "Add a dish from the menu before placing an order.";
      return;
    }

    confirmBtn.disabled = true;
    message.textContent = "Loading delivery times…";
    try {
      const order = await this.#createOrder(this.#user.id, this.#restaurant.id);
      this.#orderId = order.id;
      this.#validated = false;

      for (const { dish, quantity } of this.#items.values()) {
        await this.#addDish(order.id, dish.name, quantity);
      }

      await this.postLocation(order.id, this.#user.location);

      const times = await this.getDeliveryTimes(order.id);
      if (times.length === 0) throw new Error("No delivery times are available for this order.");

      timesContainer.replaceChildren();
      popupBtn.setAttribute("hidden", "");
      this.shadowRoot.querySelector(".payment-message").textContent = "";
      paymentLoading?.setAttribute("hidden", "");
      this.#isPaymentPending = false;
      this.#selectedTime = null;

      times.forEach((time) => {
        const btn = document.createElement("button");
        btn.className = "time-btn";
        btn.textContent = time.slice(0, 5);
        btn.addEventListener("click", () => {
          if (this.#isPaymentPending) return;
          timesContainer.querySelectorAll(".time-btn").forEach((b) => b.classList.remove("selected"));
          btn.classList.add("selected");
          this.#selectedTime = time;
          popupBtn.removeAttribute("hidden");
        });
        timesContainer.appendChild(btn);
      });

      popup?.removeAttribute("hidden");
      message.textContent = "";
    } catch (error) {
      message.textContent = error.message;
    } finally {
      confirmBtn.disabled = false;
    }
  }
}

customElements.define("checkout-card", CheckoutCard);
