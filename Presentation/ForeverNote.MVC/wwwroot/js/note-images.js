// Adds and removes the images of the note on the page, without touching text that isn't saved yet.
(function () {
    var section = document.getElementById('note-images');
    var maxMegabytes = Number(section.dataset.maxMegabytes);
    var list = section.querySelector('.image-list');
    var error = section.querySelector('.image-error');
    var input = document.getElementById('note-images-input');
    var button = section.querySelector('.image-add');
    var buttonText = button.querySelector('span');
    var url = '/notes/images/' + section.dataset.noteId;
    var queue = Promise.resolve();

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
        list.innerHTML = await response.text();
    }

    function showError(message) {
        var line = document.createElement('div');
        line.textContent = message;
        error.append(line);
    }

    // One at a time, in the order they were added
    function add(files) {
        error.textContent = '';
        Array.from(files).forEach(function (file) {
            queue = queue.then(async function () {
                buttonText.textContent = 'Adding...';
                try {
                    if (file.size > maxMegabytes * 1024 * 1024)
                        throw new Error('The file is larger than ' + maxMegabytes + ' MB.');
                    var body = new FormData();
                    body.append('file', file);
                    await post(url, body);
                } catch (e) {
                    showError(file.name + ': ' + e.message);
                }
                buttonText.textContent = 'Add Images';
            });
        });
    }

    // The rest is for note-files.js
    function addDropped(files) {
        var isImage = function (file) { return input.accept.split(',').includes(file.type); };
        var others = Array.from(files).filter(function (x) { return !isImage(x); });
        add(Array.from(files).filter(isImage));
        if (others.length > 0)
            document.dispatchEvent(new CustomEvent('note-files-added', { detail: others }));
    }

    button.addEventListener('click', function () { input.click(); });
    input.addEventListener('change', function () {
        add(input.files);
        input.value = '';
    });

    list.addEventListener('click', function (event) {
        var remove = event.target.closest('button');
        if (!remove || !confirm('Remove this image? This cannot be undone.'))
            return;
        error.textContent = '';
        var pictureId = remove.closest('[data-picture-id]').dataset.pictureId;
        queue = queue.then(function () { return post(url + '/' + pictureId + '/remove'); })
            .catch(function (e) { showError(e.message); });
    });

    // Anywhere on the page: otherwise the browser would open the file and lose the text that isn't saved
    document.addEventListener('dragover', function (event) {
        if (event.dataTransfer.types.includes('Files'))
            event.preventDefault();
    });
    document.addEventListener('drop', function (event) {
        if (event.dataTransfer.files.length === 0)
            return;
        event.preventDefault();
        addDropped(event.dataTransfer.files);
    });

    document.addEventListener('paste', function (event) {
        // Office copies text as a picture too; then the text is what counts
        if (event.clipboardData.files.length === 0 || event.clipboardData.types.includes('text/plain') || event.target.closest('.modal'))
            return;
        event.preventDefault();
        addDropped(event.clipboardData.files);
    });
})();
