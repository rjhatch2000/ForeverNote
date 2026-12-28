// Loads the next notes of a list when its end comes near. The list has an element at the end that says which ones.
(function () {
    var loading = null;

    var observer = new IntersectionObserver(function (entries) {
        entries.forEach(function (entry) {
            if (entry.isIntersecting)
                load(entry.target);
        });
    }, { rootMargin: '0px 0px 800px 0px' });

    function getIds(marker) {
        return Array.from(marker.parentElement.querySelectorAll('[data-listed-note-id]')).map(function (x) { return x.dataset.listedNoteId; });
    }

    // One at a time. Gives false when it didn't work.
    function load(marker) {
        loading = loading || loadNow(marker).finally(function () { loading = null; });
        return loading;
    }

    async function loadNow(marker) {
        var status = marker.querySelector('.more-notes-status');
        var button = marker.querySelector('button');
        observer.unobserve(marker); // After an error only the button tries again
        button.hidden = true;
        status.textContent = 'Loading...';
        var error;
        try {
            var response = await postForm('/notes/more', {
                kind: marker.dataset.kind,
                value: marker.dataset.value || '',
                activeNoteId: marker.dataset.activeNoteId || '',
                loadedIds: getIds(marker).join(','),
            }, true);
            if (response.redirected)
                error = 'You are signed out. Sign in again, then try again.';
            else if (!response.ok)
                error = 'Something went wrong on the server.';
            else
                var html = await response.text();
        } catch {
            error = 'The server could not be reached.';
        }
        if (error) {
            status.textContent = error;
            button.hidden = false;
            return false;
        }

        var list = marker.parentElement;
        marker.insertAdjacentHTML('beforebegin', html);
        marker.remove();
        watch(list);
        return true;
    }

    function watch(root) {
        var marker = root.querySelector('.more-notes');
        if (marker)
            observer.observe(marker);
    }

    document.addEventListener('click', function (event) {
        var button = event.target.closest('.more-notes button');
        if (button)
            load(button.closest('.more-notes'));
    });

    // Going back to the list shows the same place, also when that wasn't in the first notes
    window.addEventListener('pagehide', function () {
        var count = document.querySelectorAll('[data-listed-note-id]').length;
        if (count > 0)
            history.replaceState(Object.assign({}, history.state, { noteCount: count, scrollY: window.scrollY }), '');
    });

    (async function () {
        var state = history.state;
        var marker;
        if (state && state.noteCount && document.querySelector('.more-notes')) {
            while (document.querySelectorAll('[data-listed-note-id]').length < state.noteCount && (marker = document.querySelector('.more-notes'))) {
                if (!await load(marker))
                    return;
            }
            window.scrollTo(0, state.scrollY);
        }
        watch(document);
    })();
})();
