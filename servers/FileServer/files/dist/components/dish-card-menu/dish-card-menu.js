const cardContent = `
  <template>
    <link rel="stylesheet" href="/components/dish-card-menu/dish-card-menu.css">
    <link rel="stylesheet" href="/helpers/discount-visuals.css">
    <div class="card">
      <div class="title">
        <h2 class="name"></h2>
      </div>

      <div class="row">
        <div class="group">
          <span class="label">Cost</span>
          <div class="box cost"></div>
        </div>
        <div class="group">
          <span class="label">Prep. Time</span>
          <div class="box prep-time"></div>
        </div>
        <div class="group">
          <span class="label">Category</span>
          <div class="box category"></div>
        </div>
      </div>

      <div class="description-section">
        <span class="label">Description</span>
        <div class="description-box description"></div>
      </div>

      <hr class="divider">

      <div class="action-section">
        <button class="add-to-cart-btn" type="button">
          + ADD TO CART (<span class="unit-cost"></span>)
        </button>

        <div class="cart-controls hidden">
          <div class="qty-selector">
            <button class="btn-qty btn-minus" type="button">-</button>
            <div class="qty-display">0</div>
            <button class="btn-qty btn-plus" type="button">+</button>
          </div>
          <button class="btn-in-cart" type="button">
            IN CART (<span class="total-cost"></span>)
          </button>
        </div>
      </div>
    </div>
  </template>
`;

class DishCardMenu extends HTMLElement {
  static get observedAttributes() {
    return [
      "name",
      "description",
      "category",
      "preparationtime",
      "preparationTime",
      "cost",
      "quantity",
      "restaurantid",
    ];
  }

  #quantity = 0;
  #parsedCost = 0;

  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    const templateContent = new DOMParser()
      .parseFromString(cardContent, "text/html")
      .querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));

    shadow.querySelector(".add-to-cart-btn").addEventListener("click", () => {
      this.#setQuantity(1);
    });

    shadow.querySelector(".btn-plus").addEventListener("click", () => {
      this.#setQuantity(this.#quantity + 1);
    });

    shadow.querySelector(".btn-in-cart").addEventListener("click", () => {
      this.#setQuantity(this.#quantity + 1);
    });

    shadow.querySelector(".btn-minus").addEventListener("click", () => {
      this.#setQuantity(this.#quantity - 1);
    });
  }

  connectedCallback() {
    this.#quantity = Number(this.getAttribute("quantity")) || 0;
    this.#updateAll();
  }

  attributeChangedCallback(name, oldValue, newValue) {
    if (oldValue === newValue) return;
    if (name === "quantity") {
      this.#quantity = Math.max(0, Number(newValue) || 0);
    }
    this.#updateAll();
  }

  #setQuantity(value) {
    const previousQuantity = this.#quantity;
    this.#quantity = Math.max(0, value);
    this.#updateQuantityUI();

    const accepted = this.dispatchEvent(
      new CustomEvent("quantity-change", {
        detail: { quantity: this.#quantity },
        bubbles: true,
        composed: true,
        cancelable: true,
      })
    );

    if (!accepted) {
      this.#quantity = previousQuantity;
      this.#updateQuantityUI();
    }
  }


  #parseCostNumber(rawCost) {
    if (typeof rawCost === "number") return rawCost;
    if (!rawCost) return 0;
    const match = rawCost.toString().replace(",", ".").match(/[0-9]+(\.[0-9]+)?/);
    return match ? parseFloat(match[0]) : 0;
  }

  #updateAll() {
    if (!this.shadowRoot) return;

    const name = this.getAttribute("name") || "";
    const description = this.getAttribute("description") || "";
    const category = this.getAttribute("category") || "";
    const prepTime = this.getAttribute("preparationTime") || this.getAttribute("preparationtime") || "";
    const rawCost = this.getAttribute("cost") || "";

    this.#parsedCost = this.#parseCostNumber(rawCost);

    const nameEl = this.shadowRoot.querySelector(".name");
    if (nameEl) {
      nameEl.textContent = name;
    }

    const costBox = this.shadowRoot.querySelector(".box.cost");
    if (costBox) {
      costBox.replaceChildren(
        window.discountVisual.createPriceDisplay(this.#parsedCost, this.getAttribute("restaurantid")),
      );
    }

    const prepBox = this.shadowRoot.querySelector(".box.prep-time");
    if (prepBox) {
      const formattedPrep = prepTime.toUpperCase().includes("MIN")
        ? prepTime.toUpperCase()
        : `${prepTime} MIN`.trim();
      prepBox.textContent = formattedPrep;
    }

    const catBox = this.shadowRoot.querySelector(".box.category");
    if (catBox) {
      catBox.textContent = category.toUpperCase();
    }

    // Update Description
    const descBox = this.shadowRoot.querySelector(".description-box.description");
    if (descBox) {
      descBox.textContent = description.toUpperCase();
    }

    this.#updateQuantityUI();
  }

  #updateQuantityUI() {
    if (!this.shadowRoot) return;

    const addBtn = this.shadowRoot.querySelector(".add-to-cart-btn");
    const cartControls = this.shadowRoot.querySelector(".cart-controls");
    const qtyDisplay = this.shadowRoot.querySelector(".qty-display");
    const unitCostSpan = this.shadowRoot.querySelector(".unit-cost");
    const totalCostSpan = this.shadowRoot.querySelector(".total-cost");

    const totalAmount = this.#parsedCost * this.#quantity;

    if (unitCostSpan) {
      unitCostSpan.replaceChildren(
        window.discountVisual.createPriceDisplay(this.#parsedCost, this.getAttribute("restaurantid")),
      );
    }
    if (totalCostSpan) {
      totalCostSpan.replaceChildren(
        window.discountVisual.createPriceDisplay(totalAmount, this.getAttribute("restaurantid")),
      );
    }
    if (qtyDisplay) qtyDisplay.textContent = this.#quantity;

    if (this.#quantity > 0) {
      addBtn?.classList.add("hidden");
      cartControls?.classList.remove("hidden");
    } else {
      addBtn?.classList.remove("hidden");
      cartControls?.classList.add("hidden");
    }
  }
}

if (!customElements.get("dish-card-menu")) {
  customElements.define("dish-card-menu", DishCardMenu);
}
if (!customElements.get("dish-card")) {
  customElements.define("dish-card", class extends DishCardMenu { });
}
