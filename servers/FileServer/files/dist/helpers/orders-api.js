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
    const userId = localStorage.getItem('userId');
    if (!userId) throw new Error('Connectez-vous dans Profil pour consulter vos commandes.');
    const orders = await request(`/api/order/history/${encodeURIComponent(userId)}`);
    return orders.map(order => {
        const id = order.deliveryInfos.deliveryId;
        return { ...order, ps7Id: id.startsWith('UNAVAILABLE-') ? null : id };
    });
}

export async function getOrderById(id) {
    return (await getOrders()).find(order => order.deliveryInfos.deliveryId === id) ?? null;
}
