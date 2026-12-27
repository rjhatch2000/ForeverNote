// Checks items of checklists off. They stay on the page until it is loaded again, so a mistake is easy to undo.
document.addEventListener('change', async function (event) {
    var box = event.target;
    if (!box.matches('.task-item input'))
        return;

    var isDone = box.checked;
    var error;
    box.disabled = true; // One change at a time
    try {
        var response = await postForm('/tasks/setdone', {
            noteId: box.dataset.noteId, index: box.dataset.index, text: box.dataset.text, isDone: isDone
        });
        if (response.redirected)
            error = 'You are signed out. Sign in again, then try again.';
        else if (response.status === 404)
            error = 'The note was deleted.';
        else if (response.status === 409)
            error = 'The note was changed, and this item is not in it anymore. Reload the page to see what is.';
        else if (!response.ok)
            error = 'Something went wrong on the server.';
        else
            showMenuCount('Tasks', (await response.json()).taskCount);
    } catch {
        error = 'The server could not be reached.';
    }
    box.disabled = false;
    box.focus({ preventScroll: true });
    if (error) {
        box.checked = !isDone;
        alert('The item could not be changed. ' + error);
    }
});

// The browser kept the page as it was when it was left, but the notes may have changed since
window.addEventListener('pageshow', function (event) {
    if (event.persisted)
        location.reload();
});
