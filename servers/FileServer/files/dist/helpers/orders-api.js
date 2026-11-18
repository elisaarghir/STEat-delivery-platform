// Mocks basés sur OrderInfos, DeliveryInfos, Location et DeliveryStatus du projet COO.
// Ce sont des objets JS représentant les champs utilisés, pas un contrat HTTP existant.
// L'utilisateur Alice simule la session ; aucune authentification n'est réalisée ici.
const userProfile = {
    name: 'Alice',
    location: { city: 'Biot', road: 'Route des Colles', number: 930 },
    restaurantInfos: null
};
const restaurant = {
    name: 'Pasta Palace',
    location: { city: 'Antibes', road: 'road of cats', number: 23 }
};
const dish = {
    name: 'Spaghetti Carbonara', cost: 12,
    description: 'Classic Italian pasta with creamy sauce',
    preparationTime: 15, category: 'MAIN'
};
const deliveryIds = ['1042', '1057', '1083', '1126'];
const orders = ['PENDING', 'IN_PROGRESS', 'SUCCESS', 'FAILED'].map((deliveryStatus, index) => ({
    deliveryInfos: {
        deliveryId: deliveryIds[index], time: '12:30:00', location: userProfile.location
    },
    kart: [{ dish, amount: 2, totalPrice: 24 }],
    userProfile,
    restaurant,
    deliveryStatus
}));

export const statusLabels = {
    PENDING: 'En attente', IN_PROGRESS: 'Livraison en cours',
    SUCCESS: 'Livrée', FAILED: 'Échec de la livraison'
};

export async function getOrders() {
    return structuredClone(orders);
}

export async function getOrderById(deliveryId) {
    const order = orders.find(order => order.deliveryInfos.deliveryId === deliveryId);
    return order ? structuredClone(order) : null;
}
