import { getConnection, getPermission, saveConnection, send } from './api.js';
import { clean, getSource, getText, loadImages } from './content.js';

const $ = id => document.getElementById(id);
const form = $('form');
let connection;
let tab;
let page;
let canLoadImages;

function show(message, type = '') {
    $('message').textContent = message;
    $('message').className = type;
}

const getKind = () => form.elements.kind.value;
const getContent = () => page[getKind()];

async function readPage() {
    const none = { title: tab.title, selection: null, article: null };
    try {
        const [{ result }] = await chrome.scripting.executeScript({
            target: { tabId: tab.id },
            files: ['lib/readability/Readability.js', 'page.js'],
        });
        return result ?? none;
    } catch (error) {
        // The browser doesn't allow it, like for a PDF file or the store of the extensions
        console.warn(error);
        return none;
    }
}

function addNotebooks(notebooks, depth = 0) {
    for (const notebook of notebooks) {
        $('notebook').add(new Option('\u00a0\u00a0\u00a0'.repeat(depth) + notebook.name, notebook.id));
        if (notebook.isInbox)
            $('notebook').value = notebook.id;
        addNotebooks(notebook.children ?? [], depth + 1);
    }
}

function showKind() {
    const content = getContent();
    $('preview').textContent = content ? getText(clean(content.html)).slice(0, 300) : tab.url;
    const count = content?.images.length ?? 0;
    $('images-line').hidden = !count;
    $('images-label').textContent = `Also save the images (${count})`;
    $('images').disabled = !canLoadImages;
    $('images').checked = canLoadImages;
    $('allow-images').hidden = canLoadImages;
}

async function start() {
    connection = await getConnection();
    if (!connection.key) {
        show('Connect the plugin to your ForeverNote first, in the settings.');
        return;
    }

    if (!await chrome.permissions.contains(getPermission(connection.address))) {
        show(`The browser doesn't let the plugin reach ${connection.address}. Click Connect in the settings to allow it.`, 'error');
        return;
    }

    [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    if (!/^(https?|file):/.test(tab?.url ?? '')) {
        show("This page can't be saved. It is part of the browser.");
        return;
    }

    const [notebooks, { notebookId }] = await Promise.all([
        send(connection, '/api/Notebook/GetNotebookHierarchy'),
        chrome.storage.local.get('notebookId'),
        readPage().then(x => page = x),
        chrome.permissions.contains({ origins: ['http://*/*', 'https://*/*'] }).then(x => canLoadImages = x),
    ]);

    addNotebooks(notebooks);
    const list = $('notebook');
    // The app makes the Inbox when the first note goes to it
    if (!hasInbox(notebooks)) {
        list.add(new Option('Inbox', ''), 0);
        list.value = '';
    }
    if (notebookId && [...list.options].some(x => x.value === notebookId))
        list.value = notebookId;

    $('title').value = (page.article?.title || page.title || tab.title || tab.url).trim();
    for (const radio of form.elements.kind)
        radio.disabled = radio.value !== 'link' && !page[radio.value];
    form.elements.kind.value = page.selection ? 'selection' : page.article ? 'article' : 'link';
    showKind();
    show('');
    form.hidden = false;
    $('save').hidden = false;
    $('save').focus();
}

async function openSettings() {
    await chrome.runtime.openOptionsPage();
    // Firefox leaves it open
    window.close();
}

function hasInbox(notebooks) {
    return notebooks.some(x => x.isInbox || hasInbox(x.children ?? []));
}

async function save() {
    const content = getContent();
    const withImages = content?.images.length && $('images').checked;
    show(withImages ? 'Saving. Keep this open until the images are done...' : 'Saving...');
    const { images, failed } = withImages ? await loadImages(content.images) : { images: [], failed: 0 };

    const note = await send(connection, '/api/Note/CreateNote', {
        title: $('title').value.trim() || tab.url,
        body: getSource(tab.url) + (content ? clean(content.html) : ''),
        bodyIsHtml: true,
        notebookId: $('notebook').value,
        tags: $('tags').value.split(',').map(x => x.trim()).filter(x => x),
        images,
    }, 60);

    // The next one probably goes there too. The address can be another one now.
    await chrome.storage.local.set({ notebookId: $('notebook').value });
    await saveConnection(connection);
    form.hidden = true;
    $('save').hidden = true;
    show(failed ? `Saved, but without ${failed} of the images. The website didn't give ${failed > 1 ? 'those' : 'that one'}.` : 'Saved.', 'success');
    $('open').href = `${connection.address}/notes/note/${encodeURIComponent(note.id)}`;
    $('open').hidden = false;
    $('open').focus();
}

form.addEventListener('change', event => {
    if (event.target.name === 'kind')
        showKind();
});
form.addEventListener('submit', async event => {
    event.preventDefault();
    if ($('save').disabled)
        return;
    $('save').disabled = true;
    try {
        await save();
    } catch (error) {
        show(error.message, 'error');
    } finally {
        $('save').disabled = false;
    }
});
for (const id of ['settings', 'allow-images'])
    $(id).addEventListener('click', openSettings);

start().catch(error => show(error.message, 'error'));
