import { getOrderById, getIncidentStatus, resolveIncident, isRecentFailure } from '../../helpers/orders-api.js?v=4';
import '../../components/order-tracking/order-tracking.js?v=5';

const id = new URLSearchParams(window.location.search).get('id');
const userId = localStorage.getItem('userId');
const message = document.querySelector('#tracking-message');
const details = document.querySelector('#order-details');
const refundButton = document.querySelector('#ask-for-refund');
const resolutionStatus = document.querySelector('#resolution-status');
let delivery;
let incident;
let saving = false;
let statusRequest = 0;
let feedback = '';
let deadlineTimer;

function renderResolution() {
    clearTimeout(deadlineTimer);
    const failed = delivery?.confirmedFailure === true;
    const customerAbsent = incident === 'CLOSED_NO_REFUND' || delivery?.failureReason === 'CLIENT_NOT_FOUND';
    const refunded = incident === 'CANCELLED_REFUNDED';
    const awaitingRefund = failed && !customerAbsent && incident === 'REFUND_FAILED';
    const deadline = delivery?.deadline;
    const remaining = deadline == null ? null : deadline - Date.now();
    const canRequestRefund = awaitingRefund && remaining !== null && remaining > 0;
    details.resolutionVisible = failed && (awaitingRefund || customerAbsent || refunded);
    refundButton.hidden = !canRequestRefund;
    refundButton.disabled = saving || !canRequestRefund;

    if (!failed) resolutionStatus.textContent = '';
    else if (refunded) resolutionStatus.textContent = 'Your refund was issued.';
    else if (customerAbsent) resolutionStatus.textContent = 'The delivery was closed because the customer was absent.';
    else if (awaitingRefund && saving) resolutionStatus.textContent = 'Submitting your request…';
    else if (awaitingRefund && remaining === null) resolutionStatus.textContent = 'The refund deadline is unavailable.';
    else if (awaitingRefund && !canRequestRefund) resolutionStatus.textContent = 'You did not ask for a refund.';
    else if (canRequestRefund) {
        const until = new Date(deadline).toLocaleTimeString('en-GB');
        resolutionStatus.textContent = feedback || `You can ask for a refund until ${until}.`;
    } else resolutionStatus.textContent = '';

    if (canRequestRefund) deadlineTimer = setTimeout(renderResolution, remaining);
}

async function refreshIncident(retryIfMissing = false) {
    const request = ++statusRequest;
    const status = await getIncidentStatus(id, userId).catch(() => undefined);
    if (request !== statusRequest) return;
    if (status !== undefined) {
        incident = status;
        renderResolution();
    }
    if (status == null && (retryIfMissing || isRecentFailure(delivery?.deadline))) {
        setTimeout(() => {
            if (request === statusRequest && delivery?.confirmedFailure && !saving) refreshIncident();
        }, 1000);
    }
}

details.addEventListener('delivery-stage-change', event => {
    delivery = event.detail;
    renderResolution();
    if (delivery.confirmedFailure && !saving) refreshIncident(true);
});

async function requestRefund() {
    renderResolution();
    if (refundButton.hidden || refundButton.disabled) return;
    if (localStorage.getItem('userId') !== userId) {
        feedback = 'The active profile changed. Open the order again.';
        renderResolution();
        return;
    }
    saving = true;
    statusRequest++;
    feedback = '';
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
