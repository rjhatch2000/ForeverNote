// Adding tasks to a project
(function () {
    var form = document.getElementById('add-tasks');
    var titles = form.querySelector('textarea');
    // On a phone, Enter only starts another line: there is no Shift+Enter
    var hasKeyboard = matchMedia('(pointer: fine)').matches;
    document.getElementById('add-tasks-hint').hidden = !hasKeyboard;

    titles.addEventListener('keydown', function (event) {
        if (event.key !== 'Enter' || event.shiftKey || event.isComposing || !hasKeyboard)
            return;
        event.preventDefault();
        if (titles.value.trim())
            form.requestSubmit();
    });
    form.addEventListener('submit', function () { form.querySelector('[type=submit]').disabled = true; });
    window.addEventListener('pageshow', function () { form.querySelector('[type=submit]').disabled = false; });

    // Ready for the next one
    if (location.hash === '#add-tasks') {
        titles.focus();
        history.replaceState(null, '', location.pathname);
    }
})();
