const USER_ID = 1;
const status = document.querySelector('#status');
const enable = document.querySelector('#enable');
const disable = document.querySelector('#disable');
const reminderForm = document.querySelector('#reminder-form');
const reminderText = document.querySelector('#reminder-text');
const reminderSeconds = document.querySelector('#reminder-seconds');
const reminderError = document.querySelector('#reminder-error');
const remindersList = document.querySelector('#reminders');

async function loadReminders() {
    const response = await fetch(`/reminders?userId=${USER_ID}`);
    if (!response.ok) return;

    const reminders = await response.json();
    remindersList.replaceChildren(...reminders.map(r => {
        const item = document.createElement('li');
        const time = new Date(r.dueAt).toLocaleTimeString('uk-UA');
        item.textContent = `#${r.id} [${r.status}] ${r.text} (на ${time})`;
        return item;
    }));
}

async function refresh() {
    if (!('serviceWorker' in navigator) || !('PushManager' in window)) {
        status.textContent = 'Браузер не підтримує Web Push';
        await loadReminders();
        return;
    }

    const registration = await navigator.serviceWorker.register('/sw.js');
    const subscription = await registration.pushManager.getSubscription();

    status.textContent = Notification.permission === 'denied'
        ? 'Сповіщення заблоковані в налаштуваннях браузера'
        : subscription ? 'Push увімкнено' : 'Push вимкнено';
    enable.disabled = !!subscription || Notification.permission === 'denied';
    disable.disabled = !subscription;

    const shown = await registration.getNotifications();
    document.querySelector('#shown').replaceChildren(...shown.map(n => {
        const item = document.createElement('li');
        item.textContent = `${n.title}: ${n.body}`;
        return item;
    }));

    await loadReminders();
}

// Дозвіл запитується лише у відповідь на клік
enable.addEventListener('click', async () => {
    if (await Notification.requestPermission() !== 'granted') return refresh();

    const { publicKey } = await (await fetch('/push/public-key')).json();
    const registration = await navigator.serviceWorker.ready;

    const subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: publicKey
    });

    const { endpoint, keys } = subscription.toJSON();
    await fetch('/push/subscriptions', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ userId: USER_ID, endpoint, p256dh: keys.p256dh, auth: keys.auth })
    });

    await refresh();
});

disable.addEventListener('click', async () => {
    const registration = await navigator.serviceWorker.ready;
    const subscription = await registration.pushManager.getSubscription();
    if (!subscription) return refresh();

    await fetch('/push/subscriptions', {
        method: 'DELETE',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ endpoint: subscription.endpoint })
    });
    await subscription.unsubscribe();
    await refresh();
});

reminderForm.addEventListener('submit', async event => {
    event.preventDefault();
    reminderError.textContent = '';

    const text = reminderText.value.trim();
    const inSeconds = Number(reminderSeconds.value);

    const response = await fetch('/reminders', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ userId: USER_ID, text, inSeconds })
    });

    if (!response.ok) {
        const error = await response.json().catch(() => null);
        reminderError.textContent = error?.message ?? `Помилка: ${response.status}`;
        return;
    }

    reminderText.value = '';
    await loadReminders();
});

refresh();
setInterval(refresh, 2000);