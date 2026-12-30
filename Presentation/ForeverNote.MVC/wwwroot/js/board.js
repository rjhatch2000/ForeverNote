// Moves tasks to another column, and shows only the projects and tags that are chosen
(function () {
    var NAMES = { Later: 'Later', ToDo: 'To Do', Doing: 'Doing', Waiting: 'Waiting', Done: 'Done' };
    var filter = document.getElementById('board-filter');
    var message = document.getElementById('board-message');
    var expanded = new Set(); // The long columns that are shown whole
    var version = 0;
    var dragged = null;

    function getResults() { return document.getElementById('board-results'); }

    function show() {
        getResults().querySelectorAll('.board-due').forEach(function (badge) {
            badge.textContent = dueDates.format(badge.dataset.due);
            badge.classList.add('due-' + dueDates.getState(badge.dataset.due));
        });
        expanded.forEach(function (stage) {
            var column = getResults().querySelector('[data-stage=' + stage + ']');
            if (column.querySelector('.board-more'))
                expand(column);
        });
    }

    function expand(column) {
        column.querySelector('.board-more').hidden = false;
        column.querySelector('.board-show-more').hidden = true;
    }

    function getUrl() {
        var values = new URLSearchParams({ filter: 'true' });
        new FormData(filter).forEach(function (value, name) { values.append(name, value); });
        return '/tasks/board?' + values;
    }

    // Gets the board again, as it is now
    async function refresh(isQuiet) {
        var current = ++version;
        var url = getUrl();
        try {
            var response = await fetch(url);
            if (!response.ok || response.redirected)
                throw new Error();
            var page = new DOMParser().parseFromString(await response.text(), 'text/html');
            if (current !== version)
                return; // There is a newer one
            var left = document.getElementById('board').scrollLeft;
            var typed = getTyped();
            getResults().replaceWith(page.getElementById('board-results'));
            if (typed)
                openForm(typed);
            document.getElementById('board').scrollLeft = left;
            history.replaceState(null, '', url);
            show();
        } catch {
            if (current === version && !isQuiet)
                alert('The board could not be loaded. Reload the page to try again.');
        }
    }

    // ---- Adding
    function getForm() { return document.getElementById('board-add'); }

    // What is in the form, because the board can be replaced while someone types. Null when it is closed.
    function getTyped() {
        var form = getForm();
        var titles = form.elements.titles;
        return form.hidden ? null : {
            stage: form.closest('.board-column').dataset.stage, titles: titles.value, projectId: form.elements.projectId.value,
            hasFocus: form.contains(document.activeElement), start: titles.selectionStart, end: titles.selectionEnd
        };
    }

    function openForm(typed) {
        var form = getForm();
        getResults().querySelector('[data-stage=' + typed.stage + '] .board-heading').after(form);
        form.hidden = false;
        form.elements.titles.value = typed.titles;
        var select = form.elements.projectId;
        // The filter can have other projects now
        if (Array.from(select.options).some(function (option) { return option.value === typed.projectId; }))
            select.value = typed.projectId;
        if (typed.hasFocus) {
            form.elements.titles.focus({ preventScroll: true });
            form.elements.titles.setSelectionRange(typed.start, typed.end);
        }
    }

    document.addEventListener('click', function (event) {
        var button = event.target.closest('.board-add-open, .board-add-close');
        if (!button)
            return;
        var stage = button.closest('.board-column').dataset.stage;
        if (button.matches('.board-add-close')) {
            closeForm();
            return;
        }
        var form = getForm();
        // What was typed goes along to another column
        openForm({ stage: stage, titles: form.elements.titles.value, projectId: form.elements.projectId.value, hasFocus: true, start: form.elements.titles.value.length, end: form.elements.titles.value.length });
    });

    function closeForm() {
        var form = getForm();
        var button = form.closest('.board-column').querySelector('.board-add-open');
        form.reset();
        form.hidden = true;
        button.focus({ preventScroll: true });
    }

    // On a phone, Enter only starts another line: there is no Shift+Enter
    var hasKeyboard = matchMedia('(pointer: fine)').matches;
    document.addEventListener('keydown', function (event) {
        var form = event.target.closest && event.target.closest('#board-add');
        if (!form || event.isComposing)
            return;
        if (event.key === 'Escape') {
            closeForm();
        } else if (event.key === 'Enter' && !event.shiftKey && hasKeyboard && event.target === form.elements.titles) {
            event.preventDefault();
            form.requestSubmit();
        }
    });

    document.addEventListener('submit', function (event) {
        var form = event.target;
        if (form.id !== 'board-add')
            return;
        event.preventDefault();
        if (!form.elements.titles.value.trim())
            return;
        var titles = form.elements.titles.value;
        change('add', {
            stage: form.closest('.board-column').dataset.stage, titles: titles, projectId: form.elements.projectId.value, tags: form.elements.tags.value
        }, function (result) {
            // Ready for the next one, unless someone began to type it already
            var field = getForm().elements.titles;
            field.value = field.value.startsWith(titles) ? field.value.slice(titles.length) : field.value;
            return 'Added' + (result.tags.length ? ' with the tag' + (result.tags.length > 1 ? 's ' : ' ') + result.tags.join(', ') : '') + '.';
        });
    });

    // ---- Filter
    filter.addEventListener('submit', function (event) { event.preventDefault(); });
    filter.addEventListener('change', function (event) {
        if (event.target.type === 'checkbox')
            refresh();
    });
    filter.querySelectorAll('.board-choices').forEach(function (menu) {
        // More than one can be chosen, so it stays open
        menu.addEventListener('click', function (event) { event.stopPropagation(); });
        var find = menu.querySelector('input[type=search]');
        if (find)
            find.addEventListener('input', function () {
                var text = find.value.trim().toLowerCase();
                menu.querySelectorAll('.dropdown-item').forEach(function (item) { item.hidden = !item.querySelector('span').textContent.toLowerCase().includes(text); });
            });
    });

    // ---- Moving
    function showMessage(text, undoId) {
        message.replaceChildren();
        document.body.classList.toggle('has-board-message', !!text);
        if (!text)
            return;
        var box = document.createElement('div');
        box.className = 'alert alert-secondary shadow mb-0 py-2';
        box.append(text);
        if (undoId) {
            var button = document.createElement('button');
            button.type = 'button';
            button.className = 'btn btn-default btn-sm ms-3';
            button.textContent = 'Undo';
            button.addEventListener('click', function () { change('undo', { undoId: undoId }, 'Moved back.'); });
            box.append(button);
        }
        message.append(box);
    }

    var ERRORS = {
        add: ['The task could not be added. ', 'Its project was deleted.'],
        move: ['The task could not be moved. ', 'The task was deleted.'],
        undo: ['The task could not be moved back. ', 'It is too long ago.']
    };
    var isChanging = false;
    // text: what to tell when it worked, or a function that gives it
    async function change(action, values, text) {
        if (isChanging)
            return;
        isChanging = true;
        var error;
        try {
            var response = await postForm('/tasks/board/' + action, Object.assign({ timeZone: getTimeZone() }, values));
            if (response.redirected)
                error = 'You are signed out. Sign in again, then try again.';
            else if (response.status === 404)
                error = ERRORS[action][1];
            else if (response.status === 403)
                error = await response.text();
            else if (!response.ok)
                error = 'Something went wrong on the server.';
            else {
                var result = await response.json();
                showMenuCount('Tasks', result.taskCount);
                showMessage(typeof text === 'function' ? text(result) : text, result.undoId);
                projectTasks.showReward(result.hasEarnedReward);
            }
        } catch {
            error = 'The server could not be reached.';
        }
        isChanging = false;
        if (error)
            alert(ERRORS[action][0] + error);
        // Also after an error, to put it back
        await refresh();
    }

    async function move(card, stage) {
        var id = card.dataset.taskId;
        var column = getResults().querySelector('[data-stage=' + stage + ']');
        if (isChanging || card.closest('.board-column') === column)
            return;
        // It gets its real place in the column in a moment
        column.querySelector('.board-heading').after(card);
        await change('move', { id: id, stage: stage }, 'Moved to ' + NAMES[stage] + '.');
        return id;
    }

    document.addEventListener('change', async function (event) {
        if (!event.target.matches('.board-move select'))
            return;
        var select = event.target;
        if (isChanging) {
            select.value = select.closest('.board-column').dataset.stage;
            return;
        }
        var id = await move(select.closest('.board-card'), select.value);
        var moved = getResults().querySelector('[data-task-id="' + id + '"] select');
        if (moved)
            moved.focus({ preventScroll: true });
    });

    document.addEventListener('click', function (event) {
        var button = event.target.closest('.board-show-more');
        if (!button)
            return;
        var column = button.closest('.board-column');
        expanded.add(column.dataset.stage);
        expand(column);
    });

    function showTarget(column) {
        document.querySelectorAll('.board-column.is-target').forEach(function (other) { other.classList.toggle('is-target', other === column); });
        if (column)
            column.classList.add('is-target');
    }

    document.addEventListener('dragstart', function (event) {
        dragged = event.target.closest && event.target.closest('.board-card');
        if (!dragged)
            return;
        event.dataTransfer.effectAllowed = 'move';
        event.dataTransfer.setData('text/plain', dragged.querySelector('.board-title').textContent); // Firefox needs something
        dragged.classList.add('is-dragged');
    });
    document.addEventListener('dragover', function (event) {
        if (!dragged)
            return;
        var column = event.target.closest('.board-column');
        showTarget(column);
        if (column)
            event.preventDefault(); // It can be dropped here
    });
    document.addEventListener('drop', function (event) {
        var column = dragged && event.target.closest('.board-column');
        if (!column)
            return;
        event.preventDefault();
        move(dragged, column.dataset.stage);
    });
    document.addEventListener('dragend', function () {
        if (dragged)
            dragged.classList.remove('is-dragged');
        dragged = null;
        showTarget(null);
    });

    // Something can be changed on another page in the meantime
    document.addEventListener('visibilitychange', function () {
        if (!document.hidden && !isChanging && !dragged)
            refresh(true); // Nobody asked for it, so without a message when it fails
    });

    show();
})();
