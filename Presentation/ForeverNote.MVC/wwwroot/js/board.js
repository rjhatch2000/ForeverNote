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
            getResults().replaceWith(page.getElementById('board-results'));
            document.getElementById('board').scrollLeft = left;
            history.replaceState(null, '', url);
            show();
        } catch {
            if (current === version && !isQuiet)
                alert('The board could not be loaded. Reload the page to try again.');
        }
    }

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
            button.className = 'btn btn-default btn-sm ml-3';
            button.textContent = 'Undo';
            button.addEventListener('click', function () { change('undo', { undoId: undoId }, 'Moved back.'); });
            box.append(button);
        }
        message.append(box);
    }

    var isChanging = false;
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
                error = action === 'undo' ? 'It is too long ago.' : 'The task was deleted.';
            else if (!response.ok)
                error = 'Something went wrong on the server.';
            else {
                var result = await response.json();
                showMenuCount('Tasks', result.taskCount);
                showMessage(text, result.undoId);
                projectTasks.showReward(result.hasEarnedReward);
            }
        } catch {
            error = 'The server could not be reached.';
        }
        isChanging = false;
        if (error)
            alert((action === 'undo' ? 'The task could not be moved back. ' : 'The task could not be moved. ') + error);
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
