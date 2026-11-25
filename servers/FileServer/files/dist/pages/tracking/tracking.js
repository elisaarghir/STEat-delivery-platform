import { getOrderById } from '../../helpers/orders-api.js';
import '../../components/order-tracking/order-tracking.js';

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
        document.querySelector('#delivery-id').textContent = `Commande n°${order.deliveryInfos.deliveryId}`;
        details.order = order;
        details.hidden = false;
        message.textContent = '';
    } catch {
        message.textContent = 'Impossible de charger le suivi. Réessayez en rechargeant la page.';
    }
}

await loadOrder();
