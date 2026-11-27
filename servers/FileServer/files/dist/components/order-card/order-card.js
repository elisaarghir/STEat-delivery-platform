const template = document.createElement('template');
template.innerHTML = `
    <link rel="stylesheet" href="/components/order-card/order-card.css">
    <article class="card">
        <div>
            <h3 class="number"></h3>
            <p class="restaurant"></p>
        </div>
        <div>
            <span class="label">Status</span>
            <p class="status"></p>
        </div>
        <div>
            <span class="label">Scheduled time</span>
            <p class="time"></p>
        </div>
        <a class="tracking">Track order</a>
    </article>
`;

class OrderCard extends HTMLElement {
  static get observedAttributes() {
    return ['order-id', 'restaurant', 'status', 'time'];
  }

  constructor() {
    super();
    this.attachShadow({ mode: 'open' }).append(template.content.cloneNode(true));
  }

  connectedCallback() {
    this.render();
  }

  attributeChangedCallback() {
    this.render();
  }

  render() {
    const id = this.getAttribute('order-id') ?? '';
    this.shadowRoot.querySelector('.number').textContent = `Order #${id}`;
    for (const field of ['restaurant', 'status', 'time']) {
      this.shadowRoot.querySelector(`.${field}`).textContent = this.getAttribute(field) ?? '';
    }
    const link = this.shadowRoot.querySelector('.tracking');
    link.href = `/pages/tracking/?id=${encodeURIComponent(id)}`;
    link.setAttribute('aria-label', `Track order #${id}`);
  }
}

customElements.define('order-card', OrderCard);
