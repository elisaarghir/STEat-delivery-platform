import { stageLabels, deliveryStage, getOrderById, refundDeadline } from '../../helpers/orders-api.js?v=3';
import { getDelivery, getTracking, getRoute } from '../../helpers/ps7-api.js';
import { warnCourierAccepted } from '../../helpers/notice.js?v=2';

const ps7Statuses = { ACCEPTED: 'IN_PROGRESS', DELIVERED: 'SUCCESS', FAILED: 'FAILED' };
const SIMULATE_DELIVERY_LABEL = 'Simulate delivery';

const template = document.createElement('template');
template.innerHTML = `
    <link rel="stylesheet" href="/components/order-card/order-card.css">
    <link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/leaflet@1.9.4/dist/leaflet.css">
    <link rel="stylesheet" href="/components/order-tracking/order-tracking.css?v=4">
    <section class="card summary">
        <span class="label">Restaurant</span>
        <h2 class="restaurant"></h2>
        <ul class="items"></ul>
    </section>
    <section class="card">
        <div class="status-heading">
            <h2 class="section-title">Status</h2>
            <button class="simulate" type="button" hidden>
                <span class="simulate-label">${SIMULATE_DELIVERY_LABEL}</span>
                <span class="simulate-thumb" aria-hidden="true"></span>
            </button>
        </div>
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
        <p class="simulation-message" role="status"></p>
    </section>
    <template id="resolution-template">
        <section class="card" aria-labelledby="resolution-title">
            <h2 id="resolution-title" class="section-title">Resolution</h2>
            <slot name="resolution"></slot>
        </section>
    </template>
    <section class="card">
        <h2 class="section-title">Delivery</h2>
        <div class="delivery">
            <div><span class="label arrival-label">Estimated arrival</span><p class="time"></p></div>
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
        const root = this.attachShadow({ mode: 'open' });
        root.append(template.content.cloneNode(true));
        this.resolutionTemplate = root.querySelector('#resolution-template');
        this.resolutionCard = this.resolutionTemplate.content.firstElementChild;
        this.bindSimulationSlider();
    }

    set resolutionVisible(visible) {
        if (visible && this.resolutionCard.parentNode !== this.shadowRoot) {
            this.resolutionTemplate.after(this.resolutionCard);
        } else if (!visible) {
            this.resolutionCard.remove();
        }
        this.toggleAttribute('has-resolution', visible);
    }

    bindSimulationSlider() {
        const button = this.shadowRoot.querySelector('.simulate');
        const thumb = button.querySelector('.simulate-thumb');
        let gesture;
        let dragged = false;

        const move = event => {
            if (gesture?.pointerId !== event.pointerId) return;
            const delta = event.clientX - gesture.startX;
            dragged ||= Math.abs(delta) > 5;
            gesture.offset = Math.min(gesture.travel, Math.max(gesture.offset, delta));
            button.style.setProperty('--slide-offset', `${gesture.offset}px`);
        };
        const reset = () => {
            gesture = null;
            button.classList.remove('dragging');
            button.style.removeProperty('--slide-offset');
        };

        button.addEventListener('pointerdown', event => {
            if (!event.isPrimary || event.button !== 0 || button.disabled) return;
            const inset = Number.parseFloat(getComputedStyle(button).getPropertyValue('--slide-inset'));
            const travel = Math.max(0, button.clientWidth - thumb.offsetWidth - 2 * inset);
            gesture = { pointerId: event.pointerId, startX: event.clientX, offset: 0, travel };
            dragged = false;
            button.setPointerCapture(event.pointerId);
            button.classList.add('dragging');
        });
        button.addEventListener('pointermove', move);
        button.addEventListener('pointerup', event => {
            if (gesture?.pointerId !== event.pointerId) return;
            move(event);
            if (dragged && gesture.travel > 0 && gesture.offset >= gesture.travel * 0.8) this.simulateDelivery();
            reset();
        });
        button.addEventListener('lostpointercapture', reset);
        button.addEventListener('click', event => {
            if (event.detail === 0 || !dragged) this.simulateDelivery();
        });
    }

    setText(values) {
        for (const [name, text] of Object.entries(values))
            this.shadowRoot.querySelector(`.${name}`).textContent = text;
    }

    clearMap() {
        cancelAnimationFrame(this.courierFrame);
        this.mapObserver?.disconnect();
        this.map?.remove();
        this.map = null;
        this.mapBounds = null;
        this.courierMarker = null;
        this.courierRouteIndex = -1;
    }

    fitMap() {
        const container = this.map?.getContainer();
        if (!container?.clientWidth || !container.clientHeight || !this.mapBounds?.isValid()) return;
        this.map.invalidateSize({ pan: false });
        this.map.fitBounds(this.mapBounds, { padding: [32, 42], maxZoom: 18, animate: false });
    }

    set order(order) {
        clearInterval(this.clockTimer);
        clearTimeout(this.positionTimer);
        this.orderData = order;
        this.delivery = null;
        this.travelMinutes = null;
        this.trackingStartedAt = null;
        this.courierPosition = null;
        this.routePoints = [];
        this.demoProgress = 0;
        this.toggleAttribute('demo', order.deliveryStatus === 'PREPARING');
        this.routeError = '';
        this.clockTimer = setInterval(() => this.renderTimeline(this.orderData), 1000);
        const root = this.shadowRoot;
        root.querySelector('.simulate').disabled = false;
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
        this.pollPosition(order.ps7Id);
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
            this.addMarker = (point, label, color) => {
                const text = document.createElement('span');
                text.textContent = label;
                return L.circleMarker(point, { radius: 10, color: 'black', weight: 3, fillColor: color, fillOpacity: 1 })
                    .addTo(this.map).bindTooltip(text, { permanent: true, direction: 'top', offset: [0, -10] });
            };
            this.mapBounds = L.latLngBounds([]);
            this.mapObserver = new ResizeObserver(() => this.fitMap());
            this.mapObserver.observe(container);
            let delivery = this.delivery;
            if (order.ps7Id) {
                try { delivery ??= await getDelivery(order.ps7Id); }
                catch {
                    status.textContent = 'PS7 delivery not found or service unavailable.';
                }
            }
            if (!this.isConnected) return;
            this.delivery ??= delivery;
            this.renderTimeline(this.orderData);
            if (delivery?.userAddress) this.setText({ address: delivery.userAddress });
            let points;
            try {
                if (delivery) {
                    const route = await getRoute(delivery);
                    if (!this.isConnected) return;
                    points = route.points;
                    this.routePoints = points;
                    this.travelMinutes = route.minutes;
                    this.renderTimeline(this.orderData);
                    const line = L.polyline(points, { color: '#8a2be2', weight: 5 }).addTo(this.map).bringToBack();
                    this.mapBounds.extend(line.getBounds());
                }
            } catch {
                this.routeError = 'PS7 route unavailable.';
                status.textContent = this.routeError;
            }
            if (!this.isConnected) return;
            const addPlace = (location, fallback, label, color) => {
                const point = location?.latitude != null && location.longitude != null
                    ? [location.latitude, location.longitude] : fallback;
                if (!point) return;
                this.addMarker(point, label, color);
                this.mapBounds.extend(point);
            };
            addPlace(delivery?.restaurantLocation ?? order.restaurant.location, points?.[0],
                `Restaurant · ${order.restaurant.name}`, '#FF69B4');
            addPlace(delivery?.userLocation ?? order.deliveryInfos.location, points?.at(-1), 'Customer', '#ADD8E6');
            if (this.courierPosition) this.updateCourier(this.courierPosition);
            this.courierMarker?.bringToFront();
            this.fitMap();
        } catch {
            this.clearMap();
            container.textContent = 'Map unavailable. Check your connection and reload the page.';
        }
    }

    updateCourier(point) {
        const previous = this.courierPosition;
        this.courierPosition = point;
        const points = this.routePoints;
        const target = this.hasAttribute('demo')
            ? points.findIndex(([lat, lng]) => lat === point[0] && lng === point[1]) : -1;
        if (target >= 0 && points.length > 1)
            this.demoProgress = Math.max(this.demoProgress, target / (points.length - 1));
        if (!this.map) return;

        if (!this.courierMarker) {
            this.courierMarker = this.addMarker(point, 'Courier', '#FFD60A');
            this.courierRouteIndex = target;
            this.mapBounds.extend(point);
            this.fitMap();
            return;
        }
        if (previous?.[0] === point[0] && previous?.[1] === point[1]) {
            if (this.courierRouteIndex < 0) this.courierRouteIndex = target;
            return;
        }

        cancelAnimationFrame(this.courierFrame);
        const from = this.courierRouteIndex;
        if (from < 0 || target <= from || matchMedia('(prefers-reduced-motion: reduce)').matches) {
            this.courierMarker.setLatLng(point);
            this.courierRouteIndex = target;
            return;
        }
        const startedAt = performance.now();
        const animate = now => {
            const elapsed = Math.max(0, Math.min(1, (now - startedAt) / 600));
            const index = from + elapsed * (target - from);
            const vertex = Math.floor(index);
            const [lat, lng] = points[vertex];
            const [nextLat, nextLng] = points[Math.min(vertex + 1, target)];
            this.courierMarker.setLatLng([
                lat + (nextLat - lat) * (index - vertex),
                lng + (nextLng - lng) * (index - vertex)
            ]);
            this.courierRouteIndex = index;
            if (elapsed < 1) this.courierFrame = requestAnimationFrame(animate);
        };
        this.courierFrame = requestAnimationFrame(animate);
    }

    async pollPosition(id) {
        this.positionTimer = null;
        const status = this.shadowRoot.querySelector('.map-status');
        if (!id) {
            status.textContent = 'PS7 could not create the delivery.';
            return;
        }
        let completed = false;
        try {
            const order = await getOrderById(id);
            if (!this.isConnected) return;
            if (!order) throw new Error('Order not found.');
            this.orderData = order;
            completed = ['SUCCESS', 'FAILED'].includes(order.deliveryStatus);
            const delivery = await getDelivery(id);
            if (!this.isConnected) return;
            this.delivery = delivery;
            if (deliveryStage(order.deliveryStatus, delivery.status) === 'COURIER_ACCEPTED') {
                warnCourierAccepted(id, 'A courier accepted your delivery and is on the way.');
            }
            if (order.deliveryStatus === 'PREPARING') this.setAttribute('demo', '');
            this.renderTimeline(order);
            const tracking = delivery.followId ? await getTracking(delivery.followId) : null;
            if (!this.isConnected) return;
            this.trackingStartedAt = tracking?.startedAt;
            if (tracking?.position) this.updateCourier([tracking.position.lat, tracking.position.long]);
            status.textContent = [this.routeError, completed || tracking?.position ? '' : 'Waiting for the courier position.']
                .filter(Boolean).join(' ');
        } catch {
            status.textContent = 'Courier position unavailable.';
        }
        if (!this.isConnected) return;
        this.renderTimeline(this.orderData);
        if (!completed)
            this.positionTimer = setTimeout(() => this.pollPosition(id), this.hasAttribute('demo') ? 350 : 5000);
    }

    async simulateDelivery() {
        const button = this.shadowRoot.querySelector('.simulate');
        if (button.hidden || button.disabled) return;
        button.disabled = true;
        this.setText({ 'simulation-message': '' });
        try {
            const id = this.orderData.ps7Id;
            const response = await fetch(`/api/delivery/${encodeURIComponent(id)}/simulate`, { method: 'POST' });
            if (!response.ok) {
                const error = await response.json().catch(() => null);
                throw new Error(error?.error ?? 'Could not simulate delivery.');
            }
            this.setAttribute('demo', '');
            this.orderData = { ...this.orderData, deliveryStatus: 'PREPARING' };
            this.renderTimeline(this.orderData);
            if (this.positionTimer != null) {
                clearTimeout(this.positionTimer);
                this.pollPosition(id);
            }
        } catch (error) {
            this.setText({ 'simulation-message': error.message });
        } finally {
            button.disabled = this.hasAttribute('demo');
        }
    }

    disconnectedCallback() {
        clearInterval(this.clockTimer);
        clearTimeout(this.positionTimer);
        this.clearMap();
    }

    renderTimeline({ deliveryStatus: orderStatus, timing }) {
        const root = this.shadowRoot;
        const timeline = root.querySelector('.timeline');
        const demo = this.hasAttribute('demo');
        const waiting = this.delivery?.status === 'PENDING' && ['PENDING', 'IN_PROGRESS'].includes(orderStatus);
        const status = waiting ? 'PENDING' : demo && !['SUCCESS', 'FAILED'].includes(orderStatus)
            ? ps7Statuses[this.delivery?.status] ?? orderStatus : orderStatus;
        const sent = Date.parse(timing?.sentAt ?? this.delivery?.createdAt);
        const arrival = Date.parse(timing?.estimatedArrivalAt ?? this.delivery?.deliverBy);
        const travel = this.travelMinutes;
        const plannedDeparture = timing?.deliveryStartedAt ? Date.parse(timing.deliveryStartedAt)
            : travel == null ? NaN : arrival - travel * 60000;
        const trackingStart = Date.parse(this.trackingStartedAt);
        const departure = Number.isFinite(trackingStart) ? trackingStart : plannedDeparture;
        const prep = (plannedDeparture - Date.parse(timing?.preparationStartedAt)) / 60000;
        const delivered = Date.parse(this.delivery?.deliveredAt);
        const failure = Date.parse(timing?.failedAt ?? this.delivery?.failedAt);
        const now = Date.now();
        const total = arrival - sent;
        const failed = status === 'FAILED';
        const deliveredStatus = status === 'SUCCESS';
        const simulate = root.querySelector('.simulate');
        simulate.hidden = !waiting && !demo;
        if (demo) simulate.disabled = true;
        const active = ['PREPARING', 'IN_PROGRESS'].includes(status);
        const clock = date => new Date(date).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
        const remaining = milliseconds => {
            const seconds = Math.max(0, Math.ceil(milliseconds / 1000));
            return `${Math.floor(seconds / 60)} min ${String(seconds % 60).padStart(2, '0')} s`;
        };
        const hasSplit = total > 0 && plannedDeparture > sent && plannedDeparture < arrival;
        const split = demo ? 2 / 7 * 100 : hasSplit ? (plannedDeparture - sent) / total * 100 : 50;
        const elapsed = (failed ? failure : now) - sent;
        let progress = 0;
        if (deliveredStatus) progress = 100;
        else if (failed && total > 0 && Number.isFinite(elapsed)) progress = Math.max(0, Math.min(100, elapsed / total * 100));
        else if (status === 'PREPARING') progress = demo ? split
            : hasSplit ? Math.max(0, Math.min(split, elapsed / total * 100)) : split / 2;
        else if (status === 'IN_PROGRESS') {
            const travelProgress = demo ? this.demoProgress
                : arrival > departure ? Math.max(0, (now - departure) / (arrival - departure)) : 0.5;
            progress = split + Math.min(0.99, travelProgress) * (100 - split);
        }
        const stageRemaining = (status === 'PREPARING' ? plannedDeparture : arrival) - now;
        timeline.classList.toggle('failed', failed);
        timeline.classList.toggle('delivered', deliveredStatus);
        timeline.style.setProperty('--prep', `${split}%`);
        timeline.style.setProperty('--progress', `${progress}%`);
        const bar = root.querySelector('.bar');
        bar.setAttribute('aria-valuenow', Math.floor(progress));
        const stage = demo ? status : deliveryStage(waiting ? 'IN_PROGRESS' : orderStatus, this.delivery?.status);
        const failureReason = this.delivery?.failureReason;
        const deadline = stage === 'FAILED' ? refundDeadline(timing?.failedAt, this.delivery?.failedAt) : null;
        const stageKey = stage === 'FAILED' ? `${stage}:${orderStatus}:${failureReason ?? ''}:${deadline ?? ''}` : stage;
        if (stageKey !== this.lastStage) {
            this.lastStage = stageKey;
            const confirmedFailure = orderStatus === 'FAILED';
            this.dispatchEvent(new CustomEvent('delivery-stage-change', {
                detail: { stage, confirmedFailure, failureReason, deadline }
            }));
        }
        let detail = stageLabels[stage] ?? stageLabels[status] ?? 'Unknown status';
        if (failed && Number.isFinite(failure)) detail += ` at ${clock(failure)}`;
        else if (!demo && Number.isFinite(stageRemaining) && active) {
            detail += stageRemaining > 0 ? ` · about ${remaining(stageRemaining)} remaining`
                : ' · taking longer than expected';
        }
        bar.setAttribute('aria-valuetext', detail);
        root.querySelector('.failure').hidden = !(failed && total > 0 && Number.isFinite(failure));
        const hasArrival = Number.isFinite(arrival);
        const hasActualArrival = deliveredStatus && Number.isFinite(delivered);
        const travelEstimate = hasSplit && timing?.deliveryStartedAt ? (arrival - plannedDeparture) / 60000 : travel;
        this.setText({
            'stage-status': detail,
            'simulate-label': demo ? 'Simulation started' : SIMULATE_DELIVERY_LABEL,
            preparation: prep > 0 ? `Preparation · ${Math.ceil(prep)} min` : 'Preparation',
            travel: travelEstimate > 0 ? `Delivery · ${Math.ceil(travelEstimate)} min` : 'Delivery',
            sent: Number.isFinite(sent) ? `Sent at ${clock(sent)}` : 'Order sent',
            arrival: hasActualArrival ? `Delivered at ${clock(delivered)}` : hasArrival ? `Expected at ${clock(arrival)}` : 'Delivery',
            duration: total > 0 ? `Estimated total duration: ${Math.ceil(total / 60000)} min` : '',
            'arrival-label': hasActualArrival ? 'Delivered at' : 'Estimated arrival',
            time: hasActualArrival ? clock(delivered) : hasArrival ? clock(arrival) : 'Unavailable',
            remaining: deliveredStatus ? 'Delivered' : failed ? 'Delivery failed'
                : demo && active ? 'Demo in progress' : !hasArrival ? 'Unavailable'
                    : arrival > now ? remaining(arrival - now) : 'Taking longer than expected'
        });
        if (failed || deliveredStatus) clearInterval(this.clockTimer);
    }
}

customElements.define('order-tracking', OrderTracking);
