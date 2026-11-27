import { getOrders, statusLabels } from '../../helpers/orders-api.js';
import '../../components/order-card/order-card.js';

const message = document.querySelector('#orders-message');
const currentList = document.querySelector('#current-orders');
const pastList = document.querySelector('#past-orders');

async function loadOrders() {
    try {
        const orders = await getOrders();
        currentList.replaceChildren();
        pastList.replaceChildren();
        for (const order of orders) {
            const item = document.createElement('li');
            const card = document.createElement('order-card');
            card.setAttribute('order-id', order.deliveryInfos.deliveryId);
            card.setAttribute('order-number', String(order.orderNumber));
            card.setAttribute('restaurant', order.restaurant.name);
            card.setAttribute('status', statusLabels[order.deliveryStatus] ?? 'Unknown status');
            card.setAttribute('time', order.deliveryInfos.time.slice(0, 5));
            item.append(card);
            const finished = ['SUCCESS', 'FAILED'].includes(order.deliveryStatus);
            (finished ? pastList : currentList).append(item);
        }
        for (const list of [currentList, pastList]) {
            if (!list.children.length) {
                const item = document.createElement('li');
                item.className = 'empty-orders';
                item.textContent = 'No orders.';
                list.append(item);
            }
        }
        message.textContent = '';
    } catch (error) {
        currentList.replaceChildren();
        pastList.replaceChildren();
        message.textContent = error.message;
    }
    setTimeout(loadOrders, 5000);
}

await loadOrders();
