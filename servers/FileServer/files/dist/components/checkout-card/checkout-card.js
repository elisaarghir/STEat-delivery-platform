import { getQuote } from '../../helpers/ps7-api.js?v=2';

const checkoutContent = `
  <template>
    <link rel="stylesheet" href="/components/checkout-card/checkout-card.css?v=5">
    <link rel="stylesheet" href="/helpers/action-button.css">
    <link rel="stylesheet" href="/helpers/discount-visuals.css">
    <div class="checkout-card">
      <h2>Checkout</h2>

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
        <p class="time" hidden></p>
      </div>


      <button class="confirm-btn" disabled>Confirm Order</button>
      <p class="message" role="status"></p>

      <div class="popup-overlay" id="order-popup" hidden>
        <div class="popup-content">
          <span class="popup-label">1. Delivery place</span>
          <div class="delivery-places"></div>
          <p class="step-hint place-hint">Choose a delivery place to see the times and the price.</p>

          <div class="time-step" hidden>
            <span class="popup-label">2. Delivery time</span>
            <p class="step-hint preparation-hint" hidden></p>
            <div class="delivery-times"></div>
          </div>

          <div class="summary-step" hidden>
            <span class="popup-label">3. Summary</span>
            <ul class="summary"></ul>
            <p class="step-hint time-hint">Choose a delivery time.</p>
            <button class="action-button validate-btn" disabled>Validate order</button>
            <button class="action-button pay-btn" hidden>Approve and pay</button>
          </div>

          <div class="payment-loading" hidden role="status" aria-live="polite">
            <span class="payment-spinner" aria-hidden="true"></span>
            <span class="loading-text">Loading...</span>
          </div>
          <p class="payment-message" role="alert"></p>
        </div>
      </div>
    </div>
  </template>
`;

async function getUserData(userId) {
  const response = await fetch(`${API_URL}/api/user/${userId}/get`);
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
  #selectedPlace = null;
  #price = null;
  #orderId = null;
  #validated = false;
  #busy = false;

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

    this.#el(".validate-btn").addEventListener("click", () => this.#validate());
    this.#el(".pay-btn").addEventListener("click", () => this.#pay());

    const popup = this.#el("#order-popup");
    popup?.addEventListener("click", (e) => {
      if (e.target === popup && !this.#busy) {
        popup.hidden = true;
      }
    });
  }

  #el(selector) {
    return this.shadowRoot.querySelector(selector);
  }

  #money(value) {
    return `${Number(value).toFixed(2)} €`;
  }

  #showMessage(text) {
    this.#el(".payment-message").textContent = text;
  }

  #setLoading(text) {
    this.#el(".payment-loading").hidden = !text;
    this.#el(".loading-text").textContent = text ?? "";
  }

  async #run(loadingText, action) {
    if (this.#busy) return;
    this.#busy = true;
    this.#showMessage("");
    this.#setLoading(loadingText);
    try {
      await action();
    } catch (error) {
      this.#showMessage(error.message);
    } finally {
      this.#setLoading(null);
      this.#busy = false;
    }
  }

  #resetSteps() {
    this.#selectedPlace = null;
    this.#selectedTime = null;
    this.#price = null;
    this.#validated = false;
    this.#el(".place-hint").hidden = false;
    this.#el(".time-step").hidden = true;
    this.#el(".summary-step").hidden = true;
    this.#el(".delivery-times").replaceChildren();
    this.#el(".validate-btn").hidden = false;
    this.#el(".validate-btn").disabled = true;
    this.#el(".pay-btn").hidden = true;
    this.#showPreparationEstimate();
    this.#showMessage("");
  }

  #renderPlaces(places) {
    const container = this.#el(".delivery-places");
    container.replaceChildren();
    places.forEach((place) => {
      const btn = document.createElement("button");
      btn.className = "time-btn place-btn";
      btn.textContent = place.road;
      btn.title = `${place.road}, ${place.city}`;
      btn.addEventListener("click", () => this.#choosePlace(place, btn));
      container.appendChild(btn);
    });
  }

  #choosePlace(place, button) {
    if (this.#validated) return;
    this.#run("Loading delivery times and price...", async () => {
      await this.postLocation(this.#orderId, place);
      const [{ times, readyAt }, price] = await Promise.all([
        this.getDeliveryTimes(this.#orderId),
        this.getDeliveryPrice(place)
      ]);
      this.#selectedPlace = place;
      this.#selectedTime = null;
      this.#price = price;
      this.#el(".delivery-places").querySelectorAll(".place-btn")
        .forEach((b) => b.classList.toggle("selected", b === button));
      this.#el(".place-hint").hidden = true;
      this.#showPreparationEstimate(readyAt);
      this.#renderTimes(times);
      this.#el(".time-step").hidden = false;
      this.#el(".summary-step").hidden = false;
      this.#renderSummary();
      if (times.length === 0) {
        this.#showMessage("No delivery time is available for this place today. Choose another place.");
      }
    });
  }

  #showPreparationEstimate(readyAt) {
    const text = readyAt ? `Ready around ${new Date(readyAt).toLocaleString("en-GB", {
      weekday: "short", hour: "2-digit", minute: "2-digit"
    })}` : "";
    for (const element of this.shadowRoot.querySelectorAll(".time, .preparation-hint")) {
      element.textContent = text;
      element.hidden = !text;
    }
  }

  #renderTimes(times) {
    const container = this.#el(".delivery-times");
    container.replaceChildren();
    times.forEach((time) => {
      const btn = document.createElement("button");
      btn.className = "time-btn";
      btn.textContent = time.slice(0, 5);
      btn.addEventListener("click", () => {
        if (this.#busy || this.#validated) return;
        container.querySelectorAll(".time-btn").forEach((b) => b.classList.remove("selected"));
        btn.classList.add("selected");
        this.#selectedTime = time;
        this.#showMessage("");
        this.#renderSummary();
      });
      container.appendChild(btn);
    });
  }

  #renderSummary() {
    const lines = [];
    for (const { dish, quantity } of this.#items.values()) {
      if (dish) lines.push([dish.name, `x ${quantity}`]);
    }
    lines.push(["Delivery place", this.#selectedPlace ? `${this.#selectedPlace.road}, ${this.#selectedPlace.city}` : "–"]);
    lines.push(["Delivery time", this.#selectedTime ? this.#selectedTime.slice(0, 5) : "–"]);
    if (this.#price) {
      lines.push(["Dishes", this.#money(this.#price.dishesTotal)]);
      lines.push(["Delivery", this.#money(this.#price.deliveryPrice)]);
      lines.push(["Total", this.#money(this.#price.total)]);
    }
    this.#el(".summary").replaceChildren(...lines.map(([label, value]) => {
      const li = document.createElement("li");
      if (label === "Total") li.className = "summary-total";
      const name = document.createElement("span");
      name.textContent = label;
      const amount = document.createElement("span");
      amount.textContent = value;
      li.append(name, amount);
      return li;
    }));
    const hasTime = Boolean(this.#selectedTime);
    this.#el(".time-hint").hidden = hasTime || this.#validated;
    this.#el(".validate-btn").disabled = !hasTime;
  }

  #validate() {
    if (!this.#selectedTime) {
      this.#showMessage("Choose a delivery time before validating the order.");
      return;
    }
    if (this.#validated) return;
    this.#run("Validating the order...", async () => {
      await this.postDeliveryTime(this.#orderId, this.#selectedTime);
      await this.postValidation(this.#orderId);
      this.#validated = true;
      this.shadowRoot.querySelectorAll(".place-btn, .time-btn").forEach((b) => { b.disabled = true; });
      this.#el(".validate-btn").hidden = true;
      const pay = this.#el(".pay-btn");
      pay.textContent = this.#price ? `Approve and pay ${this.#money(this.#price.total)}` : "Approve and pay";
      pay.hidden = false;
      this.#renderSummary();
    });
  }

  #pay() {
    if (!this.#validated) {
      this.#showMessage("Validate the order before paying.");
      return;
    }
    this.#run("Processing payment...", async () => {
      const paid = await this.postPayment(this.#orderId);
      this.#el("#order-popup").hidden = true;
      localStorage.removeItem("cart");
      window.location.href = paid?.deliveryId
        ? `/pages/tracking/?id=${encodeURIComponent(paid.deliveryId)}`
        : "/pages/orders/";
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

  async #loadUser() {
    const userId = localStorage.getItem("userId");
    if (!userId) throw new Error("Select a user in Profile before placing an order.");
    const savedUser = await getUserData(userId);

    if (savedUser) {
      this.#user = savedUser;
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
    if (totalEl) {
      totalEl.replaceChildren(window.discountVisual.createTotalPriceDisplay(Array.from(this.#items.values())));
    }
    this.#showPreparationEstimate();
  }

  async #createOrder(userId, restaurantId) {
    const response = await fetch(`${API_URL}/api/order/create`, {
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
    const response = await fetch(`${API_URL}/api/order/${orderId}/dish/add`, {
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
    const response = await fetch(`${API_URL}/api/payment/${orderId}/pay`, {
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
    const response = await fetch(`${API_URL}/api/order/${orderId}/validate`, {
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
    const response = await fetch(`${API_URL}/api/delivery/${orderId}/time`, {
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
    const response = await fetch(`${API_URL}/api/delivery/${orderId}/location`, {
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
    const response = await fetch(`${API_URL}/api/delivery/${orderId}/times`, {
      method: "GET",
      headers: {
        "Content-Type": "application/json"
      }
    });

    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return { times: body, readyAt: response.headers.get("X-Preparation-Ready-At") };
  }

  async getDeliveryLocations() {
    const response = await fetch(`${API_URL}/api/delivery/locations`);
    const body = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(body?.error ?? body?.message ?? `Request failed (${response.status})`);
    }
    return body;
  }

  async getDeliveryPrice(place) {
    const response = await fetch(`${API_URL}/api/catalog/get`);
    const restaurants = await response.json().catch(() => null);
    if (!response.ok) {
      throw new Error(restaurants?.error ?? `Request failed (${response.status})`);
    }
    const restaurant = restaurants.find((r) => r.id === this.#restaurant.id);
    if (!restaurant) throw new Error("The restaurant was not found.");
    const items = [...this.#items.values()]
      .filter(({ dish }) => dish)
      .map(({ dish, quantity }) => ({ name: dish.name, quantity }));
    const [quote, order] = await Promise.all([
      getQuote(restaurant.location, place, items),
      fetch(`${API_URL}/api/order/${this.#orderId}/get`).then((r) => r.ok ? r.json() : null)
    ]);
    const dishesTotal = order?.totalPrice ?? this.total;
    return {
      dishesTotal,
      deliveryPrice: quote.price,
      total: Math.round((dishesTotal + quote.price) * 100) / 100
    };
  }

  async #handleConfirmOrder() {
    const popup = this.#el("#order-popup");
    const confirmBtn = this.#el(".confirm-btn");
    const message = this.#el(".message");

    if (!this.#items.size || !this.#restaurant?.id) {
      message.textContent = "Add a dish from the menu before placing an order.";
      return;
    }

    confirmBtn.disabled = true;
    message.textContent = "Preparing your order…";
    try {
      const order = await this.#createOrder(this.#user.id, this.#restaurant.id);
      this.#orderId = order.id;

      for (const { dish, quantity } of this.#items.values()) {
        await this.#addDish(order.id, dish.name, quantity);
      }

      const places = await this.getDeliveryLocations();
      if (places.length === 0) throw new Error("No delivery place is available.");

      this.#resetSteps();
      this.#renderPlaces(places);
      popup.hidden = false;
      message.textContent = "";
    } catch (error) {
      message.textContent = error.message;
    } finally {
      confirmBtn.disabled = false;
    }
  }
}

customElements.define("checkout-card", CheckoutCard);
