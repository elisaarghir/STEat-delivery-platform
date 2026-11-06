import { getOrders, statusLabels } from '../../helpers/orders-api.js';

const message = document.querySelector('#orders-message');
const currentList = document.querySelector('#current-orders');
const pastList = document.querySelector('#past-orders');

try {
    const orders = await getOrders();
    for (const order of orders) {
        const item = document.createElement('li');
        const link = document.createElement('a');
        const id = order.deliveryInfos.deliveryId;
        link.href = `/pages/tracking/?id=${encodeURIComponent(id)}`;
        link.textContent = `Commande n°${id}\nRestaurant : ${order.restaurant.name}\nStatus : ${statusLabels[order.deliveryStatus]}`;
        item.append(link);
        const finished = ['SUCCESS', 'FAILED'].includes(order.deliveryStatus);
        (finished ? pastList : currentList).append(item);
    }
    for (const list of [currentList, pastList]) {
        if (!list.children.length) {
            const item = document.createElement('li');
            item.textContent = 'Aucune commande.';
            list.append(item);
        }
    }
    message.textContent = '';
} catch {
    message.textContent = 'Impossible de charger les commandes. Réessayez en rechargeant la page.';
}
