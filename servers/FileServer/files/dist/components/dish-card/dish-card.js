const cardContent = `
  <template>
  <link rel="stylesheet" href="/components/dish-card/dish-card.css">
    <link rel="stylesheet" href="/helpers/discount-visuals.css">
    <div class="card">

      <div class="col">
      <div class="title">
        <h2 class="name"></h2>
      </div>
        <div class="info">
          <div class="row">
            <div class="group">
              <span class="label">Cost</span>
              <p class="cost"></p>
            </div>
            <div class="group">
              <span class="label">Prep. Time</span>
              <p class="preparationTime"></p>
            </div>
            <div class="group">
              <span class="label">Category</span>
              <p class="category"></p>
            </div>
          </div>

          <div class="row">
            <div class="group">
              <span class="label">Description</span>
              <p class="description"></p>
            </div>
          </div>
        </div>

      </div>
      <div class="cart-buttons">
        <button class="remove-from-cart">-</button>
        <p class="quantity"></p>
        <button class="add-to-cart">+</button>
      </div>
    </div>
  </template>
  `;

class DishCard extends HTMLElement {
  static get observedAttributes() {
    return ["name", "description", "category", "preparationTime", "cost", "restaurantid"];
  }

  #quantity = 0;

  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    let templateContent = new DOMParser().parseFromString(cardContent, "text/html").querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));

    shadow.querySelector(".add-to-cart").addEventListener("click", () => this.#setQuantity(this.#quantity + 1));
    shadow.querySelector(".remove-from-cart").addEventListener("click", () => this.#setQuantity(this.#quantity - 1));
  }

  connectedCallback() {
    this.#quantity = Number(this.getAttribute("quantity")) || 0;
    this.shadowRoot.querySelector(".quantity").textContent = this.#quantity;
    for (const attr of DishCard.observedAttributes) {
      this.#render(attr, this.getAttribute(attr));
    }
  }

  #setQuantity(value) {
    const previousQuantity = this.#quantity;
    this.#quantity = Math.max(0, value);
    this.shadowRoot.querySelector(".quantity").textContent = this.#quantity;
    const accepted = this.dispatchEvent(new CustomEvent("quantity-change", {
      detail: { quantity: this.#quantity },
      bubbles: true,
      composed: true,
      cancelable: true,
    }));
    if (!accepted) {
      this.#quantity = previousQuantity;
      this.shadowRoot.querySelector(".quantity").textContent = this.#quantity;
    }
  }

  attributeChangedCallback(name, oldValue, newValue) {
    this.#render(name, newValue);
  }

  #render(attr, value) {
    if (attr === "restaurantid") {
      const cost = this.getAttribute("cost");
      const costEl = this.shadowRoot?.querySelector(".cost");
      if (costEl) {
        costEl.replaceChildren(window.discountVisual.createPriceDisplay(cost, value));
      }
      return;
    }

    const el = this.shadowRoot?.querySelector(`.${attr}`);
    if (!el) return;

    if (attr === "cost") {
      el.replaceChildren(
        window.discountVisual.createPriceDisplay(value, this.getAttribute("restaurantid")),
      );
      return;
    }

    el.textContent = value ?? "";
  }
}



customElements.define("dish-card", DishCard);
