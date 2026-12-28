import { getConnection, getPermission, saveConnection, send } from './api.js';

const $ = id => document.getElementById(id);
const IMAGES = { origins: ['http://*/*', 'https://*/*'] };
const LOCAL = ['localhost', '127.0.0.1'];

function show(message, type = '') {
    $('message').textContent = message;
    $('message').className = type;
}

function getAddress() {
    try {
        const url = new URL($('address').value.trim());
        return /^https?:$/.test(url.protocol) ? url : null;
    } catch {
        return null;
    }
}

function updateLink() {
    const url = getAddress();
    if (url)
        $('make-key').href = $('allow-alerts').href = url.origin + '/settings/api-keys';
}

async function connect() {
    const url = getAddress();
    if (!url) {
        show('Enter an address that starts with http:// or https://.', 'error');
        return;
    }
    if (url.protocol === 'http:' && !LOCAL.includes(url.hostname)) {
        show('Use an address with https. Without it, others on the network can read your key and your notes.', 'error');
        return;
    }
    // Has to be the first thing after the click, or the browser doesn't ask
    if (!await chrome.permissions.request(getPermission(url.origin))) {
        show("Without that permission the plugin can't reach ForeverNote.", 'error');
        return;
    }

    show('Connecting...');
    const connection = { address: url.origin, key: $('key').value.trim() };
    const { name, email, hasFullAccess, canSeeAlerts } = await send(connection, '/api/Key');
    await saveConnection(connection);
    $('address').value = connection.address;
    updateLink();
    $('alerts-hint').hidden = canSeeAlerts;
    show(`Connected to the notes of ${email}, with the key "${name}".`
        + (hasFullAccess ? ' This key can do everything. One that can add notes and see alerts is safer.' : ''), 'success');
}

async function checkAlerts() {
    const connection = await getConnection();
    if (connection.key)
        $('alerts-hint').hidden = (await send(connection, '/api/Key')).canSeeAlerts;
}

$('form').addEventListener('submit', event => {
    event.preventDefault();
    connect().catch(error => show(error.message, 'error'));
});
$('address').addEventListener('input', updateLink);
$('alerts').addEventListener('change', () => chrome.storage.local.set({ showAlerts: $('alerts').checked }));
// Maybe the key was just changed in another tab. When ForeverNote is off there is nothing to tell.
document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible')
        checkAlerts().catch(() => { });
});
$('images').addEventListener('change', async () => {
    if ($('images').checked)
        $('images').checked = await chrome.permissions.request(IMAGES);
    else
        await chrome.permissions.remove(IMAGES);
});

const connection = await getConnection();
$('address').value = connection.address;
$('key').value = connection.key;
updateLink();
$('alerts').checked = (await chrome.storage.local.get('showAlerts')).showAlerts !== false;
$('images').checked = await chrome.permissions.contains(IMAGES);
checkAlerts().catch(() => { });
