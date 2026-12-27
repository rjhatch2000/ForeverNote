// Adds, plays and removes the files of the note on the page.
(function () {
    var section = document.getElementById('note-files');

    // These events don't bubble, so this needs the capture phase
    section.addEventListener('error', function (event) {
        if (!event.target.matches('audio, video'))
            return;
        event.target.hidden = true;
        event.target.classList.add('d-none');
        event.target.closest('.note-file').querySelector('.file-unplayable').hidden = false;
    }, true);

    // In the trash nothing can be changed
    var button = section.querySelector('.file-add');
    if (!button)
        return;

    var maxMegabytes = Number(section.dataset.maxMegabytes);
    var list = section.querySelector('.file-list');
    var error = section.querySelector('.file-error');
    var input = document.getElementById('note-files-input');
    var buttonText = button.querySelector('span');
    var url = '/notes/files/' + section.dataset.noteId;
    var queue = Promise.resolve();
    var waiting = 0;

    async function post(address, body) {
        var response;
        try {
            response = await fetch(address, {
                method: 'POST',
                headers: { 'X-CSRF-TOKEN': section.closest('form').querySelector('[name=__RequestVerificationToken]').value },
                body: body
            });
        } catch {
            throw new Error('The server could not be reached.');
        }
        if (response.redirected)
            throw new Error('You are signed out. Sign in again in another tab, then try again.');
        if (!response.ok)
            throw new Error((response.status === 400 || response.status === 404) && await response.text() || 'Something went wrong on the server.');
        return response.text();
    }

    function showError(message) {
        var line = document.createElement('div');
        line.textContent = message;
        error.append(line);
    }

    // Only what is new, so something that is playing goes on
    function update(html) {
        var content = document.createElement('div');
        content.innerHTML = html;
        content.querySelectorAll('[data-file-id]').forEach(function (file) {
            if (!list.querySelector('[data-file-id="' + file.dataset.fileId + '"]'))
                list.append(file);
        });
    }

    // One at a time, in the order they were added
    function add(files) {
        error.textContent = '';
        Array.from(files).forEach(function (file) {
            waiting++;
            queue = queue.then(async function () {
                buttonText.textContent = 'Adding ' + (waiting > 1 ? waiting + ' files...' : 'the file...');
                try {
                    if (file.size > maxMegabytes * 1024 * 1024)
                        throw new Error('The file is larger than ' + maxMegabytes + ' MB.');
                    try {
                        await file.slice(0, 1).arrayBuffer();
                    } catch {
                        throw new Error('It can\'t be read. For a folder, make a ZIP file of it first.');
                    }
                    var body = new FormData();
                    body.append('file', file);
                    update(await post(url, body));
                } catch (e) {
                    showError(file.name + ': ' + e.message);
                }
                waiting--;
                if (!waiting)
                    buttonText.textContent = 'Add Files';
            });
        });
    }

    button.addEventListener('click', function () { input.click(); });
    input.addEventListener('change', function () {
        add(input.files);
        input.value = '';
    });
    // From note-images.js: what was dropped or pasted, and isn't an image
    document.addEventListener('note-files-added', function (event) { add(event.detail); });

    list.addEventListener('click', async function (event) {
        var remove = event.target.closest('.file-remove');
        if (!remove || !confirm('Remove this file? This cannot be undone.'))
            return;
        error.textContent = '';
        var file = remove.closest('[data-file-id]');
        try {
            await post(url + '/' + file.dataset.fileId + '/remove');
            file.remove();
        } catch (e) {
            showError(e.message);
        }
    });

    window.addEventListener('beforeunload', function (event) {
        if (waiting)
            event.preventDefault();
    });
})();
