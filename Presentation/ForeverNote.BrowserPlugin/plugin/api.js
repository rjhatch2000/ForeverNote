// The connection to the app: its address and key, and the requests

export const DEFAULT_ADDRESS = 'http://localhost:5192';

export class ApiError extends Error { }

export async function getConnection() {
    const { address, key } = await chrome.storage.local.get(['address', 'key']);
    return { address: address || DEFAULT_ADDRESS, key: key || '' };
}

export async function saveConnection(connection) {
    // Not even the script that the plugin runs in a website can read the key. Firefox doesn't have this.
    await chrome.storage.local.setAccessLevel?.({ accessLevel: 'TRUSTED_CONTEXTS' });
    await chrome.storage.local.set({ address: connection.address, key: connection.key });
}

/** The permission to reach the app. In Firefox the user can also take away the one for this computer. */
export function getPermission(address) {
    const { protocol, hostname } = new URL(address);
    // On this computer the app can move from http to https
    const protocols = protocol === 'http:' ? ['http:', 'https:'] : [protocol];
    return { origins: protocols.map(x => `${x}//${hostname}/*`) };
}

/** Sends a request, and gives the answer. The address of the connection changes when the app moved to https. */
export async function send(connection, path, body, seconds = 10) {
    for (let attempt = 0; ; attempt++) {
        let response;
        try {
            response = await fetch(connection.address + path, {
                method: body ? 'POST' : 'GET',
                headers: { Authorization: 'Bearer ' + connection.key, ...(body && { 'Content-Type': 'application/json' }) },
                body: body && JSON.stringify(body),
                credentials: 'omit',
                cache: 'no-store',
                signal: AbortSignal.timeout(seconds * 1000),
            });
        } catch (error) {
            throw new ApiError(error.name === 'TimeoutError'
                ? 'ForeverNote takes too long to answer.'
                : `ForeverNote can't be reached at ${connection.address}. Is it running?`);
        }

        // The browser leaves the key out when it follows a redirect to another address
        const from = new URL(connection.address);
        const to = new URL(response.url);
        if (response.redirected && !attempt && to.protocol === 'https:' && to.hostname === from.hostname && to.origin !== from.origin) {
            connection.address = to.origin;
            continue;
        }

        if (response.status === 401)
            throw new ApiError("ForeverNote doesn't accept the key. Was it deleted?");
        // Like a limit that is reached. The app says what.
        if (response.status === 403)
            throw new ApiError(await response.text() || 'ForeverNote refused this.');
        if (response.status === 413)
            throw new ApiError('This is too large to save. Try it without the images.');
        if (!response.ok)
            throw new ApiError(`ForeverNote reported an error (${response.status}).`);
        try {
            return await response.json();
        } catch {
            throw new ApiError(`What answers at ${connection.address} isn't ForeverNote.`);
        }
    }
}
