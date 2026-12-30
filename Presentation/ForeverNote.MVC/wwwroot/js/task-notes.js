// The notes of a task: links and unlinks them
(function () {
    var section = document.getElementById('task-notes');
    var modal = document.getElementById('link-note-modal');
    var search = modal.querySelector('[type=search]');
    var error = modal.querySelector('[role=alert]');
    var found = modal.querySelector('.found-notes');
    var taskId = section.dataset.taskId;
    var timer, searchNumber = 0;

    async function read(request) {
        var response;
        try {
            response = await request;
        } catch {
            throw new Error('The server could not be reached.');
        }
        if (response.redirected)
            throw new Error('You are signed out. Sign in again in another tab, then try again.');
        if (!response.ok)
            throw new Error(response.status === 403 ? await response.text() : response.status === 404 ? 'The task or the note was deleted.' : 'Something went wrong on the server.');
        return response.text();
    }

    async function change(action, noteId) {
        section.querySelector('.task-note-links').innerHTML = await read(postForm('/projects/tasks/' + action, { id: taskId, noteId: noteId }));
    }

    async function find() {
        var number = ++searchNumber;
        try {
            var html = await read(fetch('/projects/tasks/' + taskId + '/notes?q=' + encodeURIComponent(search.value)));
            // An earlier search can be slower
            if (number === searchNumber) {
                error.textContent = '';
                found.innerHTML = html;
            }
        } catch (e) {
            if (number === searchNumber)
                error.textContent = e.message;
        }
    }

    search.addEventListener('input', function () {
        clearTimeout(timer);
        timer = setTimeout(find, 250);
    });

    section.addEventListener('click', async function (event) {
        if (event.target.closest('.note-link')) {
            search.value = '';
            found.textContent = '';
            find();
            $(modal).one('shown.bs.modal', function () { search.focus(); }).modal('show');
        }
        var unlink = event.target.closest('.note-unlink');
        if (!unlink)
            return;
        unlink.disabled = true;
        try {
            await change('unlinknote', unlink.closest('[data-note-id]').dataset.noteId);
        } catch (e) {
            unlink.disabled = false;
            alert('The note could not be unlinked. ' + e.message);
        }
    });

    found.addEventListener('click', async function (event) {
        var note = event.target.closest('.found-note');
        if (!note)
            return;
        note.disabled = true;
        try {
            await change('linknote', note.dataset.noteId);
            hideModal(modal);
        } catch (e) {
            note.disabled = false;
            error.textContent = e.message;
        }
    });
})();
