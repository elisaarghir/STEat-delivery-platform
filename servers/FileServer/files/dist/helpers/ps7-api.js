const services = {
    orders: '/ps7/orders',
    tracking: '/ps7/tracking',
    itinerary: '/ps7/itinerary/itinerary'
};

async function request(url, options) {
    const response = await fetch(url, { ...options, signal: AbortSignal.timeout(60000) });
    if (!response.ok) throw new Error(`PS7 : HTTP ${response.status}`);
    return response.json();
}

export const getDelivery = id => request(`${services.orders}/${encodeURIComponent(id)}`);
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
        throw new Error('Itinéraire PS7 indisponible.');
    return { points, minutes: route.totalDistanceSeconds / 60 };
}
