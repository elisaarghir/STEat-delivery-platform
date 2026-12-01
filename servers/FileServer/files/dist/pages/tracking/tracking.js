import { getOrderById, getIncidentStatus, resolveIncident } from '../../helpers/orders-api.js?v=2';
import '../../components/order-tracking/order-tracking.js?v=2';

const id = new URLSearchParams(window.location.search).get('id');
const userId = localStorage.getItem('userId');
const message = document.querySelector('#tracking-message');
const details = document.querySelector('#order-details');
const refundButton = document.querySelector('#ask-for-refund');
const resolutionStatus = document.querySelector('#resolution-status');
const failureMessages = {
    CLIENT_NOT_FOUND: 'The delivery was closed because the customer was absent.',
    DELIVERY_POINT_UNREACHABLE: 'The courier could not reach the delivery address.',
    NO_COURIER: 'No courier was available to complete the delivery.'
};

let delivery;
let incident;
let saving = false;
let statusRequest = 0;
let feedback = '';

function renderResolution() {
    const failed = delivery?.confirmedFailure === true;
    const customerAbsent = incident === 'CLOSED_NO_REFUND' || delivery?.failureReason === 'CLIENT_NOT_FOUND';
    const canRequestRefund = failed && !customerAbsent && incident === 'REFUND_FAILED';
    details.toggleAttribute('has-resolution', failed);
    refundButton.hidden = !canRequestRefund;
    refundButton.disabled = saving || !canRequestRefund;

    if (!failed) resolutionStatus.textContent = '';
    else if (canRequestRefund) resolutionStatus.textContent = feedback;
    else if (incident === 'CANCELLED_REFUNDED') resolutionStatus.textContent = 'Your refund was issued.';
    else if (customerAbsent) resolutionStatus.textContent = failureMessages.CLIENT_NOT_FOUND;
    else resolutionStatus.textContent = failureMessages[delivery.failureReason] ?? 'The delivery could not be completed.';
}

async function refreshIncident(retryIfMissing = false) {
    const request = ++statusRequest;
    const status = await getIncidentStatus(id, userId).catch(() => undefined);
    if (request !== statusRequest) return;
    if (status !== undefined) {
        incident = status;
        renderResolution();
    }
    if (retryIfMissing && status == null) {
        setTimeout(() => {
            if (request === statusRequest && delivery?.confirmedFailure) refreshIncident();
        }, 1000);
    }
}

details.addEventListener('delivery-stage-change', event => {
    delivery = event.detail;
    renderResolution();
    if (delivery.confirmedFailure && !saving) refreshIncident(true);
});

async function requestRefund() {
    if (refundButton.hidden || refundButton.disabled) return;
    if (localStorage.getItem('userId') !== userId) {
        feedback = 'The active profile changed. Open the order again.';
        renderResolution();
        return;
    }
    saving = true;
    statusRequest++;
    feedback = 'Submitting your request…';
    renderResolution();
    try {
        incident = await resolveIncident(id, userId, 'REFUND');
        feedback = '';
    } catch (error) {
        feedback = error.message;
        await refreshIncident();
    } finally {
        saving = false;
        renderResolution();
    }
}

refundButton.addEventListener('click', requestRefund);

async function loadOrder() {
    message.textContent = 'Loading order…';
    try {
        const order = id ? await getOrderById(id, userId) : null;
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
