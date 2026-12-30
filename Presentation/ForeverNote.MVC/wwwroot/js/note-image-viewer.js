// Shows the images of the note large, and saves their titles and descriptions while they are typed.
(function () {
    var SAVE_DELAY = 1000;

    var viewer = document.getElementById('note-image-viewer');
    var url = '/notes/images/' + viewer.dataset.noteId;
    var image = viewer.querySelector('.viewer-image');
    var original = viewer.querySelector('.viewer-original');
    var position = viewer.querySelector('.viewer-position');
    var previous = viewer.querySelector('.viewer-previous');
    var next = viewer.querySelector('.viewer-next');
    var title = viewer.querySelector('.viewer-title');
    var description = viewer.querySelector('.viewer-description');
    var status = viewer.querySelector('.viewer-status'); // Not in the trash, where nothing can be changed

    var pictureId; // The one that is shown
    var drafts = {}; // Texts by picture that aren't saved yet
    var queue = Promise.resolve();
    var timer;

    function getImages() {
        return Array.from(document.querySelectorAll('.note-image'));
    }

    function find(id) {
        return getImages().find(function (x) { return x.dataset.pictureId === id; });
    }

    function show(item) {
        var images = getImages();
        var index = images.indexOf(item);
        pictureId = item.dataset.pictureId;
        var draft = drafts[pictureId] || item.dataset;

        image.src = original.href = url + '/' + pictureId;
        image.alt = draft.description || draft.title;
        position.textContent = images.length > 1 ? (index + 1) + ' of ' + images.length : '';
        previous.hidden = index === 0;
        next.hidden = index === images.length - 1;
        if (status) {
            title.value = draft.title;
            description.value = draft.description;
            setStatus(drafts[pictureId] ? 'Not saved yet' : '');
        } else {
            title.textContent = draft.title;
            description.textContent = draft.description;
        }
    }

    function move(step) {
        var images = getImages();
        var target = images[images.indexOf(find(pictureId)) + step];
        if (!target)
            return;
        saveNow();
        show(target);
        // A hidden button can't keep the focus, and then the keys would stop working
        if (document.activeElement === document.body)
            viewer.focus();
    }

    // ---- Saving ----

    function setStatus(text, isError) {
        status.textContent = text;
        status.classList.toggle('text-danger', !!isError);
        status.classList.toggle('text-muted', !isError);
    }

    function changed() {
        drafts[pictureId] = { title: title.value, description: description.value };
        setStatus('Not saved yet');
        clearTimeout(timer);
        timer = setTimeout(saveNow, SAVE_DELAY);
    }

    function saveNow() {
        clearTimeout(timer);
        Object.keys(drafts).forEach(function (id) {
            queue = queue.then(function () { return save(id); });
        });
    }

    async function save(id) {
        var draft = drafts[id];
        if (!draft)
            return; // An earlier save did it
        if (id === pictureId)
            setStatus('Saving...');
        var error;
        try {
            var response = await postForm(url + '/' + id + '/update', draft);
            if (response.redirected)
                error = 'you are signed out. Sign in again in another tab.';
            else if (response.status === 403 || response.status === 404)
                error = await response.text();
            else if (!response.ok)
                error = 'something went wrong on the server.';
        } catch {
            error = 'the server could not be reached.';
        }

        if (!error) {
            showSaved(id, draft);
            if (drafts[id] === draft)
                delete drafts[id];
        }
        if (id === pictureId)
            setStatus(error ? 'Not saved: ' + error : drafts[id] ? 'Not saved yet' : 'Saved', error);
        // The text stays in the pop-up, but that may be closed
        if (error && !viewer.classList.contains('show'))
            alert('The title and description of an image could not be saved: ' + error + ' Open the image to try again.');
    }

    function showSaved(id, draft) {
        var item = find(id);
        if (!item)
            return;
        var newTitle = item.dataset.title = draft.title.trim();
        var newDescription = item.dataset.description = draft.description.trim();
        item.querySelector('a').title = newTitle;
        item.querySelector('img').alt = newDescription || newTitle;
        item.querySelector('.note-image-title').textContent = newTitle;
    }

    // ---- Events ----

    document.addEventListener('click', function (event) {
        var link = event.target.closest('.note-image a');
        // With Ctrl or Shift the browser opens it in a new tab or window
        if (!link || event.ctrlKey || event.metaKey || event.shiftKey)
            return;
        event.preventDefault();
        show(link.closest('.note-image'));
        $(viewer).modal('show');
        if (drafts[pictureId])
            saveNow();
    });

    previous.addEventListener('click', function () { move(-1); });
    next.addEventListener('click', function () { move(1); });
    viewer.addEventListener('keydown', function (event) {
        if (event.target.matches('input, textarea') || event.ctrlKey || event.altKey || event.metaKey)
            return;
        if (event.key === 'ArrowLeft')
            move(-1);
        else if (event.key === 'ArrowRight')
            move(1);
    });

    if (status) {
        title.addEventListener('input', changed);
        description.addEventListener('input', changed);
        title.addEventListener('keydown', function (event) {
            if (event.key === 'Enter')
                saveNow();
        });
        $(viewer).on('hidden.bs.modal', saveNow);
        window.addEventListener('pagehide', function () {
            // Not through the queue, which starts after this event. postForm finishes while the page closes.
            Object.keys(drafts).forEach(save);
        });
    }
})();
