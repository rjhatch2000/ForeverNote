// Checks tasks and items of checklists off. They stay on the page until it is loaded again, so a mistake is easy to undo.
(function () {
    function showDue(item, due) {
        var button = item.querySelector('.task-due');
        ['late', 'today', 'later'].forEach(function (state) {
            button.classList.toggle('due-' + state, state === dueDates.getState(due));
        });
        button.querySelector('span').textContent = dueDates.format(due);
        if (item.dataset.repeat)
            button.title = dueDates.formatRepeat(item.dataset.repeat);
    }

    // Shows the dates, and puts a title above the late ones, the ones for today, and the rest
    var titles = { late: 'Overdue', today: 'Today', later: 'Upcoming' };
    var lastState;
    document.querySelectorAll('.task-item').forEach(function (item) {
        var due = item.dataset.due;
        if (!due)
            return;
        var state = dueDates.getState(due);
        var list = item.closest('[data-due-only]'); // On the Home page
        if (list && state === 'later') {
            item.remove();
            return;
        }
        if (list)
            list.classList.remove('d-none');
        showDue(item, due);
        if (state !== lastState && item.closest('#dated-tasks, #due-tasks')) {
            var title = document.createElement('div');
            title.className = 'list-group-item py-2 fw-bold task-title due-' + state;
            title.textContent = titles[state];
            item.before(title);
            lastState = state;
        }
    });

    function showDone(taskId, isDone, noteVersion) {
        document.querySelectorAll('.task-item[data-task-id="' + taskId + '"] input[type=checkbox]').forEach(function (box) { box.checked = isDone; });
        var daily = document.getElementById('daily-tasks');
        if (daily)
            daily.querySelector('.daily-done').textContent = daily.querySelectorAll('.task-item input:checked').length;
        if (noteVersion)
            noteEditor.setTaskDone(taskId, isDone, noteVersion);
    }

    // Until the next task is checked or unchecked
    function showReward(isEarned) {
        var message = document.getElementById('reward-message');
        if (!message) {
            message = document.createElement('div');
            message.id = 'reward-message';
            message.setAttribute('role', 'status');
            document.body.append(message);
        }
        message.innerHTML = isEarned ? '<div class="alert alert-success shadow mb-0"><i class="fas fa-gift me-2"></i>You earned a reward! <a href="/tasks/rewards" class="ms-1">Choose one</a></div>' : '';
    }

    // For the lines of notes that became tasks
    window.projectTasks = {
        showReward: showReward,
        setDone: function (taskId, isDone) { return change({ dataset: { taskId: taskId } }, 'setdone', { isDone: isDone }); },
        show: function (parent) {
            parent.querySelectorAll('.task-item').forEach(function (item) {
                if (item.dataset.due)
                    showDue(item, item.dataset.due);
            });
        }
    };

    // Returns whether it is done
    async function change(item, action, values) {
        // A line in the text of the note that is open can stand for this task. The editor does it between two saves.
        if (item.dataset.taskId && window.noteEditor && noteEditor.hasTask(item.dataset.taskId)) {
            var result;
            if (!await noteEditor.hold(async function () { result = await send(item, action, Object.assign({ noteId: noteEditor.noteId }, values)); })) {
                alert('The task could not be changed, because the changes in the note are not saved.');
                return false;
            }
            return result;
        }
        return send(item, action, values);
    }

    async function send(item, action, values) {
        var isTask = !!item.dataset.taskId; // Of a project, not in a note
        var editor = !isTask && window.noteEditor && noteEditor.noteId === item.dataset.noteId && noteEditor;
        // Otherwise the editor and this change don't know of each other
        if (editor && !await editor.save()) {
            alert('The item could not be changed, because the changes in its note are not saved.');
            return false;
        }

        var error;
        try {
            var response = await postForm((isTask ? '/projects/tasks/' : '/tasks/') + action, Object.assign(isTask ? { id: item.dataset.taskId, timeZone: getTimeZone() } : {
                noteId: item.dataset.noteId, index: item.dataset.index, text: item.dataset.text
            }, values));
            if (response.redirected)
                error = 'You are signed out. Sign in again, then try again.';
            else if (response.status === 404)
                error = isTask ? 'The task was deleted.' : 'The note was deleted.';
            else if (response.status === 403)
                error = await response.text();
            else if (response.status === 409)
                error = 'The note was changed, and this item is not in it anymore. Reload the page to see what is.';
            else if (!response.ok)
                error = 'Something went wrong on the server.';
            else {
                var result = await response.json();
                showMenuCount('Tasks', result.taskCount);
                if (isTask && action === 'setdone')
                    showDone(item.dataset.taskId, values.isDone, result.noteVersion);
                if (isTask && action === 'setdone') {
                    showReward(result.hasEarnedReward);
                    document.dispatchEvent(new Event('task-done'));
                }
                // The page of a project shows how far it is. The projects inside it have a progress too.
                var progress = document.querySelector('#project-progress .project-progress');
                if (progress && result.progress) {
                    progress.textContent = result.progress;
                    var bar = document.querySelector('#project-progress .progress-bar');
                    if (bar)
                        bar.style.width = result.percent + '%';
                }
            }
        } catch {
            error = 'The server could not be reached.';
        }
        if (error)
            alert('The item could not be changed. ' + error);
        else if (editor)
            editor.reload();
        return !error;
    }

    document.addEventListener('change', async function (event) {
        var box = event.target;
        var item = box.closest('.task-item');
        if (!item)
            return;
        box.disabled = true; // One change at a time
        if (item.dataset.repeat) {
            // It isn't checked in the note, but gets its next date. Unchecking it here brings the old date back.
            var date = box.checked ? dueDates.getNext(item.dataset.due, item.dataset.repeat) : item.dataset;
            if (await change(item, 'setdue', { dueOn: date.due, repeat: date.repeat })) {
                showDue(item, date.due);
                var button = item.querySelector('.task-due');
                button.disabled = box.checked;
                if (box.checked)
                    button.querySelector('span').prepend('Next: ');
            } else {
                box.checked = !box.checked;
            }
        } else if (!await change(item, 'setdone', { isDone: box.checked })) {
            box.checked = !box.checked;
        }
        box.disabled = false;
        box.focus({ preventScroll: true });
    });

    document.addEventListener('click', async function (event) {
        var button = event.target.closest('.task-due');
        if (!button)
            return;
        event.preventDefault(); // It is in the label of the box
        var item = button.closest('.task-item');
        var chosen = await dueDates.pick(button.getBoundingClientRect(), item.dataset.due, item.dataset.repeat, !!item.dataset.taskId);
        if (!chosen) {
            button.focus({ preventScroll: true });
            return;
        }
        button.disabled = true;
        // The item moves to another place on the page
        if (await change(item, 'setdue', { dueOn: chosen.due, repeat: chosen.repeat })) {
            if (window.noteEditor)
                await noteEditor.save();
            location.reload();
        }
        button.disabled = false;
    });

    async function reload() {
        if (!window.noteEditor || await noteEditor.save())
            location.reload();
    }

    document.addEventListener('click', async function (event) {
        var button = event.target.closest('.task-stop-waiting');
        if (!button)
            return;
        button.disabled = true;
        // It can move to another place on the page
        if (await change(button.closest('.task-item'), 'stopwaiting', {}))
            await reload();
        button.disabled = false;
    });

    // The order of the daily tasks
    document.addEventListener('click', async function (event) {
        var button = event.target.closest('.task-move');
        if (!button)
            return;
        var item = button.closest('.task-item');
        var isUp = !!button.dataset.isUp;
        var other = isUp ? item.previousElementSibling : item.nextElementSibling;
        if (!other)
            return;
        button.disabled = true;
        var isMoved = false;
        try {
            var response = await postForm('/projects/tasks/movedaily', { id: item.dataset.taskId, otherId: other.dataset.taskId });
            isMoved = response.ok && !response.redirected;
        } catch {
            // The same message
        }
        button.disabled = false;
        if (isMoved)
            other[isUp ? 'before' : 'after'](item);
        else
            alert('The task could not be moved. Reload the page and try again.');
        button.focus({ preventScroll: true });
    });

    // A page that is still open the next morning has the daily tasks of yesterday
    var openedOn = new Date().toDateString();
    document.addEventListener('visibilitychange', function () {
        if (document.hidden || !document.querySelector('.task-item') || new Date().toDateString() === openedOn)
            return;
        // Not while something is typed that isn't saved. The editor saves its own text.
        var isTyped = Array.from(document.querySelectorAll('.app-content input[type=text], .app-content textarea')).some(function (field) {
            return !field.closest('.note-editor, #scratchpad') && field.value !== field.defaultValue;
        });
        if (!isTyped)
            reload();
    });

    // The browser kept the page as it was when it was left, but the notes may have changed since
    window.addEventListener('pageshow', function (event) {
        if (event.persisted)
            location.reload();
    });
})();
