import { getOrderById, getIncidentStatus, resolveIncident } from '../../helpers/orders-api.js?v=2';
import '../../components/order-tracking/order-tracking.js?v=2';

const id = new URLSearchParams(window.location.search).get('id');
const userId = localStorage.getItem('userId');
const message = document.querySelector('#tracking-message');
const details = document.querySelector('#order-details');
const resolveButton = document.querySelector('#resolve-order');
const resolutionStatus = document.querySelector('#resolution-status');
const dialog = document.querySelector('#resolution-dialog');
const dialogMessage = document.querySelector('#resolution-message');
const cancelButton = dialog.querySelector('[data-action="CANCEL"]');
const refundButton = dialog.querySelector('[data-action="REFUND"]');
const closedStatuses = {
    CANCELLED_REFUNDED: 'Refund confirmed.',
    CLOSED_NO_REFUND: 'Incident closed without a refund.'
};

let stage;
let incident;
let saving = false;
let statusRequest = 0;

function renderResolution() {
    const canCancel = incident === null && ['PENDING', 'PREPARING', 'IN_PROGRESS', 'WAITING_COURIER', 'COURIER_ACCEPTED'].includes(stage);
    const canRefund = incident === 'REFUND_FAILED' && stage !== 'SUCCESS';
    resolveButton.hidden = !canCancel && !canRefund;
    cancelButton.disabled = saving || !canCancel;
    refundButton.disabled = saving || !canRefund;
    resolutionStatus.textContent = closedStatuses[incident] ?? '';
    resolutionStatus.hidden = !resolutionStatus.textContent;
}

async function refreshIncident() {
    const request = ++statusRequest;
    const status = await getIncidentStatus(id, userId).catch(() => undefined);
    if (request === statusRequest) {
        incident = status;
        renderResolution();
    }
}

details.addEventListener('delivery-stage-change', event => {
    stage = event.detail;
    renderResolution();
    if (!saving) refreshIncident();
});

resolveButton.addEventListener('click', async () => {
    dialogMessage.textContent = '';
    dialog.showModal();
    await refreshIncident();
    if (incident === undefined && dialog.open) {
        dialogMessage.textContent = 'Resolution options are temporarily unavailable.';
    }
});

async function submitResolution(button) {
    if (saving || button.disabled) return;
    if (localStorage.getItem('userId') !== userId) {
        dialogMessage.textContent = 'The active profile changed. Open the order again.';
        return;
    }
    saving = true;
    statusRequest++;
    renderResolution();
    dialogMessage.textContent = 'Submitting your request…';
    try {
        incident = await resolveIncident(id, userId, button.dataset.action);
        dialogMessage.textContent = closedStatuses[incident] ?? 'Resolution submitted.';
    } catch (error) {
        dialogMessage.textContent = error.message;
        await refreshIncident();
    } finally {
        saving = false;
        renderResolution();
    }
}

for (const button of [cancelButton, refundButton]) {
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
