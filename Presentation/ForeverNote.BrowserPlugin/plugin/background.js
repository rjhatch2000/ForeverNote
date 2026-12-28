// Shows the alerts of the notes, without an open page of ForeverNote. The browser starts this when it is needed, and stops
// it after a while, so it can't keep anything in variables.

import { getConnection, getPermission, send } from './api.js';

const SECONDS = 30;
const SEPARATOR = '|';

// Everything that the click on a notification needs
const getId = alert => [alert.noteId, alert.id, alert.ring].join(SEPARATOR);

function tell(connection, notificationId, what) {
    const [, id, ring] = notificationId.split(SEPARATOR);
    return send(connection, `/api/Alert/${encodeURIComponent(id)}/${what}?ring=${ring}`, {});
}

/** Whether this browser has a page of ForeverNote, which shows the alerts itself */
async function hasPage(connection) {
    const tabs = await chrome.tabs.query({ url: getPermission(connection.address).origins });
    return tabs.some(tab => !tab.discarded && !tab.frozen && tab.url && new URL(tab.url).origin === connection.address);
}

async function notify(alert) {
    const basic = {
        type: 'basic',
        iconUrl: chrome.runtime.getURL('icons/128.png'),
        title: alert.title,
        message: [
            alert.message || new Date(alert.time).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' }),
            alert.emailError && 'The email was not sent. ' + alert.emailError,
        ].filter(x => x).join('\n'),
    };
    try {
        await chrome.notifications.create(getId(alert), { ...basic, requireInteraction: true, buttons: [{ title: 'Dismiss' }] });
    } catch {
        // Firefox doesn't have buttons
        await chrome.notifications.create(getId(alert), basic);
    }
}

async function clearAll(ids) {
    await Promise.all(ids.map(id => chrome.notifications.clear(id)));
}

async function checkNow() {
    const connection = await getConnection();
    const { showAlerts } = await chrome.storage.local.get('showAlerts');
    const shown = Object.keys(await chrome.notifications.getAll());
    if (!connection.key || showAlerts === false) {
        await chrome.alarms.clearAll();
        await clearAll(shown);
        return;
    }
    // The browser can forget it when it closes
    if (!await chrome.alarms.get('check'))
        await chrome.alarms.create('check', { periodInMinutes: SECONDS / 60 });

    const { nextInMilliseconds, alerts } = await send(connection, '/api/Alert');
    if (nextInMilliseconds !== null && nextInMilliseconds < SECONDS * 1000)
        await chrome.alarms.create('next', { when: Date.now() + nextInMilliseconds + 100 });

    // Dismissed, maybe in a page
    const ids = alerts.map(getId);
    await clearAll(shown.filter(id => !ids.includes(id)));

    // The browser doesn't let the plugin show anything, so it has to be emailed. Firefox doesn't have this.
    if (await chrome.notifications.getPermissionLevel?.() === 'denied')
        return;
    const { left = [] } = await chrome.storage.session.get('left');
    const leaveToPage = await hasPage(connection);
    const leftNow = [];
    for (const alert of alerts.filter(x => !x.isShown)) {
        const id = getId(alert);
        if (!shown.includes(id)) {
            // Both would show it. If the page didn't until the next time, it is shown here after all.
            if (leaveToPage && !left.includes(id)) {
                leftNow.push(id);
                continue;
            }
            await notify(alert);
        }
        await tell(connection, id, 'shown');
    }
    await chrome.storage.session.set({ left: leftNow });
}

// One after the other, or two could show the same alert
let last = Promise.resolve();
function check() {
    // ForeverNote can be off for a while, or the key can't see the alerts: the page with the settings tells that
    last = last.then(checkNow).catch(error => console.debug(error.message));
    return last;
}

chrome.runtime.onInstalled.addListener(check);
chrome.runtime.onStartup.addListener(check);
chrome.alarms.onAlarm.addListener(check);
chrome.storage.onChanged.addListener((changes, area) => {
    if (area === 'local' && (changes.address || changes.key || changes.showAlerts))
        check();
});

chrome.notifications.onClicked.addListener(async id => {
    const { address } = await getConnection();
    const url = `${address}/notes/note/${encodeURIComponent(id.split(SEPARATOR)[0])}`;
    await chrome.notifications.clear(id);
    try {
        const tab = await chrome.tabs.create({ url });
        await chrome.windows.update(tab.windowId, { focused: true });
    } catch {
        // There is no window
        await chrome.windows.create({ url });
    }
});

// Not in Firefox. There, dismiss it in ForeverNote.
chrome.notifications.onButtonClicked?.addListener(async id => {
    await tell(await getConnection(), id, 'dismiss');
    await chrome.notifications.clear(id);
});
