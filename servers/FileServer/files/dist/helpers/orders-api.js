import routes from './mock-routes.js';

// Mocks basés sur OrderInfos, DeliveryInfos, Location et DeliveryStatus du projet COO.
// Ce sont des objets JS représentant les champs utilisés, pas un contrat HTTP existant.
// PREPARING est le nouveau statut à ajouter au backend COO.
// L'utilisateur Alice simule la session ; aucune authentification n'est réalisée ici.
const userProfile = {
    name: 'Alice',
    location: { city: 'Lyon', road: 'Rue du Campus', number: 10 },
    restaurantInfos: null
};

const menus = [
    { restaurantName: 'PolyPizza', dishName: 'Pizza Margherita', cost: 12, description: 'Tomate, mozzarella et basilic' },
    { restaurantName: 'PolyChinese', dishName: 'Poulet sauté aux légumes', cost: 16, description: 'Poulet, légumes et riz' },
    { restaurantName: 'PolyIndian', dishName: 'Poulet tikka masala', cost: 14, description: 'Poulet aux épices et riz basmati' },
    { restaurantName: 'PolyVietnamese', dishName: 'Bánh mì aux légumes', cost: 8, description: 'Sandwich aux légumes et herbes fraîches' }
];
const deliveryIds = ['1042', '1057', '1083', '1126', '1159'];
const orders = ['PENDING', 'IN_PROGRESS', 'SUCCESS', 'FAILED', 'PREPARING'].map((deliveryStatus, index) => {
    const menu = menus[index % menus.length];
    const route = routes[index % routes.length];
    return {
    deliveryInfos: {
        deliveryId: deliveryIds[index], time: '12:30:00', location: userProfile.location
    },
    kart: [{
        dish: {
            name: menu.dishName, cost: menu.cost,
            description: menu.description, preparationTime: 15, category: 'MAIN'
        },
        amount: 2, totalPrice: menu.cost * 2
    }],
    userProfile,
    restaurant: {
        name: menu.restaurantName,
        location: { city: 'Lyon', road: 'Rue du Campus', number: index + 1 }
    },
    deliveryStatus,
    // Positions de démonstration recalées sur les rues du trajet enregistré.
    mockPositions: {
        restaurant: route.points[0],
        client: route.points.at(-1),
        courier: route.points[route.courierIndex]
    },
    mockRoute: route.points,
    // Instantanés fictifs : l'horloge est figée pour chaque statut.
    mockTiming: {
        startedAt: '12:00', preparationMinutes: [10, 15, 12, 10, 15][index],
        deliveryMinutes: [20, 15, 18, 20, 15][index],
        elapsedMinutes: [0, 22, 30, 18, 6][index]
    }
    };
});

export const statusLabels = {
    PENDING: 'Commande envoyée', PREPARING: 'Préparation en cours',
    IN_PROGRESS: 'Livraison en cours', SUCCESS: 'Commande livrée',
    FAILED: 'Échec de la livraison'
};

export async function getOrders() {
    return structuredClone(orders);
}

export async function getOrderById(deliveryId) {
    const order = orders.find(order => order.deliveryInfos.deliveryId === deliveryId);
    return order ? structuredClone(order) : null;
}
