const cardContent = `
  <template>
  <link rel="stylesheet" href="/components/dish-card/dish-card.css">
    <div class="card">
      <div class="title">
        <h2 class="name"></h2>
      </div>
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
  </template>
  `;

class DishCard extends HTMLElement {
  static get observedAttributes() {
    return ["name", "description", "category", "preparationTime", "cost"];
  }
  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    let templateContent = new DOMParser().parseFromString(cardContent, "text/html").querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));
  }

  connectedCallback() {

    for (const attr of DishCard.observedAttributes) {
      this.#render(attr, this.getAttribute(attr));
    }
  }

  attributeChangedCallback(name, oldValue, newValue) {
    this.#render(name, newValue);
  }

  #render(attr, value) {
    const el = this.shadowRoot?.querySelector(`.${attr}`);
    if (el) el.textContent = value ?? "";
  }
}

customElements.define("dish-card", DishCard);
