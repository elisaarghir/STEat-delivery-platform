import { statusLabels, getOrderById } from '../../helpers/orders-api.js';
import { getDelivery, getTracking, getRoute } from '../../helpers/ps7-api.js';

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
        <h2 class="section-title">Status</h2>
        <p class="stage-status"></p>
        <div class="timeline">
            <div class="segments"><span class="preparation"></span><span class="travel"></span></div>
            <div class="bar" role="progressbar" aria-label="Estimated order progress" aria-valuemin="0" aria-valuemax="100">
                <span class="fill"></span><span class="divider"></span>
                <span class="dot start"></span><span class="dot end"></span>
                <span class="dot failure" hidden></span>
            </div>
            <div class="endpoints"><span class="sent"></span><span class="arrival"></span></div>
        </div>
        <p class="duration"></p>
    </section>
    <section class="card">
        <h2 class="section-title">Delivery</h2>
        <div class="delivery">
            <div><span class="label">Estimated arrival</span><p class="time"></p></div>
            <div><span class="label">Time remaining until delivery</span><p class="remaining"></p></div>
            <div><span class="label">Address</span><p class="address"></p></div>
        </div>
    </section>
    <section class="card map-placeholder">
        <div id="delivery-map" role="region" aria-label="Map showing the restaurant, customer, and courier">Loading map…</div>
        <p class="map-status" role="status"></p>
    </section>
`;

class OrderTracking extends HTMLElement {
    constructor() {
        super();
        this.attachShadow({ mode: 'open' }).append(template.content.cloneNode(true));
    }

    setText(values) {
        for (const [name, text] of Object.entries(values))
            this.shadowRoot.querySelector(`.${name}`).textContent = text;
    }

    clearMap() {
        this.mapObserver?.disconnect();
        this.map?.remove();
        this.map = null;
    }

    set order(order) {
        clearInterval(this.clockTimer);
        clearTimeout(this.positionTimer);
        this.orderData = order;
        this.routeError = '';
        this.clockTimer = setInterval(() => this.renderTimeline(this.orderData), 1000);
        const root = this.shadowRoot;
        const { deliveryInfos } = order;
        this.setText({ restaurant: order.restaurant.name });
        const items = root.querySelector('.items');
        items.replaceChildren();
        for (const item of order.kart) {
            const row = document.createElement('li');
            row.textContent = `${item.amount} × ${item.dish.name}`;
            items.append(row);
        }
        this.renderTimeline(order);
        const { number, road, city } = deliveryInfos.location;
        this.setText({ address: `${number ? number + ' ' : ''}${road}, ${city}` });
        this.renderMap(order);
    }

    async renderMap(order) {
        const container = this.shadowRoot.querySelector('#delivery-map');
        const status = this.shadowRoot.querySelector('.map-status');
        try {
            const L = await import('https://cdn.jsdelivr.net/npm/leaflet@1.9.4/dist/leaflet-src.esm.js');
            if (!this.isConnected) return;
            this.clearMap();
            container.textContent = '';
            this.map = L.map(container, { scrollWheelZoom: false }).setView([45.76, 4.84], 14);
            L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
                maxZoom: 19,
                attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
            }).addTo(this.map);
            this.courierMarker = null;
            this.addMarker = (point, label, color) => {
                const text = document.createElement('span');
                text.textContent = label;
                return L.circleMarker(point, { radius: 10, color: 'black', weight: 3, fillColor: color, fillOpacity: 1 })
                    .addTo(this.map).bindTooltip(text, { permanent: true, direction: 'top', offset: [0, -10] });
            };
            let bounds = [[45.76, 4.84]];
            const fitMap = () => this.map.fitBounds(bounds, { padding: [60, 60], maxZoom: 15 });
            this.mapObserver = new ResizeObserver(() => {
                if (!container.clientWidth || !container.clientHeight) return;
                this.map.invalidateSize();
                fitMap();
            });
            this.mapObserver.observe(container);
            let delivery;
            if (order.ps7Id) {
                try { delivery = await getDelivery(order.ps7Id); }
                catch {
                    status.textContent = 'PS7 delivery not found or service unavailable.';
                    this.setText({ duration: 'PS7 duration and route unavailable.' });
                    return;
                }
            }
            if (!this.isConnected) return;
            if (delivery?.userAddress) this.setText({ address: delivery.userAddress });
            this.pollPosition(order.ps7Id);
            try {
                const route = await getRoute(delivery);
                if (!this.isConnected) return;
                bounds = route.points;
                L.polyline(bounds, { color: '#8a2be2', weight: 5 }).addTo(this.map).bringToBack();
                const point = (location, fallback) => location.latitude != null && location.longitude != null
                    ? [location.latitude, location.longitude] : fallback;
                this.addMarker(point(delivery.restaurantLocation, bounds[0]), `Restaurant · ${order.restaurant.name}`, '#FF69B4');
                this.addMarker(point(delivery.userLocation, bounds.at(-1)), 'Client', '#ADD8E6');
                fitMap();
            } catch {
                this.routeError = 'PS7 route unavailable.';
                status.textContent = this.routeError;
            }
        } catch {
            this.clearMap();
            container.textContent = 'Map unavailable. Check your connection and reload the page.';
        }
    }

    async pollPosition(id) {
        const status = this.shadowRoot.querySelector('.map-status');
        if (!id) {
            status.textContent = 'Position unavailable: no associated PS7 delivery.';
            return;
        }
        let completed = false;
        try {
            const order = await getOrderById(id);
            if (!this.isConnected) return;
            if (!order) throw new Error('Order not found.');
            this.orderData = order;
            this.renderTimeline(order);
            completed = ['SUCCESS', 'FAILED'].includes(order.deliveryStatus);
            const delivery = await getDelivery(id);
            const tracking = delivery.followId ? await getTracking(delivery.followId) : null;
            if (!this.isConnected) return;
            if (tracking?.position) {
                const point = [tracking.position.lat, tracking.position.long];
                if (this.courierMarker) this.courierMarker.setLatLng(point);
                else this.courierMarker = this.addMarker(point, 'Courier', '#FFD60A');
            }
            status.textContent = [this.routeError, completed || tracking?.position ? '' : 'Waiting for the courier position.']
                .filter(Boolean).join(' ');
        } catch {
            this.courierMarker?.remove();
            this.courierMarker = null;
            status.textContent = 'Courier position unavailable.';
        }
        if (this.isConnected && !completed)
            this.positionTimer = setTimeout(() => this.pollPosition(id), 5000);
    }

    disconnectedCallback() {
        clearInterval(this.clockTimer);
        clearTimeout(this.positionTimer);
        this.clearMap();
    }

    renderTimeline({ deliveryStatus: status, timing }) {
        const root = this.shadowRoot;
        const timeline = root.querySelector('.timeline');
        timeline.hidden = !timing;
        if (!timing) {
            this.setText({ 'stage-status': statusLabels[status], duration: 'Timing unavailable.', time: '—', remaining: '—' });
            return;
        }
        const sent = Date.parse(timing.sentAt), departure = Date.parse(timing.deliveryStartedAt);
        const arrival = Date.parse(timing.estimatedArrivalAt), now = Date.now();
        const prep = (departure - Date.parse(timing.preparationStartedAt)) / 60000;
        const travel = (arrival - departure) / 60000;
        const total = arrival - sent;
        const failed = status === 'FAILED';
        const finished = status === 'SUCCESS' || failed;
        const clock = date => new Date(date).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
        const remaining = milliseconds => {
            const seconds = Math.max(0, Math.ceil(milliseconds / 1000));
            return `${Math.floor(seconds / 60)} min ${String(seconds % 60).padStart(2, '0')} s`;
        };
        const elapsed = (failed ? Date.parse(timing.failedAt) : now) - sent;
        const progress = status === 'SUCCESS' ? 100 : status === 'PENDING' ? 0
            : Math.max(0, Math.min(elapsed / total * 100, status === 'PREPARING' ? (departure - sent) / total * 100 : failed ? 100 : 99));
        const stageRemaining = (status === 'PREPARING' ? departure : arrival) - now;
        timeline.classList.toggle('failed', failed);
        timeline.classList.toggle('delivered', status === 'SUCCESS');
        timeline.style.setProperty('--prep', `${(departure - sent) / total * 100}%`);
        timeline.style.setProperty('--progress', `${progress}%`);
        const bar = root.querySelector('.bar');
        bar.setAttribute('aria-valuenow', Math.round(progress));
        let detail = statusLabels[status];
        if (failed) detail += ` at ${clock(timing.failedAt)}`;
        else if (['PREPARING', 'IN_PROGRESS'].includes(status)) {
            detail += stageRemaining > 0 ? ` · about ${remaining(stageRemaining)} remaining`
                : ' · taking longer than expected';
        }
        bar.setAttribute('aria-valuetext', detail);
        root.querySelector('.failure').hidden = !failed;
        this.setText({
            'stage-status': detail,
            preparation: `Preparation · ${Math.ceil(prep)} min`,
            travel: `Delivery · ${Math.ceil(travel)} min`,
            sent: `Sent at ${clock(sent)}`,
            arrival: `${status === 'SUCCESS' ? 'Delivered' : 'Expected'} at ${clock(arrival)}`,
            duration: `Estimated total duration: ${Math.ceil(total / 60000)} min`,
            time: failed ? '—' : clock(arrival),
            remaining: finished ? '—' : remaining(arrival - now)
        });
    }
}

customElements.define('order-tracking', OrderTracking);
