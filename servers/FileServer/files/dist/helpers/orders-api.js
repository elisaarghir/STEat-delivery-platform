export const statusLabels = {
    PENDING: 'Order sent', PREPARING: 'Preparing',
    IN_PROGRESS: 'Out for delivery', SUCCESS: 'Delivered',
    FAILED: 'Delivery failed'
};

export const stageLabels = {
    ...statusLabels,
    WAITING_COURIER: 'Waiting for a courier to accept the order',
    COURIER_ACCEPTED: 'A courier accepted the order · on the way'
};

export function deliveryStage(steatStatus, ps7Status) {
    if (['SUCCESS', 'FAILED', 'PREPARING'].includes(steatStatus)) return steatStatus;
    if (ps7Status === 'PENDING') return 'WAITING_COURIER';
    if (ps7Status === 'ACCEPTED') return 'COURIER_ACCEPTED';
    if (ps7Status === 'DELIVERED') return 'SUCCESS';
    if (ps7Status === 'FAILED') return 'FAILED';
    return steatStatus;
}

async function request(url) {
    const response = await fetch(url, { cache: 'no-store' });
    if (!response.ok) throw new Error(`COO : HTTP ${response.status}`);
    return response.json();
}

function compareOrdersByDateDesc(a, b) {
    const timeA = Date.parse(a.timing?.estimatedArrivalAt ?? a.timing?.sentAt ?? '');
    const timeB = Date.parse(b.timing?.estimatedArrivalAt ?? b.timing?.sentAt ?? '');
    if (Number.isFinite(timeA) && Number.isFinite(timeB)) {
        return timeB - timeA;
    }
    return (b.deliveryInfos?.time ?? '').localeCompare(a.deliveryInfos?.time ?? '');
}

export async function getOrders(userId = localStorage.getItem('userId')) {
    if (!userId) throw new Error('Select a user in Profile to view your orders.');
    const orders = await request(`${API_URL}/api/order/history/${encodeURIComponent(userId)}`);
    return orders
        .slice()
        .sort(compareOrdersByDateDesc)
        .map((order, index, sorted) => {
            const id = order.deliveryInfos.deliveryId;
            return { ...order, orderNumber: sorted.length - index, ps7Id: id.startsWith('UNAVAILABLE-') ? null : id };
        });
}

export async function getOrderById(id, userId) {
    return (await getOrders(userId)).find(order => order.deliveryInfos.deliveryId === id) ?? null;
}

const refundWindow = 10 * 60 * 1000;

export function refundDeadline(orderFailedAt, deliveryFailedAt) {
    const orderFailure = Date.parse(orderFailedAt);
    const failure = Number.isFinite(orderFailure) ? orderFailure : Date.parse(deliveryFailedAt);
    return Number.isFinite(failure) ? failure + refundWindow : null;
}

export function isRecentFailure(deadline) {
    // COO can report FAILED before its incident handler has recorded a resolution.
    return deadline != null && Date.now() < deadline - refundWindow + 10000;
}

async function requestIncident(deliveryId, userId, action) {
    const endpoint = action ? 'resolve' : 'status';
    const headers = { 'X-User-Id': userId };
    const options = { cache: 'no-store', headers };
    if (action) {
        headers['Content-Type'] = 'application/json';
        options.method = 'POST';
        options.body = JSON.stringify({ action });
    }

    const response = await fetch(`${API_URL}/api/incident/${encodeURIComponent(deliveryId)}/${endpoint}`, options);
    const incident = await response.json().catch(() => null);
    if (!response.ok) throw new Error(incident?.error ?? `COO: HTTP ${response.status}`);
    return incident?.status ?? null;
}

export function getIncidentStatus(deliveryId, userId) {
    return requestIncident(deliveryId, userId);
}

export function resolveIncident(deliveryId, userId, action) {
    return requestIncident(deliveryId, userId, action);
}
