// Suggestions du backend COO (Java), via la gateway : même origine, chemins relatifs /api/...
// Le front garde son panier en local : à chaque changement, on rejoue le panier dans une
// commande du backend puis on demande GET /api/order/{id}/recommendations.
const API = `${API_URL}/api`;

async function getJson(url, options) {
    const response = await fetch(url, options);
    if (!response.ok) throw new Error(`${url} -> HTTP ${response.status}`);
    return response.json();
}

function postJson(url, body) {
    return getJson(url, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
    });
}

// Même utilisateur que le checkout (choisi dans la page profil) ; à défaut, le premier du backend.
async function currentUserId() {
    const saved = localStorage.getItem('userId');
    if (saved) return saved;
    const users = await getJson(`${API}/user/get`);
    return users[0]?.id ?? null;
}

const sameName = (a, b) => String(a).trim().toLowerCase() === String(b).trim().toLowerCase();

/**
 * Plats suggérés par le backend pour ce panier.
 * @param {{id: string, dishes: {name: string}[]}} restaurant restaurant du menu (issu de /api/catalog/get)
 * @param {{dish: {name: string}, quantity: number}[]} cartItems contenu du panier pour ce restaurant
 * @returns {Promise<object[]>} plats {name, cost, description, preparationTime, category} ; [] si rien à suggérer
 * Rejette la promesse en cas d'erreur réseau/serveur : l'appelant masque alors le bloc.
 */
export async function fetchSuggestions(restaurant, cartItems) {
    const known = cartItems.filter(({ dish }) => restaurant.dishes.some(d => sameName(d.name, dish.name)));
    if (!known.length) return [];
    const userId = await currentUserId();
    if (!userId) return [];

    const order = await postJson(`${API}/order/create`, { userId, restaurantId: restaurant.id });
    for (const { dish, quantity } of known) {
        const menuDish = restaurant.dishes.find(d => sameName(d.name, dish.name));
        await postJson(`${API}/order/${order.id}/dish/add`, { dishName: menuDish.name, amount: quantity });
    }
    return getJson(`${API}/order/${order.id}/recommendations`);
}
