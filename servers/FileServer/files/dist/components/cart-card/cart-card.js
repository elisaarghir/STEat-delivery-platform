const cartContent = `
  <template>
    <link rel="stylesheet" href="/components/cart-card/cart-card.css">
    <div class="cart">
      <h2>Cart</h2>
      <ul class="items"></ul>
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
    ul.replaceChildren();
    for (const { dish, quantity } of this.#items.values()) {
      const li = document.createElement("li");
      li.textContent = `${dish.name} x ${quantity}`;
      ul.appendChild(li);
    }
    this.shadowRoot.querySelector(".total").textContent = this.total + ' €';
    this.shadowRoot.querySelector(".time").textContent = this.time + ' min';
  }
  set(dish, quantity) {
    if (quantity > 0) this.#items.set(dish.name, { dish, quantity });
    else this.#items.delete(dish.name);
    this.#save();
    this.#render();
  }
  getQuantity(dish) {
    return this.#items.get(dish.name)?.quantity ?? 0;
  }
}
customElements.define("cart-card", CartCard);
