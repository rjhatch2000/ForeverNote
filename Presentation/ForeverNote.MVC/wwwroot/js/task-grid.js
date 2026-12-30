// The table with tasks: every cell saves by itself, and the selected tasks can be changed together
(function () {
    var table = document.getElementById('task-grid');
    var body = table.tBodies[0];
    var more = document.getElementById('grid-more');
    var bar = document.getElementById('grid-change');
    var barField = document.getElementById('grid-change-field');
    var selectShown = document.getElementById('grid-select-shown');
    var selectAll = document.getElementById('grid-select-all');
    var message = document.getElementById('grid-message');
    var undo = document.getElementById('grid-undo');
    var ids = table.dataset.ids ? table.dataset.ids.split(',') : [];
    var selected = new Set(); // Also of rows that aren't loaded yet
    var saves = Promise.resolve(); // One at a time, in the order in which they were made

    // ---- Values of cells
    function get(cell) {
        var unit = cell.querySelector('.grid-unit');
        if (unit)
            return !unit.value || unit.value === 'on' ? unit.value : cell.querySelector('.grid-count').value + unit.value;
        var control = cell.querySelector('input, select');
        return control.type === 'checkbox' ? String(control.checked) : control.value;
    }

    function getControls(cell) { return cell.querySelectorAll('input, select'); }

    function showCount(cell) {
        var unit = cell.querySelector('.grid-unit');
        if (unit)
            cell.querySelector('.grid-count').hidden = !unit.value || unit.value === 'on';
    }

    function getState(cell) {
        return Array.from(getControls(cell), function (control) {
            var option = control.selectedOptions && control.selectedOptions[0];
            return { value: control.value, checked: control.checked, disabled: control.disabled, title: control.title, text: option && option.textContent };
        });
    }

    function setState(cell, state) {
        getControls(cell).forEach(function (control, i) {
            if (control.tagName === 'SELECT') {
                // The one for daily tasks has the days, like "Mon, Wed"
                var daily = control.querySelector('option[value=on]');
                if (daily)
                    daily.textContent = 'Every day';
                var option = Array.from(control.options).find(function (option) { return option.value === state[i].value; });
                if (option)
                    option.textContent = state[i].text;
                else
                    control.add(new Option(state[i].text, state[i].value));
            }
            control.value = state[i].value;
            control.checked = state[i].checked;
            control.disabled = state[i].disabled;
            control.title = state[i].title;
        });
        showCount(cell);
    }

    // What is stored now. While a cell waits to be saved, savedState and savedValue are already the new ones.
    function rememberCell(cell, from) {
        cell.savedValue = get(from);
        cell.savedState = cell.storedState = getState(from);
    }

    function remember(row) {
        row.querySelectorAll('[data-field]').forEach(function (cell) { rememberCell(cell, cell); });
    }

    function restore(cell) { setState(cell, cell.savedState); }

    // A row has only its own project until the others are needed
    function addProjects(event) {
        var select = event.target.closest('.grid-project');
        if (!select || select.dataset.isFull)
            return;
        select.dataset.isFull = 'true';
        var own = select.selectedOptions[0];
        var options = Array.from(document.querySelector('#grid-change [data-field=Project] select').options, function (option) {
            return option.value === own.value ? own : new Option(option.text, option.value);
        });
        // It can be newer than this page
        if (!options.includes(own))
            options.push(own);
        select.replaceChildren.apply(select, options);
        select.value = own.value;
    }
    body.addEventListener('pointerdown', addProjects); // Before the list opens
    body.addEventListener('focusin', addProjects);

    // Takes the stored values over, but not where something else was typed in the meantime
    function update(newRow) {
        var row = body.querySelector('tr[data-task-id="' + newRow.dataset.taskId + '"]');
        if (!row)
            return;
        row.classList.toggle('is-done', newRow.classList.contains('is-done'));
        newRow.querySelectorAll('[data-field]').forEach(function (newCell) {
            var cell = row.querySelector('[data-field="' + newCell.dataset.field + '"]');
            // Its own answer comes later, and this one doesn't know of it
            if (cell.classList.contains('is-saving'))
                return;
            var isChanged = get(cell) !== cell.savedValue;
            rememberCell(cell, newCell);
            if (!isChanged)
                restore(cell);
        });
    }

    // ---- Saving
    function getRowIds(taskIds) {
        var set = new Set(taskIds);
        return Array.from(body.rows, function (row) { return row.dataset.taskId; }).filter(function (id) { return set.has(id); });
    }

    // Returns the new rows. Throws what to tell the user.
    async function post(action, values, isLong) {
        var response;
        try {
            response = await postForm('/tasks/grid/' + action, values, isLong);
        } catch {
            throw new Error('The server could not be reached.');
        }
        if (response.redirected)
            throw new Error('You are signed out. Sign in again in another tab, then try again.');
        if (response.status === 404)
            throw new Error('This can\'t be undone anymore.');
        if (!response.ok)
            throw new Error(response.status === 403 ? await response.text() : response.status === 400 ? 'This value is not possible.' : 'Something went wrong on the server.');
        var parent = document.createElement('table');
        parent.innerHTML = await response.text();
        var rows = parent.tBodies[0];
        if (rows.dataset.taskCount)
            showMenuCount('Tasks', rows.dataset.taskCount);
        return rows;
    }

    function queue(save) {
        var result = saves.then(save);
        saves = result.catch(function () { });
        return result;
    }

    function saveCell(cell) {
        var row = cell.closest('tr');
        var id = row.dataset.taskId;
        var field = cell.dataset.field;
        var value = get(cell);
        // While this one waits, the same as what is stored
        cell.savedValue = value;
        cell.savedState = getState(cell);
        var number = cell.saveNumber = (cell.saveNumber || 0) + 1;
        cell.classList.add('is-saving');
        return queue(async function () {
            try {
                var rows = await post('change', { ids: id, rowIds: id, field: field, value: value, timeZone: getTimeZone() });
                if (!rows.rows.length)
                    throw new Error('The task was deleted.');
                // An answer to an older value would bring that back
                if (cell.saveNumber === number)
                    cell.classList.remove('is-saving');
                else
                    cell.storedState = getState(rows.rows[0].querySelector('[data-field="' + field + '"]'));
                update(rows.rows[0]);
            } catch (e) {
                if (cell.saveNumber === number) {
                    setState(cell, cell.storedState);
                    rememberCell(cell, cell);
                }
                alert('The task could not be changed. ' + e.message);
            }
            if (cell.saveNumber === number)
                cell.classList.remove('is-saving');
        });
    }

    body.addEventListener('change', function (event) {
        var cell = event.target.closest('[data-field]');
        if (!cell)
            return;
        showCount(cell);
        if (Array.from(getControls(cell)).some(function (control) { return !control.hidden && !control.checkValidity(); }) || (cell.dataset.field === 'Title' && !get(cell).trim()))
            restore(cell);
        else if (get(cell) !== cell.savedValue)
            saveCell(cell);
    });

    // Enter goes to the same cell of the next row, like in a spreadsheet
    body.addEventListener('keydown', function (event) {
        var cell = event.target.closest('[data-field]');
        if (!cell || event.isComposing || !event.target.matches('input:not([type=checkbox])'))
            return;
        if (event.key === 'Enter') {
            event.preventDefault();
            var row = cell.closest('tr');
            var next = event.shiftKey ? row.previousElementSibling : row.nextElementSibling;
            var control = next && next.querySelector('[data-field="' + cell.dataset.field + '"] input:not([hidden])');
            event.target.blur(); // Saves it
            if (control && !control.disabled) {
                control.focus();
                if (control.type === 'text')
                    control.select();
            }
        } else if (event.key === 'Escape') {
            restore(cell);
        }
    });

    // ---- Selecting
    function format(count) { return count.toLocaleString() + (count === 1 ? ' task' : ' tasks'); }

    function showSelected() {
        var shown = 0;
        Array.from(body.rows).forEach(function (row) {
            var isSelected = selected.has(row.dataset.taskId);
            row.querySelector('.grid-select').checked = isSelected;
            row.classList.toggle('is-selected', isSelected);
            shown += isSelected;
        });
        selectShown.checked = shown > 0 && shown === body.rows.length;
        selectShown.indeterminate = shown > 0 && shown < body.rows.length;
        selectAll.hidden = !selectShown.checked || selected.size === ids.length;
        selectAll.textContent = 'Select all ' + ids.length.toLocaleString();
        document.getElementById('grid-count').textContent = format(ids.length);
        document.getElementById('grid-selected').textContent = selected.size ? ', ' + selected.size.toLocaleString() + ' selected' : '';
        bar.hidden = !selected.size;
    }

    var lastBox;
    body.addEventListener('click', function (event) {
        var box = event.target.closest('.grid-select');
        if (!box)
            return;
        // With Shift, also all rows from the last one that was clicked
        var boxes = Array.from(body.querySelectorAll('.grid-select'));
        var from = event.shiftKey && lastBox ? boxes.indexOf(lastBox) : -1;
        var to = boxes.indexOf(box);
        (from < 0 ? [box] : boxes.slice(Math.min(from, to), Math.max(from, to) + 1)).forEach(function (other) {
            selected[box.checked ? 'add' : 'delete'](other.closest('tr').dataset.taskId);
        });
        lastBox = box;
        showSelected();
    });
    selectShown.addEventListener('change', function () {
        if (selectShown.checked)
            Array.from(body.rows).forEach(function (row) { selected.add(row.dataset.taskId); });
        else
            selected.clear();
        showSelected();
    });
    selectAll.addEventListener('click', function () {
        selected = new Set(ids);
        showSelected();
    });

    // ---- Changing the selected ones
    function getNewValue() { return bar.querySelector('.grid-new-value:not([hidden])'); }

    barField.addEventListener('change', function () {
        bar.querySelectorAll('.grid-new-value').forEach(function (cell) { cell.hidden = cell.dataset.field !== barField.value; });
        bar.querySelector('[type=submit]').hidden = !barField.value;
    });
    bar.addEventListener('change', function (event) {
        var cell = event.target.closest('.grid-new-value');
        if (cell)
            showCount(cell);
    });

    function showMessage(rows) {
        message.textContent = rows.dataset.message;
        undo.hidden = !rows.dataset.undoId;
        undo.dataset.undoId = rows.dataset.undoId || '';
    }

    async function changeSelected(field, value) {
        var taskIds = Array.from(selected);
        bar.querySelectorAll('button').forEach(function (button) { button.disabled = true; });
        await queue(async function () {
            try {
                var rows = await post('change', {
                    ids: taskIds.join(','), rowIds: getRowIds(taskIds).join(','), field: field, value: value, timeZone: getTimeZone()
                }, true);
                Array.from(rows.rows).forEach(update);
                if (field === 'Deleted') {
                    ids = ids.filter(function (id) { return !selected.has(id); });
                    Array.from(body.rows).forEach(function (row) {
                        if (selected.has(row.dataset.taskId))
                            row.remove();
                    });
                    selected.clear();
                    loadMore();
                }
                undo.dataset.isDeleted = field === 'Deleted' ? 'true' : '';
                showMessage(rows);
            } catch (e) {
                alert('The tasks could not be changed. ' + e.message);
            }
        });
        bar.querySelectorAll('button').forEach(function (button) { button.disabled = false; });
        showSelected();
    }

    bar.addEventListener('submit', function (event) {
        event.preventDefault();
        var cell = getNewValue();
        if (cell)
            changeSelected(cell.dataset.field, get(cell));
    });
    document.getElementById('grid-delete').addEventListener('click', function () {
        if (confirm('Move ' + format(selected.size) + ' to the trash?'))
            changeSelected('Deleted', 'true');
    });
    undo.addEventListener('click', async function () {
        undo.disabled = true;
        await queue(async function () {
            try {
                var rows = await post('undo', { undoId: undo.dataset.undoId, rowIds: getRowIds(ids).join(',') }, true);
                if (undo.dataset.isDeleted) {
                    location.reload(); // For their places in the table
                    return;
                }
                Array.from(rows.rows).forEach(update);
                showMessage(rows);
            } catch (e) {
                alert('The change could not be undone. ' + e.message);
            }
        });
        undo.disabled = false;
    });

    // ---- More rows when the end comes in sight
    var isLoading = false, isNearEnd = false;
    async function loadMore() {
        var next = ids.slice(body.rows.length, body.rows.length + 100);
        more.hidden = !next.length;
        if (isLoading || !isNearEnd || !next.length)
            return;
        isLoading = true;
        try {
            var rows = Array.from((await post('rows', { ids: next.join(',') })).rows);
            // Some can be deleted on another page
            var found = new Set(rows.map(function (row) { return row.dataset.taskId; }));
            var isGone = function (id) { return next.includes(id) && !found.has(id); };
            next.filter(isGone).forEach(function (id) { selected.delete(id); });
            ids = ids.filter(function (id) { return !isGone(id); });
            rows.forEach(function (row) {
                body.append(row);
                remember(row);
            });
            showSelected();
            isLoading = false;
            // The end can still be in sight
            observer.unobserve(more);
            observer.observe(more);
            more.hidden = body.rows.length >= ids.length;
        } catch (e) {
            more.textContent = 'The other tasks could not be loaded. ' + e.message + ' Reload the page to try again.';
        }
    }
    var observer = new IntersectionObserver(function (entries) {
        isNearEnd = entries[entries.length - 1].isIntersecting;
        loadMore();
    }, { rootMargin: '600px' });
    observer.observe(more);

    // ---- Filter
    var filter = document.getElementById('grid-filter');
    filter.addEventListener('change', function () { filter.requestSubmit(); });

    Array.from(body.rows).forEach(remember);
    window.addEventListener('pageshow', function (event) {
        if (event.persisted)
            location.reload();
    });
})();
