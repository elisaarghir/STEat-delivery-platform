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
    // Alice remains the demo user, without authentication.
    const users = await request('/api/user/get');
    const user = users.find(user => user.name === 'Alice');
    if (!user) throw new Error('User Alice not found.');
    const orders = await request(`/api/order/history/${encodeURIComponent(user.id)}`);
    return orders
        .slice()
        .sort(compareOrdersByDateDesc)
        .map((order, index, sorted) => ({
            ...order,
            orderNumber: sorted.length - index,
            ps7Id: order.deliveryInfos.deliveryId
        }));
}

export async function getOrderById(id) {
    return (await getOrders()).find(order => order.deliveryInfos.deliveryId === id) ?? null;
}
