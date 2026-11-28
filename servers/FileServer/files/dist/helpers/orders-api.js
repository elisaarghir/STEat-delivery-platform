export const statusLabels = {
    PENDING: 'Order sent', PREPARING: 'Preparing',
    IN_PROGRESS: 'Out for delivery', SUCCESS: 'Delivered',
    FAILED: 'Delivery failed'
};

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

export async function getOrders() {
    const userId = localStorage.getItem('userId');
    if (!userId) throw new Error('Select a user in Profile to view your orders.');
    const orders = await request(`/api/order/history/${encodeURIComponent(userId)}`);
    return orders
        .slice()
        .sort(compareOrdersByDateDesc)
        .map((order, index, sorted) => {
            const id = order.deliveryInfos.deliveryId;
            return { ...order, orderNumber: sorted.length - index, ps7Id: id.startsWith('UNAVAILABLE-') ? null : id };
        });
}

export async function getOrderById(id) {
    return (await getOrders()).find(order => order.deliveryInfos.deliveryId === id) ?? null;
}
