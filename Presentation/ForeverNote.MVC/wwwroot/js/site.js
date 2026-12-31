// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// The pop-ups choose a field for the focus. AdminLTE listens on the document, and would move it to their X.
document.body.addEventListener('shown.bs.modal', function (event) { event.stopPropagation(); });

// isLong: more than a browser sends for a page that is closed already
function postForm(url, values, isLong) {
    return fetch(url, {
        method: 'POST',
        headers: { 'X-CSRF-TOKEN': document.querySelector('.app-sidebar [data-token]').dataset.token },
        body: new URLSearchParams(values),
        keepalive: !isLong // Also when another page is opened right after
    });
}

// Just the arrow expands a menu item, so the rest of the item opens its page (e.g. a notebook that contains other notebooks).
// AdminLTE would also do that for a click on the item or on its actions. Remember which ones are expanded.
var expandedSaves = Promise.resolve(); // One at a time, so the last click wins
document.addEventListener('click', function (event) {
    var link = event.target.closest('.sidebar-menu a.nav-link');
    if (!link || !event.target.closest('.menu-toggle') && link.getAttribute('href') !== '#')
        return;
    event.preventDefault();
    var item = link.closest('.nav-item');
    if (!item.classList.contains('has-treeview'))
        return;
    var name = item.dataset.menuItem;
    var isExpanded = !item.classList.contains('menu-open');
    if (name.startsWith('notebook-')) {
        expandedSaves = expandedSaves.then(function () {
            return postForm('/Notebooks/SetExpanded', { notebookId: name.substring('notebook-'.length), isExpanded: isExpanded });
        }).catch(function () { }); // It only matters for the next page
    } else if (name.startsWith('project-')) {
        expandedSaves = expandedSaves.then(function () {
            return postForm('/projects/setexpanded', { id: name.substring('project-'.length), isExpanded: isExpanded });
        }).catch(function () { });
    } else {
        document.cookie = 'menu-' + name + '=' + (isExpanded ? 1 : 0) + '; path=/; max-age=31536000; samesite=lax';
    }
    adminlte.Treeview.getOrCreateInstance(item, { accordion: false }).toggle();
});

// The actions of a notebook or project in the menu. The menu scrolls, and would cut off the list of actions if it wasn't fixed.
document.querySelectorAll('.menu-actions > [data-bs-toggle=dropdown]').forEach(function (button) {
    new bootstrap.Dropdown(button, { popperConfig: { strategy: 'fixed' } });
});

// The first one can't go up, and the last one can't go down
$('.notebook-actions').on('show.bs.dropdown', function () {
    var item = this.closest('.nav-item');
    this.querySelector('[data-notebook-action=move-up]').disabled = !item.previousElementSibling;
    this.querySelector('[data-notebook-action=move-down]').disabled = !item.nextElementSibling;
});

// The page stays as it is, because a note can be open in it
var isMovingNotebook = false;
async function moveNotebook(item, notebookId, isUp) {
    if (isMovingNotebook)
        return;
    isMovingNotebook = true;
    var error;
    try {
        var response = await postForm('/Notebooks/MoveNotebook', { notebookId: notebookId, isUp: isUp });
        if (response.redirected)
            error = 'You are signed out. Sign in again, then try again.';
        else if (response.status === 404)
            error = 'It was deleted.';
        else if (!response.ok)
            error = 'Something went wrong on the server.';
    } catch {
        error = 'The server could not be reached.';
    }
    isMovingNotebook = false;
    if (error) {
        alert('The notebook could not be moved. ' + error);
        return;
    }
    if (document.getElementById('notebook-list')) {
        location.reload();
        return;
    }
    if (isUp && item.previousElementSibling)
        item.previousElementSibling.before(item);
    else if (!isUp && item.nextElementSibling)
        item.nextElementSibling.after(item);
    item.querySelector('.notebook-actions > .btn').focus();
}

// A button with the class btn-save is only on while its form has something to save
var saveButtons = (function () {
    // What the page came with. Browsers can fill in other values when someone comes back to a page.
    function isChanged(field) {
        if (!field.name || field.type === 'hidden')
            return false;
        if (field.type === 'checkbox' || field.type === 'radio')
            return field.checked !== field.defaultChecked;
        if (field.type === 'file')
            return field.files.length > 0;
        if (field.tagName === 'SELECT') {
            var options = Array.from(field.options);
            var hasDefault = options.some(function (option) { return option.defaultSelected; });
            return options.some(function (option, i) { return option.selected !== (hasDefault || field.multiple ? option.defaultSelected : i === 0); });
        }
        if (field.tagName === 'TEXTAREA')
            return field.value !== field.defaultValue.replace(/\r\n?/g, '\n');
        return field.tagName === 'INPUT' && field.value !== field.defaultValue;
    }

    function update(form) {
        // The page of a note knows itself what is saved
        if (!form || form.id === 'note-form')
            return;
        var button = form.querySelector('.btn-save');
        if (button)
            button.disabled = !isTrue(form.dataset.suggested) && !isDirty(form);
    }

    function isTrue(text) {
        return /^true$/i.test(text);
    }

    // A form can come with values that aren't saved, like after an error. Values that the app suggests are no work of the user.
    function isDirty(form) {
        return isTrue(form.dataset.unsaved) || Array.from(form.elements).some(isChanged);
    }

    // From now on, the values that the fields have count as saved
    function setClean(fields) {
        fields.forEach(function (field) {
            if (field.tagName === 'SELECT')
                Array.from(field.options).forEach(function (option) { option.defaultSelected = option.selected; });
            else if (field.type === 'checkbox' || field.type === 'radio')
                field.defaultChecked = field.checked;
            else if (field.type !== 'hidden' && 'defaultValue' in field)
                field.defaultValue = field.value;
        });
    }

    function updateAll(parent) {
        parent.querySelectorAll('.btn-save').forEach(function (button) { update(button.form); });
    }

    ['input', 'change'].forEach(function (name) {
        document.addEventListener(name, function (event) { update(event.target.form || event.target.closest('form')); });
    });
    // Also windows that were just loaded or filled in
    document.addEventListener('show.bs.modal', function (event) { updateAll(event.target); });
    // After the browser filled in what was there before
    window.addEventListener('pageshow', function () { updateAll(document); });
    updateAll(document);

    // Asks before changes are lost. Browsers have their own text for it.
    var submitted;
    document.addEventListener('submit', function (event) { submitted = event.defaultPrevented ? undefined : event.target; });
    window.addEventListener('beforeunload', function (event) {
        var leavingWith = submitted;
        submitted = undefined; // The user can stay, or the server can take long
        if (leavingWith && isTrue(leavingWith.dataset.discards))
            return; // Like deleting what the form is about. That asked already.
        var isLosing = Array.from(document.querySelectorAll('.btn-save')).some(function (button) {
            var form = button.form;
            // The page of a note saves itself, and who closed a window didn't want what is in it
            return form && form !== leavingWith && form.id !== 'note-form' && !form.closest('.modal:not(.show)') && isDirty(form);
        });
        if (isLosing)
            event.preventDefault();
    });

    return { update: update, setClean: setClean };
})();

// Opens a window to add something, with this notebook chosen until it closes
function showAddModal(modal, notebookId) {
    var select = modal.querySelector('select');
    var previous = select.value;
    select.value = notebookId;
    saveButtons.setClean([select]); // Only what is typed is a change
    $(modal)
        .one('shown.bs.modal', function () { modal.querySelector('[name=Title]').focus(); })
        .one('hidden.bs.modal', function () {
            select.value = previous;
            saveButtons.setClean([select]);
        })
        .modal('show');
}

async function showEditNotebook(notebookId) {
    // The page of a notebook has this window for its own notebook
    var own = document.getElementById('edit-notebook-modal');
    if (own && own.querySelector('[name=NotebookId]').value === notebookId) {
        $(own).modal('show');
        return;
    }

    var error;
    try {
        var response = await fetch('/Notebooks/EditNotebook/' + encodeURIComponent(notebookId));
        if (response.redirected)
            error = 'You are signed out. Sign in again, then try again.';
        else if (response.status === 404)
            error = 'It was deleted.';
        else if (!response.ok)
            error = 'Something went wrong on the server.';
        else
            var html = await response.text();
    } catch {
        error = 'The server could not be reached.';
    }
    if (error) {
        alert('The notebook could not be opened. ' + error);
        return;
    }
    if (document.querySelector('.modal.show'))
        return; // Another window was opened in the meantime

    // One at a time, because their fields have the same ids
    var modal = $($.parseHTML(html)).filter('.modal');
    if (own)
        own.remove();
    modal.appendTo(document.body)
        .one('hidden.bs.modal', function () {
            modal.modal('dispose').remove();
            if (own)
                document.body.appendChild(own);
        })
        .modal('show');
}

document.addEventListener('click', function (event) {
    var button = event.target.closest('[data-notebook-action]');
    if (!button)
        return;
    var notebookId = button.closest('[data-notebook-id]').dataset.notebookId;
    if (button.dataset.notebookAction === 'add-note')
        showAddModal(document.getElementById('create-note-modal'), notebookId);
    else if (button.dataset.notebookAction === 'add-notebook')
        showAddModal(document.getElementById('create-notebook-modal'), notebookId);
    else if (button.dataset.notebookAction === 'edit')
        showEditNotebook(notebookId);
    else
        moveNotebook(button.closest('.nav-item'), notebookId, button.dataset.notebookAction === 'move-up');
});

// Light or dark. The cookie lets the server send the next page, and the login page, in the right colors.
function showTheme(isDark) {
    var toggle = document.getElementById('theme-toggle');
    document.documentElement.dataset.bsTheme = isDark ? 'dark' : 'light';
    toggle.setAttribute('aria-pressed', isDark);
    toggle.title = isDark ? 'Light mode' : 'Dark mode';
    toggle.firstElementChild.className = 'fas ' + (isDark ? 'fa-sun' : 'fa-moon');
}

function isDarkChosen() {
    return /(^|; )theme=dark(;|$)/.test(document.cookie);
}

document.getElementById('theme-toggle').addEventListener('click', function () {
    document.cookie = 'theme=' + (isDarkChosen() ? 'light' : 'dark') + '; path=/; max-age=31536000; samesite=lax';
    showTheme(isDarkChosen());
});

// It may have been changed in another tab, or since this page was left
window.addEventListener('pageshow', function () { showTheme(isDarkChosen()); });
document.addEventListener('visibilitychange', function () { showTheme(isDarkChosen()); });
// Paper is white
window.addEventListener('beforeprint', function () { showTheme(false); });
window.addEventListener('afterprint', function () { showTheme(isDarkChosen()); });

// The menu scrolls by itself. When it is long, start at the current item instead of at the top.
(function () {
    var sidebar = document.querySelector('.sidebar-wrapper');
    var active = sidebar && Array.from(sidebar.querySelectorAll('.nav-link.active')).pop();
    if (!active)
        return;
    var bottom = active.getBoundingClientRect().bottom - sidebar.getBoundingClientRect().top;
    if (bottom > sidebar.clientHeight)
        sidebar.scrollTop += bottom - sidebar.clientHeight / 2;
})();

// The star on the card of a note
function showPinned(noteId, isPinned, pinnedCount) {
    document.querySelectorAll('.note-pin').forEach(function (button) {
        if (button.dataset.noteId !== noteId)
            return;
        button.setAttribute('aria-pressed', isPinned);
        button.title = isPinned ? 'Unpin' : 'Pin';
        button.firstElementChild.className = (isPinned ? 'fas' : 'far') + ' fa-star';
    });
    if (pinnedCount !== undefined)
        showMenuCount('Pinned', pinnedCount);
}

function showMenuCount(menuItem, count) {
    var text = document.querySelector('[data-menu-item=' + menuItem + '] p');
    if (text)
        text.textContent = text.textContent.replace(/\(\d+\)/, '(' + count + ')');
    if (menuItem === 'Tasks')
        showProjectCounts();
}

// The projects in the menu have the number of their tasks too
var projectCountsRequest = 0;
async function showProjectCounts() {
    var items = document.querySelectorAll('[data-menu-item^="project-"]');
    if (items.length === 0)
        return;
    var request = ++projectCountsRequest;
    try {
        var response = await fetch('/projects/opencounts');
        if (!response.ok || response.redirected)
            return;
        var counts = await response.json();
    } catch {
        return; // The next page has them
    }
    if (request !== projectCountsRequest)
        return; // Another task was changed in the meantime
    items.forEach(function (item) {
        var count = counts[item.dataset.menuItem.substring('project-'.length)];
        if (count === undefined)
            return;
        var link = item.querySelector('.nav-link');
        link.querySelector('.menu-count').textContent = '(' + count + ')';
        link.title = link.title.replace(/\(\d+\)$/, '(' + count + ')');
    });
}

document.addEventListener('click', async function (event) {
    var button = event.target.closest('.note-pin');
    if (!button)
        return;
    event.stopPropagation(); // The card opens its note wherever else it is clicked
    var noteId = button.dataset.noteId;

    // The open note is saved by its own page, together with its other changes
    var form = document.getElementById('note-form');
    if (form && form.querySelector('[name="Note.Id"]').value === noteId) {
        form.querySelector('[type=checkbox][name="Note.ShowOnHomePage"]').click();
        return;
    }

    if (button.disabled)
        return;
    button.disabled = true;
    var isPinned = button.getAttribute('aria-pressed') !== 'true';
    var error;
    try {
        var response = await postForm('/Notes/SetPinned', { noteId: noteId, isPinned: isPinned });
        if (response.redirected)
            error = 'You are signed out. Sign in again, then try again.';
        else if (response.status === 404)
            error = 'This note was deleted.';
        else if (!response.ok)
            error = 'Something went wrong on the server.';
        else
            showPinned(noteId, isPinned, (await response.json()).pinnedCount);
    } catch {
        error = 'The server could not be reached.';
    }
    button.disabled = false;
    if (error)
        alert('The note could not be ' + (isPinned ? 'pinned' : 'unpinned') + '. ' + error);
}, true);

// The server only knows UTC; show times in the time zone of the browser.
// The server doesn't know where the browser is
function getTimeZone() {
    return Intl.DateTimeFormat().resolvedOptions().timeZone;
}

// For which day the daily tasks are, see BrowserDay.cs
document.cookie = 'timeZone=' + encodeURIComponent(getTimeZone()) + '; path=/; max-age=31536000; samesite=lax';

document.querySelectorAll('input[type=hidden][name=timeZone]').forEach(function (input) { input.value = getTimeZone(); });

// Bootstrap ignores this while a pop-up is still opening, so then it closes right after that
function hideModal(modal) {
    var isHiding = false;
    $(modal).one('hide.bs.modal', function () { isHiding = true; }).modal('hide');
    if (!isHiding)
        $(modal).one('shown.bs.modal', function () { $(modal).modal('hide'); });
}

function showTime(time) {
    time.textContent = new Date(time.dateTime).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
}
document.querySelectorAll('time[datetime]').forEach(showTime);
