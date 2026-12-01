import { getOrderById } from '../../helpers/orders-api.js?v=2';
import '../../components/order-tracking/order-tracking.js?v=2';

const id = new URLSearchParams(window.location.search).get('id');
const message = document.querySelector('#tracking-message');
const details = document.querySelector('#order-details');

async function loadOrder() {
    message.textContent = 'Loading order…';
    try {
        const order = id ? await getOrderById(id) : null;
        if (!order) {
            details.hidden = true;
            message.textContent = id ? 'Order not found.' : 'Select an order from "My Orders".';
            return;
        }
        document.querySelector('#delivery-id').textContent = `Order #${order.orderNumber}`;
        details.order = order;
        details.hidden = false;
        message.textContent = '';
    } catch (error) {
        message.textContent = error.message;
    }
}

await loadOrder();
