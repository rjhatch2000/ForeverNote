// Keeps, puts off or deletes the old tasks of the weekly review. They stay on the page, to undo a mistake.
(function () {
    async function post(action, values) {
        var response;
        try {
            response = await postForm('/tasks/grid/' + action, values);
        } catch {
            throw new Error('The server could not be reached.');
        }
        if (response.redirected)
            throw new Error('You are signed out. Sign in again in another tab, then try again.');
        if (!response.ok)
            throw new Error(response.status === 403 ? await response.text() : response.status === 404 ? 'This can\'t be undone anymore.' : 'Something went wrong on the server.');
        var parent = document.createElement('table');
        parent.innerHTML = await response.text();
        var result = parent.tBodies[0].dataset;
        showMenuCount('Tasks', result.taskCount);
        return result;
    }

    document.addEventListener('click', async function (event) {
        var button = event.target.closest('.task-review button');
        if (!button)
            return;
        var item = button.closest('.task-item');
        var parent = button.closest('.task-review');
        var choices = parent.querySelector('.task-review-choices');
        var answer = parent.querySelector('.task-review-answer');
        var undo = answer.querySelector('button');
        button.disabled = true;
        try {
            if (button === undo) {
                await post('undo', { undoId: undo.dataset.undoId });
            } else {
                var result = await post('change', { ids: item.dataset.taskId, field: button.dataset.field, value: button.dataset.value, timeZone: getTimeZone() });
                undo.dataset.undoId = result.undoId;
                undo.hidden = button.dataset.field === 'Reviewed'; // Nothing to undo
                answer.querySelector('span').textContent = button.dataset.answer;
            }
            var isAnswered = button !== undo;
            choices.hidden = isAnswered;
            answer.hidden = !isAnswered;
            var isDeleted = isAnswered && button.dataset.field === 'Deleted';
            item.querySelectorAll('input[type=checkbox], .task-due').forEach(function (control) { control.disabled = isDeleted; });
        } catch (e) {
            alert('The task could not be changed. ' + e.message);
        }
        button.disabled = false;
    });
})();
