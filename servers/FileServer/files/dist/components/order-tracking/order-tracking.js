import { statusLabels } from '../../helpers/orders-api.js';

const template = document.createElement('template');
template.innerHTML = `
    <link rel="stylesheet" href="/components/order-card/order-card.css">
    <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/leaflet@1.9.4/dist/leaflet.css">
    <link rel="stylesheet" href="/components/order-tracking/order-tracking.css">
    <section class="card summary">
        <span class="label">Restaurant</span>
        <h2 class="restaurant"></h2>
        <ul class="items"></ul>
    </section>
    <section class="card">
        <h2 class="section-title">Statut et étapes</h2>
        <p class="stage-status"></p>
        <div class="timeline">
            <div class="segments"><span class="preparation"></span><span class="travel"></span></div>
            <div class="bar" role="progressbar" aria-label="Avancement estimé de la commande" aria-valuemin="0" aria-valuemax="100">
                <span class="fill"></span><span class="divider"></span>
                <span class="dot start"></span><span class="dot end"></span>
                <span class="dot failure" hidden></span>
            </div>
            <div class="endpoints"><span class="sent"></span><span class="arrival"></span></div>
        </div>
        <p class="duration"></p>
    </section>
    <section class="card">
        <h2 class="section-title">Livraison</h2>
        <div class="delivery">
            <div><span class="label">Arrivée estimée</span><p class="time"></p></div>
            <div><span class="label">Temps restant avant réception</span><p class="remaining"></p></div>
            <div><span class="label">Adresse</span><p class="address"></p></div>
        </div>
    </section>
    <section class="card map-placeholder">
        <div id="delivery-map" role="region" aria-label="Carte du restaurant, du client et du livreur">Chargement de la carte…</div>
    </section>
`;

class OrderTracking extends HTMLElement {
    constructor() {
        super();
        this.attachShadow({ mode: 'open' }).append(template.content.cloneNode(true));
    }

    set order(order) {
        const root = this.shadowRoot;
        const { deliveryInfos, deliveryStatus } = order;
        root.querySelector('.restaurant').textContent = order.restaurant.name;
        const items = root.querySelector('.items');
        items.replaceChildren();
        for (const item of order.kart) {
            const row = document.createElement('li');
            row.textContent = `${item.amount} × ${item.dish.name}`;
            items.append(row);
        }
        this.renderTimeline(order);
        const { number, road, city } = deliveryInfos.location;
        root.querySelector('.address').textContent = `${number} ${road}, ${city}`;
        this.renderMap(order);
    }

    async renderMap({ restaurant, mockPositions, mockRoute }) {
        const container = this.shadowRoot.querySelector('#delivery-map');
        try {
            const L = await import('https://cdn.jsdelivr.net/npm/leaflet@1.9.4/dist/leaflet-src.esm.js');
            if (!this.isConnected) return;
            this.mapObserver?.disconnect();
            this.map?.remove();
            container.textContent = '';
            this.map = L.map(container, { scrollWheelZoom: false }).setView(mockPositions.client, 14);
            L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
                maxZoom: 19,
                attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
            }).addTo(this.map);
            L.polyline(mockRoute, { color: '#8a2be2', weight: 5 }).addTo(this.map);
            for (const [key, label, color] of [
                ['restaurant', `Restaurant · ${restaurant.name}`, '#FF69B4'],
                ['client', 'Client', '#ADD8E6'],
                ['courier', 'Livreur', '#FFD60A']
            ]) {
                const text = document.createElement('span');
                text.textContent = label;
                L.circleMarker(mockPositions[key], { radius: 10, color: 'black', weight: 3, fillColor: color, fillOpacity: 1 })
                    .addTo(this.map).bindTooltip(text, { permanent: true, direction: 'top', offset: [0, -10] });
            }
            this.mapObserver = new ResizeObserver(() => {
                if (!container.clientWidth || !container.clientHeight) return;
                this.map.invalidateSize();
                this.map.fitBounds(mockRoute, { padding: [60, 60], maxZoom: 15 });
            });
            this.mapObserver.observe(container);
        } catch {
            this.mapObserver?.disconnect();
            this.map?.remove();
            container.textContent = 'Carte indisponible. Vérifiez votre connexion et rechargez la page.';
        }
    }

    disconnectedCallback() {
        this.mapObserver?.disconnect();
        this.map?.remove();
        this.map = null;
    }

    renderTimeline({ deliveryStatus: status, mockTiming: timing }) {
        const root = this.shadowRoot;
        // Les estimations sont mockées séparément des données COO.
        const { startedAt, preparationMinutes: prep, deliveryMinutes: travel, elapsedMinutes: elapsed } = timing;
        const total = prep + travel;
        const failed = status === 'FAILED';
        const finished = status === 'SUCCESS' || failed;
        const clock = minutes => {
            const [h, m] = startedAt.split(':').map(Number);
            const time = (h * 60 + m + minutes) % 1440;
            return `${String(Math.floor(time / 60)).padStart(2, '0')}:${String(time % 60).padStart(2, '0')}`;
        };
        const progress = status === 'SUCCESS' ? 100 : status === 'PENDING' ? 0
            : Math.max(0, Math.min(elapsed / total * 100, status === 'PREPARING' ? prep / total * 100 : failed ? 100 : 99));
        const stageRemaining = status === 'PREPARING' ? prep - elapsed : total - elapsed;
        const timeline = root.querySelector('.timeline');
        timeline.classList.toggle('failed', failed);
        timeline.classList.toggle('delivered', status === 'SUCCESS');
        timeline.style.setProperty('--prep', `${prep / total * 100}%`);
        timeline.style.setProperty('--progress', `${progress}%`);
        const bar = root.querySelector('.bar');
        bar.setAttribute('aria-valuenow', Math.round(progress));
        let detail = statusLabels[status];
        if (failed) detail += ` à ${clock(elapsed)}`;
        else if (['PREPARING', 'IN_PROGRESS'].includes(status)) {
            detail += stageRemaining > 0 ? ` · environ ${stageRemaining} min restantes`
                : ' · plus longue que prévu';
        }
        root.querySelector('.stage-status').textContent = detail;
        bar.setAttribute('aria-valuetext', detail);
        root.querySelector('.preparation').textContent = `Préparation · ${prep} min`;
        root.querySelector('.travel').textContent = `Livraison · ${travel} min`;
        root.querySelector('.sent').textContent = `Envoyée à ${startedAt}`;
        root.querySelector('.arrival').textContent = `${status === 'SUCCESS' ? 'Livrée' : 'Prévue'} à ${clock(total)}`;
        root.querySelector('.failure').hidden = !failed;
        root.querySelector('.duration').textContent = `Durée totale estimée : ${total} min`;
        root.querySelector('.time').textContent = failed ? '—' : clock(total);
        root.querySelector('.remaining').textContent = finished ? '—' : `Environ ${Math.max(0, total - elapsed)} min`;
    }
}

customElements.define('order-tracking', OrderTracking);
