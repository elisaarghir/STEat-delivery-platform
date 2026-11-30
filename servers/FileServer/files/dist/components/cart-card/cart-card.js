const cartContent = `
  <template>
    <link rel="stylesheet" href="/components/cart-card/cart-card.css">
    <link rel="stylesheet" href="/helpers/discount-visuals.css">
    <div class="cart">
      <h2>Cart</h2>
      <ul class="items"></ul>
      <p class="message" role="status" aria-live="polite"></p>
      <template id="item-template">
        <li>
          <button class="remove-btn" title="Remove all">✕</button>
          <span class="item-info"></span>
          <div class="item-actions">
            <button class="decrease-btn" title="Decrease">-</button>
            <button class="increase-btn" title="Increase">+</button>
          </div>
          <span class="item-price"></span>
        </li>
      </template>
      <p class="total"></p>
      <p class="time"></p>
      <button class="checkout">Checkout</button>
    </div>
  </template>
`;

class CartCard extends HTMLElement {
  #items = new Map();

  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    let templateContent = new DOMParser().parseFromString(cartContent, "text/html").querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));

  }

  connectedCallback() {
    this.#load();
    this.shadowRoot.querySelector(".checkout").addEventListener("click", () => {
      const items = Array.from(this.#items.values());
      const restaurantIds = new Set(items.map(({ dish }) => dish.restaurantId));
      const hasUnknownRestaurant = items.some(({ dish }) => dish.restaurantId == null);
      if (hasUnknownRestaurant || restaurantIds.size > 1) {
        this.shadowRoot.querySelector(".message").textContent =
          "Please rebuild your cart with dishes from a single restaurant before placing your order.";
        return;
      }
      window.location.href = "/pages/checkout/checkout.html";
    });
    this.#render();
  }

  get total() {
    let sum = 0;
    for (const { dish, quantity } of this.#items.values()) sum += dish.cost * quantity;
    return sum;
  }

  get time() {
    let time = 0;
    for (const { dish, quantity } of this.#items.values()) time += dish.preparationTime * quantity;
    return time;
  }

  #load() {
    try {
      const saved = JSON.parse(localStorage.getItem("cart") ?? "[]");
      this.#items = new Map(saved.map((i) => [i.dish.name, i]));
    } catch {
      this.#items = new Map();
    }
  }

  #save() {
    localStorage.setItem("cart", JSON.stringify(Array.from(this.#items.values())));
  }

  #render() {
    const ul = this.shadowRoot.querySelector(".items");
    const itemTemplate = this.shadowRoot.querySelector("#item-template");
    ul.replaceChildren();

    for (const { dish, quantity } of this.#items.values()) {
      const itemEl = itemTemplate.content.cloneNode(true);
      itemEl.querySelector(".item-info").textContent = `${dish.name} x ${quantity}`;
      const itemTotal = (dish.cost ?? 0) * quantity;
      itemEl.querySelector(".item-price").replaceChildren(
        window.discountVisual.createPriceDisplay(itemTotal, dish.restaurantId),
      );
      itemEl.querySelector(".decrease-btn").addEventListener("click", () => this.decrease(dish));
      itemEl.querySelector(".increase-btn").addEventListener("click", () => this.increase(dish));
      itemEl.querySelector(".remove-btn").addEventListener("click", () => this.remove(dish));
      ul.appendChild(itemEl);
    }
    const items = Array.from(this.#items.values());
    this.shadowRoot.querySelector(".total").replaceChildren(
      window.discountVisual.createTotalPriceDisplay(items),
    );
    this.shadowRoot.querySelector(".time").textContent = this.time + ' min';
  }

  increase(dish) {
    const quantity = this.getQuantity(dish);
    this.set(dish, quantity + 1);
  }

  decrease(dish) {
    const quantity = this.getQuantity(dish);
    this.set(dish, quantity - 1);
  }

  remove(dish) {
    this.set(dish, 0);
  }

  set(dish, quantity) {
    const otherRestaurantItem = quantity > 0 && Array.from(this.#items.values()).some(
      item => item.dish.restaurantId !== dish.restaurantId
    );
    if (otherRestaurantItem) {
      const restaurantName = this.#items.values().next().value.dish.restaurantName;
      this.shadowRoot.querySelector(".message").textContent = restaurantName
        ? `You can only order from one restaurant. Your cart currently contains items from ${restaurantName}.`
        : "You can only order from one restaurant. Empty your cart to switch restaurants.";
      return false;
    }

    this.shadowRoot.querySelector(".message").textContent = "";
    if (quantity > 0) this.#items.set(dish.name, { dish, quantity });
    else this.#items.delete(dish.name);
    this.#save();
    this.#render();
    this.dispatchEvent(new CustomEvent("cart-change", {
      detail: { dish, quantity: Math.max(0, quantity) },
      bubbles: true,
      composed: true,
    }));
    return true;
  }
  getItems() {
    return Array.from(this.#items.values());
  }

  getQuantity(dish) {
    return this.#items.get(dish.name)?.quantity ?? 0;
  }
}
customElements.define("cart-card", CartCard);
