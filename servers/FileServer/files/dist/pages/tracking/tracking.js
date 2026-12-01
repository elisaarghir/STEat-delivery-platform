import { getOrderById, getIncidentStatus, resolveIncident, isResolutionCancelledLocally, cancelResolutionLocally } from '../../helpers/orders-api.js?v=2';
import '../../components/order-tracking/order-tracking.js?v=2';

const id = new URLSearchParams(window.location.search).get('id');
const userId = localStorage.getItem('userId');
const message = document.querySelector('#tracking-message');
const details = document.querySelector('#order-details');
const resolutionActions = document.querySelector('.resolution-actions');
const resolutionStatus = document.querySelector('#resolution-status');
const buttons = resolutionActions.querySelectorAll('button[data-action]');
const closedStatuses = {
    CANCELLED_REFUNDED: 'Refund confirmed.',
    CLOSED_NO_REFUND: 'The delivery was closed because the customer was absent.'
};

let delivery;
let incident;
let saving = false;
let statusRequest = 0;
let feedback = '';

function renderResolution() {
    const closedOutcome = closedStatuses[incident]
        ?? (delivery?.failureReason === 'CLIENT_NOT_FOUND' ? closedStatuses.CLOSED_NO_REFUND : '');
    const canResolve = !closedOutcome && delivery?.confirmedFailure && incident === 'REFUND_FAILED';
    const cancelledLocally = canResolve && isResolutionCancelledLocally(id, userId);
    const awaitingChoice = canResolve && !cancelledLocally;
    const outcome = closedOutcome || (cancelledLocally ? 'Order cancelled' : '');
    details.toggleAttribute('has-resolution', delivery?.stage === 'FAILED' && (awaitingChoice || Boolean(outcome)));
    resolutionActions.hidden = !awaitingChoice;
    for (const button of buttons) button.disabled = saving || !awaitingChoice;
    resolutionStatus.textContent = outcome || feedback;
}

async function refreshIncident() {
    const request = ++statusRequest;
    const status = await getIncidentStatus(id, userId).catch(() => undefined);
    if (request === statusRequest && status !== undefined) {
        incident = status;
        renderResolution();
    }
}

details.addEventListener('delivery-stage-change', event => {
    delivery = event.detail;
    renderResolution();
    if (delivery.stage === 'FAILED' && !saving) refreshIncident();
});

async function submitResolution(button) {
    if (saving || button.disabled) return;
    if (localStorage.getItem('userId') !== userId) {
        feedback = 'The active profile changed. Open the order again.';
        renderResolution();
        return;
    }
    if (button.dataset.action === 'CANCEL') {
        try {
            cancelResolutionLocally(id, userId);
        } catch {
            feedback = 'The cancellation could not be saved in this browser.';
        }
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

for (const button of buttons) {
    button.addEventListener('click', () => submitResolution(button));
}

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
