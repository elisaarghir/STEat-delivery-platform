export const statusLabels = {
    PENDING: 'Commande envoyée', PREPARING: 'Préparation en cours',
    IN_PROGRESS: 'Livraison en cours', SUCCESS: 'Commande livrée',
    FAILED: 'Échec de la livraison'
};

async function request(url) {
    const response = await fetch(url, { cache: 'no-store' });
    if (!response.ok) throw new Error(`COO : HTTP ${response.status}`);
    return response.json();
}

export async function getOrders() {
    // Alice reste l'utilisateur de démonstration, sans authentification.
    const users = await request('/api/user/get');
    const user = users.find(user => user.name === 'Alice');
    if (!user) throw new Error('Utilisateur Alice introuvable.');
    const orders = await request(`/api/order/history/${encodeURIComponent(user.id)}`);
    return orders.map(order => ({ ...order, ps7Id: order.deliveryInfos.deliveryId }));
}

export async function getOrderById(id) {
    return (await getOrders()).find(order => order.deliveryInfos.deliveryId === id) ?? null;
}
