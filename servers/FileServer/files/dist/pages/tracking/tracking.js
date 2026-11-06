import { getOrderById, statusLabels } from '../../helpers/orders-api.js';

const id = new URLSearchParams(window.location.search).get('id');
const message = document.querySelector('#tracking-message');
const details = document.querySelector('#order-details');

async function loadOrder() {
    message.textContent = 'Chargement de la commande…';
    try {
        const order = id ? await getOrderById(id) : null;
        if (!order) {
            details.hidden = true;
            message.textContent = id ? 'Commande introuvable.' : 'Sélectionnez une commande depuis « Mes commandes ».';
            return;
        }
        const { deliveryInfos, deliveryStatus } = order;
        document.querySelector('#delivery-id').textContent = `Commande n°${deliveryInfos.deliveryId}`;
        document.querySelector('#restaurant-name').textContent = order.restaurant.name;
        const items = document.querySelector('#order-items');
        items.replaceChildren();
        for (const item of order.kart) {
            const row = document.createElement('li');
            row.textContent = `${item.amount} × ${item.dish.name}`;
            items.append(row);
        }
        const finalStep = document.querySelector('#final-step');
        finalStep.dataset.status = deliveryStatus === 'FAILED' ? 'FAILED' : 'SUCCESS';
        finalStep.textContent = statusLabels[finalStep.dataset.status];
        for (const step of document.querySelectorAll('#delivery-steps li')) {
            step.removeAttribute('aria-current');
            if (step.dataset.status === deliveryStatus) step.setAttribute('aria-current', 'step');
        }
        document.querySelector('#delivery-time').textContent = `Horaire prévu : ${deliveryInfos.time.slice(0, 5)}`;
        const { number, road, city } = deliveryInfos.location;
        document.querySelector('#delivery-address').textContent = `Adresse : ${number} ${road}, ${city}`;
        details.hidden = false;
        message.textContent = '';
    } catch {
        message.textContent = 'Impossible de charger le suivi. Réessayez en rechargeant la page.';
    }
}

await loadOrder();
