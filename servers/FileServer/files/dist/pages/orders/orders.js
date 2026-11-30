import { getOrders, stageLabels, deliveryStage } from '../../helpers/orders-api.js?v=2';
import { getDelivery } from '../../helpers/ps7-api.js';
import { warnCourierAccepted } from '../../helpers/notice.js?v=2';
import '../../components/order-card/order-card.js';

const message = document.querySelector('#orders-message');
const currentList = document.querySelector('#current-orders');
const pastList = document.querySelector('#past-orders');

async function ps7Status(order) {
    if (!order.ps7Id || ['SUCCESS', 'FAILED'].includes(order.deliveryStatus)) return null;
    try {
        return (await getDelivery(order.ps7Id)).status;
    } catch {
        return null;
    }
}

async function loadOrders() {
    try {
        const orders = await getOrders();
        const ps7Statuses = await Promise.all(orders.map(ps7Status));
        currentList.replaceChildren();
        pastList.replaceChildren();
        orders.forEach((order, index) => {
            const stage = deliveryStage(order.deliveryStatus, ps7Statuses[index]);
            const item = document.createElement('li');
            const card = document.createElement('order-card');
            card.setAttribute('order-id', order.deliveryInfos.deliveryId);
            card.setAttribute('order-number', String(order.orderNumber));
            card.setAttribute('restaurant', order.restaurant.name);
            card.setAttribute('status', stageLabels[stage] ?? 'Unknown status');
            card.setAttribute('time', order.deliveryInfos.time.slice(0, 5));
            item.append(card);
            const finished = ['SUCCESS', 'FAILED'].includes(stage);
            (finished ? pastList : currentList).append(item);
            if (stage === 'COURIER_ACCEPTED') {
                warnCourierAccepted(order.ps7Id,
                    `A courier accepted your order #${order.orderNumber} from ${order.restaurant.name}.`);
            }
        });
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
    setTimeout(loadOrders, 2000);
}

await loadOrders();
