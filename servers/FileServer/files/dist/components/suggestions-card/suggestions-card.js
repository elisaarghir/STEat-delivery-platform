const suggestionsContent = `
  <template>
    <link rel="stylesheet" href="/components/suggestions-card/suggestions-card.css">
    <div class="suggestions">
      <h2>Suggestions</h2>
      <ul class="items"></ul>
      <template id="item-template">
        <li>
          <span class="item-info">
            <span class="item-name"></span>
            <span class="item-detail"></span>
          </span>
          <button class="add-btn" title="Ajouter au panier">+</button>
        </li>
      </template>
    </div>
  </template>
`;

// Bloc de suggestions : affiche une liste de plats et émet "suggestion-add" quand on clique sur "+".
// Il reste masqué tant qu'il n'a rien à proposer (panier vide, erreur, service indisponible).
class SuggestionsCard extends HTMLElement {
  constructor() {
    super();
    const shadow = this.attachShadow({ mode: "open" });
    let templateContent = new DOMParser().parseFromString(suggestionsContent, "text/html").querySelector("template").content;
    shadow.appendChild(templateContent.cloneNode(true));
    this.hidden = true;
  }

  set dishes(dishes) {
    const ul = this.shadowRoot.querySelector(".items");
    const itemTemplate = this.shadowRoot.querySelector("#item-template");
    ul.replaceChildren();
    for (const dish of dishes) {
      const itemEl = itemTemplate.content.cloneNode(true);
      itemEl.querySelector(".item-name").textContent = dish.name;
      itemEl.querySelector(".item-detail").textContent = `${dish.cost} € · ${dish.category}`;
      itemEl.querySelector(".add-btn").addEventListener("click", () => {
        this.dispatchEvent(new CustomEvent("suggestion-add", {
          detail: { dish },
          bubbles: true,
          composed: true,
        }));
      });
      ul.appendChild(itemEl);
    }
    this.hidden = dishes.length === 0;
  }
}
customElements.define("suggestions-card", SuggestionsCard);
