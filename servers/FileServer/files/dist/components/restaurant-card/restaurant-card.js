const cardContent = `
  <template>
  <link rel="stylesheet" href="components/restaurant-card/restaurant-card.css">
    <div class="card">
      <div class="title">
        <span class="label">Restaurant</span>
        <h2 class="name"></h2>
      </div>
      <div class="row">
        <div class="group">
        <span class="label">Cuisine</span>
          <p class="type"></p>
        </div>
        <div class="group">
        <span class="label">Location</span>
          <p class="location"></p>
        </div>
      </div>
      <div class="row">
        <div class="group">
        <span class="label">Price Tier</span>
          <p class="priceRange"></p>
        </div>
        <div class="group">
        <span class="label">Est. time</span>
          <p class="timeRange"></p>
        </div>
      </div>
      <button class="menu" href="/pages/menu/menu.html">View Menu</button>
    </div>
  </template>
  `;

class RestaurantCard extends HTMLElement {
  static get observedAttributes() {
    return ["id", "name", "type", "location", "pricerange", "timerange", "dishes"];
  }
  constructor() {
    super();
    let templateContent = new DOMParser().parseFromString(cardContent, "text/html").querySelector("template").content;
    let shadowRoot = this.attachShadow({ mode: "open" });
    shadowRoot.appendChild(templateContent.cloneNode(true));
  }

  connectedCallback() {
    this.shadowRoot.querySelector(".menu").addEventListener("click", () => {
      let dishes = [];
      try {
        dishes = JSON.parse(this.getAttribute("dishes"));
      } catch (e) {
        console.error("Invalid dishes attribute", e);
      }

      const restaurant = {
        id: this.getAttribute("id"),
        name: this.getAttribute("name"),
        type: this.getAttribute("type"),
        location: this.getAttribute("location"),
        dishes,
      }
      console.log(dishes)
      localStorage.setItem("selectedRestaurant", JSON.stringify(restaurant));
      window.location.href = `/pages/menu/menu.html?restaurant=${encodeURIComponent(restaurant.id)}`;
    });

    for (const attr of RestaurantCard.observedAttributes) {
      this.#render(attr, this.getAttribute(attr));
    }
  }

  attributeChangedCallback(name, oldValue, newValue) {
    this.#render(name, newValue);
  }

  #render(attr, value) {
    const classes = { pricerange: "priceRange", timerange: "timeRange" };
    const el = this.shadowRoot?.querySelector(`.${classes[attr] ?? attr}`);
    if (el) el.textContent = value ?? "";
  }
}

customElements.define('restaurant-card', RestaurantCard);
