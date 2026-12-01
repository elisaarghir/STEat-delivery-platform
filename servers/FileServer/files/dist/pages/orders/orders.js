import { getOrders, stageLabels, deliveryStage, getIncidentStatus, refundDeadline, isRecentFailure } from '../../helpers/orders-api.js?v=4';
import { getDelivery } from '../../helpers/ps7-api.js';
import { warnCourierAccepted } from '../../helpers/notice.js?v=2';
import '../../components/order-card/order-card.js';

const message = document.querySelector('#orders-message');
const resolutionSection = document.querySelector('#resolution-section');
const resolutionList = document.querySelector('#resolution-orders');
const currentList = document.querySelector('#current-orders');
const pastList = document.querySelector('#past-orders');
const lists = [resolutionList, currentList, pastList];
const incidentStatuses = new Map();
const deliveryDeadlines = new Map();

let renderedOrders;

async function ps7Status(order) {
    if (!order.ps7Id || ['SUCCESS', 'FAILED'].includes(order.deliveryStatus)) return null;
    try {
        return (await getDelivery(order.ps7Id)).status;
    } catch {
        return null;
    }
}

async function loadOrderStatus(order, userId) {
    const stage = deliveryStage(order.deliveryStatus, await ps7Status(order));
    const deliveryId = order.deliveryInfos.deliveryId;
    let incident = null;
    let refundExpired = false;
    let checkingResolution = stage === 'FAILED' && order.deliveryStatus !== 'FAILED';
    if (order.deliveryStatus === 'FAILED') {
        const key = `${userId}:${deliveryId}`;
        try {
            incident = await getIncidentStatus(deliveryId, userId);
            incidentStatuses.set(key, incident);
        } catch {
            incident = incidentStatuses.get(key) ?? null;
        }
        if (incident === null || incident === 'REFUND_FAILED') {
            let deadline = refundDeadline(order.timing?.failedAt) ?? deliveryDeadlines.get(deliveryId);
            if (deadline == null && order.ps7Id && (incident === 'REFUND_FAILED' || !deliveryDeadlines.has(deliveryId))) {
                const delivery = await getDelivery(order.ps7Id).catch(() => null);
                deadline = refundDeadline(null, delivery?.failedAt);
                deliveryDeadlines.set(deliveryId, deadline);
            }
            refundExpired = deadline != null && deadline <= Date.now();
            checkingResolution = incident === null && isRecentFailure(deadline);
        }
    }
    return {
        deliveryId, stage, incident, refundExpired, checkingResolution, ps7Id: order.ps7Id, number: order.orderNumber,
        restaurant: order.restaurant.name, time: order.deliveryInfos.time.slice(0, 5)
    };
}

function renderOrders(orders) {
    for (const list of lists) list.replaceChildren();
    for (const order of orders) {
        const { deliveryId, stage, incident, refundExpired, checkingResolution, number, restaurant, time } = order;
        const item = document.createElement('li');
        const card = document.createElement('order-card');
        card.setAttribute('order-id', deliveryId);
        card.setAttribute('order-number', String(number));
        card.setAttribute('restaurant', restaurant);
        const awaitingRefund = incident === 'REFUND_FAILED' && !refundExpired;
        const status = awaitingRefund ? 'Waiting for resolution'
            : checkingResolution ? 'Checking delivery resolution' : stageLabels[stage] ?? 'Unknown status';
        card.setAttribute('status', incident === 'CANCELLED_REFUNDED' ? `${status} · Refunded` : status);
        card.setAttribute('time', time);
        item.append(card);

        const finished = stage === 'SUCCESS' || (stage === 'FAILED' && !checkingResolution);
        const list = awaitingRefund ? resolutionList : finished ? pastList : currentList;
        list.append(item);
        if (stage === 'COURIER_ACCEPTED') {
            warnCourierAccepted(order.ps7Id, `A courier accepted your order #${number} from ${restaurant}.`);
        }
    }
    resolutionSection.hidden = !resolutionList.children.length;
    for (const list of [currentList, pastList]) {
        if (!list.children.length) {
            const item = document.createElement('li');
            item.className = 'empty-orders';
            item.textContent = 'No orders.';
            list.append(item);
        }
    }
}

async function loadOrders() {
    try {
        const userId = localStorage.getItem('userId');
        const orders = await getOrders(userId);
        const orderStatuses = await Promise.all(orders.map(order => loadOrderStatus(order, userId)));
        const snapshot = JSON.stringify([userId, orderStatuses]);
        if (snapshot !== renderedOrders) {
            renderOrders(orderStatuses);
            renderedOrders = snapshot;
        }
        message.textContent = '';
    } catch (error) {
        for (const list of lists) list.replaceChildren();
        resolutionSection.hidden = true;
        renderedOrders = undefined;
        message.textContent = error.message;
    } finally {
        setTimeout(loadOrders, 2000);
    }
}

await loadOrders();
