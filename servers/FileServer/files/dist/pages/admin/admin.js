const API = `${API_URL}/api/admin`;
const REFRESH_MS = 2000;

const types = {
    FAILURE_RATE: {
        name: 'Failure rate',
        details: alert => `${format(alert.measuredValue)} % of the recent deliveries failed (threshold ${format(alert.threshold)} %)`
    },
    MAJOR_DELAY: {
        name: 'Major delay',
        details: alert => `Arrived ${format(alert.measuredValue)} min late (limit ${format(alert.threshold)} min)`
    }
};

function shortId(id) {
    if (!id) return '–';
    return id.length > 12 ? `${id.slice(0, 8)}…` : id;
}

const seen = new Set();
let firstLoad = true;

const byId = id => document.getElementById(id);

function format(value) {
    return Number.isInteger(value) ? String(value) : value.toFixed(1);
}

function clock(timestamp) {
    const date = new Date(timestamp.slice(0, 23));
    return Number.isNaN(date.getTime()) ? timestamp : date.toLocaleTimeString('en-GB');
}

function setStatus(kind, label, text) {
    const state = byId('state');
    state.className = `state ${kind}`;
    state.textContent = label;
    byId('status-text').textContent = text;
}

function showStats(stats) {
    const rate = byId('rate');
    rate.textContent = `${format(stats.rate)} %`;
    rate.classList.toggle('alert', stats.alert);
    byId('deliveries').textContent = stats.deliveries;
    byId('failures').textContent = stats.failures;
    byId('rule').textContent = `An alert is sent when more than ${format(stats.threshold)} % of the last `
        + `${stats.window} deliveries fail (from ${stats.minDeliveries} deliveries), or when a delivery is more than 15 min late.`;

    if (stats.alert) {
        setStatus('alert', 'Alert', `Failure rate ${format(stats.rate)} % is above ${format(stats.threshold)} %`);
    } else if (stats.deliveries < stats.minDeliveries) {
        setStatus('ok', 'OK', `Not enough deliveries yet to compute the failure rate (${stats.deliveries} / ${stats.minDeliveries})`);
    } else {
        setStatus('ok', 'OK', 'Deliveries are running normally');
    }
    document.title = `${stats.alert ? '⚠ ' : ''}Delivery Monitoring`;
}

function cell(className, text) {
    const td = document.createElement('td');
    td.className = className;
    td.textContent = text;
    return td;
}

function alertRow(alert) {
    const type = types[alert.type]
        || { name: alert.type, details: a => `${format(a.measuredValue)} (threshold ${format(a.threshold)})` };
    const row = document.createElement('tr');
    const key = alert.type + alert.timestamp;
    if (!firstLoad && !seen.has(key)) row.classList.add('new');
    seen.add(key);

    const delivery = cell('alert-delivery', shortId(alert.deliveryId));
    if (alert.deliveryId) delivery.title = alert.deliveryId;

    row.append(
        cell('alert-time', clock(alert.timestamp)),
        cell('alert-type', type.name),
        delivery,
        cell('alert-details', type.details(alert))
    );
    return row;
}

function showAlerts(alerts) {
    const list = byId('alerts');
    if (alerts.length === 0) {
        const row = document.createElement('tr');
        const empty = cell('empty', 'No alert.');
        empty.colSpan = 4;
        row.append(empty);
        list.replaceChildren(row);
    } else {
        list.replaceChildren(...[...alerts].reverse().map(alertRow));
    }
    firstLoad = false;
}

async function getJson(path) {
    const response = await fetch(API + path);
    if (!response.ok) throw new Error(`${response.status}`);
    return response.json();
}

async function refresh() {
    try {
        const [stats, alerts] = await Promise.all([getJson('/deliveries/stats'), getJson('/alerts')]);
        showStats(stats);
        showAlerts(alerts);
    } catch {
        setStatus('down', 'Offline', 'The STEat server cannot be reached, trying again…');
    }
}

byId('clear').addEventListener('click', async () => {
    await fetch(`${API}/alerts`, { method: 'DELETE' });
    refresh();
});

refresh();
setInterval(refresh, REFRESH_MS);
