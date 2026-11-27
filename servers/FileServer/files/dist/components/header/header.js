const htmlContent = `
  <template>
  <link rel="stylesheet" href="/components/header/header.css">
  <nav>
    <div class="header">
    <h1>SophiaTech Eats</h1>
    <div class="links">
      <a href="/">Discover</a>
      <a href="/pages/checkout/checkout.html">Cart</a>
      <a href="/pages/orders/">Commands</a>
      <a href="/pages/profil/">Profile</a>
    </div>
    </div>
  </nav>
  </template>
`

class Header extends HTMLElement {
  constructor() {
    super()
    let templateContent = new DOMParser().parseFromString(htmlContent, "text/html").querySelector("template").content;
    let shadowRoot = this.attachShadow({ mode: "open" });
    shadowRoot.appendChild(templateContent.cloneNode(true))
  }
}
customElements.define("site-header", Header)
