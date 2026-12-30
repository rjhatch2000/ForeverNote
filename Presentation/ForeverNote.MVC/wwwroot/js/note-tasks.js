// Makes tasks of the open note, or of some of its text
(function () {
    var section = document.getElementById('note-tasks');
    var modal = document.getElementById('note-task-modal');
    var form = document.getElementById('note-task-form');
    var titles = document.getElementById('note-task-titles');
    var error = document.getElementById('note-task-error');
    var items; // The lines of checklists that become the tasks, if any

    function getLines() {
        return titles.value.split('\n').filter(function (line) { return line.trim(); });
    }

    function open(text, newItems) {
        items = newItems;
        error.textContent = '';
        titles.value = text || document.getElementById('Note_Title').value;
        document.getElementById('note-task-is-line').hidden = !items;
        $(modal).one('shown.bs.modal', function () { titles.focus(); }).modal('show');
    }

    async function make() {
        if (items && getLines().length !== items.length)
            throw new Error('Keep one title for every line of the checklist: ' + items.length + '.');

        var values = new URLSearchParams(new FormData(form));
        (items || []).forEach(function (item) {
            values.append('dueOn', item.dataset.due || '');
            values.append('repeat', item.dataset.repeat || '');
        });
        var response;
        try {
            response = await postForm('/projects/tasks/fromnote', values);
        } catch {
            throw new Error('The server could not be reached.');
        }
        if (response.redirected)
            throw new Error('You are signed out. Sign in again in another tab, then try again.');
        if (!response.ok)
            throw new Error(response.status === 403 ? await response.text() : response.status === 404 ? 'The note was deleted.' : 'Something went wrong on the server.');

        section.querySelector('.note-task-list').outerHTML = await response.text();
        var list = section.querySelector('.note-task-list');
        projectTasks.show(list);
        noteEditor.setTasks(list.dataset.taskIds);
        if (items)
            noteEditor.linkTasks(items, list.dataset.newTaskIds.split(' '));
        showMenuCount('Tasks', list.dataset.openTaskCount);
    }

    form.addEventListener('submit', async function (event) {
        event.preventDefault();
        var button = form.querySelector('[type=submit]');
        if (button.disabled)
            return;
        button.disabled = true;
        error.textContent = '';
        try {
            await make();
            hideModal(modal);
        } catch (e) {
            error.textContent = e.message;
        }
        button.disabled = false;
    });

    section.querySelector('.task-make').addEventListener('click', function () { open(); });

    window.noteTasks = { open: open };
})();
