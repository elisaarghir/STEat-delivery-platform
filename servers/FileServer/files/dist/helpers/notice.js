const NOTIFIED_KEY = 'courierAcceptedNotified';

function notifiedOrders() {
    try {
        return new Set(JSON.parse(localStorage.getItem(NOTIFIED_KEY) ?? '[]'));
    } catch {
        return new Set();
    }
}

export function showNotice(text) {
    let box = document.querySelector('#courier-notice');
    if (!box) {
        box = document.createElement('div');
        box.id = 'courier-notice';
        box.setAttribute('role', 'alert');
        Object.assign(box.style, {
            position: 'fixed',
            top: '20px',
            left: '50%',
            transform: 'translateX(-50%)',
            zIndex: '2000',
            maxWidth: 'min(520px, 92vw)',
            padding: '14px 22px',
            background: '#FFD60A',
            color: 'black',
            border: '3px solid black',
            borderRadius: '10px',
            boxShadow: '4px 4px 0 black',
            fontFamily: "'Epilogue', sans-serif",
            fontWeight: '900',
            textAlign: 'center'
        });
        box.addEventListener('click', () => { box.hidden = true; });
        document.body.append(box);
    }
    box.textContent = text;
    box.hidden = false;
    clearTimeout(box.hideTimer);
    box.hideTimer = setTimeout(() => { box.hidden = true; }, 8000);
}

export function warnCourierAccepted(orderId, text) {
    if (!orderId) return;
    const notified = notifiedOrders();
    if (notified.has(orderId)) return;
    notified.add(orderId);
    try {
        localStorage.setItem(NOTIFIED_KEY, JSON.stringify([...notified].slice(-100)));
    } catch {
    }
    showNotice(text);
}
