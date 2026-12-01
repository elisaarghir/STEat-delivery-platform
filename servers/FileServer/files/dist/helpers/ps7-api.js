const services = {
    orders: `${API_URL}/ps7/orders`,
    tracking: `${API_URL}/ps7/tracking`,
    itinerary: `${API_URL}/ps7/itinerary/itinerary`
};

async function request(url, options) {
    const response = await fetch(url, { ...options, signal: AbortSignal.timeout(60000) });
    if (!response.ok) throw new Error(`PS7 : HTTP ${response.status}`);
    return response.json();
}

function toPs7Address(location) {
    return {
        streetNumber: location.number > 0 ? String(location.number) : '',
        streetName: location.road ?? '',
        postalCode: '',
        city: location.city,
        latitude: location.latitude,
        longitude: location.longitude
    };
}

export const getQuote = (restaurantLocation, deliveryLocation, items) => request(`${API_URL}/ps7/delivery/request`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
        items,
        restaurantAddress: toPs7Address(restaurantLocation),
        userAddress: toPs7Address(deliveryLocation),
        preparationTimeMinutes: 0
    })
});

export const getDelivery =id => request(`${services.orders}/${encodeURIComponent(id)}`);
export const getTracking = id => request(`${services.tracking}/${encodeURIComponent(id)}`, { cache: 'no-store' });

export async function getRoute(delivery) {
    const route = await request(services.itinerary, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
            origin: delivery.restaurantLocation,
            destination: delivery.userLocation
        })
    });
    const points = route.legs.flatMap(leg =>
        JSON.parse(leg.geometryGeoJson).coordinates.map(([lng, lat]) => [lat, lng]));
    if (!points.length || !Number.isFinite(route.totalDistanceSeconds) || route.totalDistanceSeconds <= 0)
        throw new Error('PS7 route unavailable.');
    return { points, minutes: route.totalDistanceSeconds / 60 };
}
