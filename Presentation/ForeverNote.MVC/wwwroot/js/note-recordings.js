// Records sound with the microphone, and plays, renames and removes the recordings of the note on the page.
(function () {
    var section = document.getElementById('note-recordings');

    // ---- Playing ----

    // Browsers don't write the length in the file, so the player can't jump to another moment. They find
    // the length when they are sent to the end. These events don't bubble, so this needs the capture phase.
    section.addEventListener('loadedmetadata', function (event) {
        var audio = event.target;
        if (audio.duration !== Infinity)
            return;
        audio.addEventListener('durationchange', function found() {
            if (audio.duration === Infinity)
                return;
            audio.removeEventListener('durationchange', found);
            audio.currentTime = 0;
        });
        audio.currentTime = 1e7;
    }, true);

    // One at a time
    section.addEventListener('play', function (event) {
        section.querySelectorAll('audio').forEach(function (audio) {
            if (audio !== event.target)
                audio.pause();
        });
    }, true);

    // In the trash nothing can be changed
    var start = section.querySelector('.recorder-start');
    if (!start)
        return;

    // ---- Changing ----

    var NO_SOUND = 0.01; // Even a quiet room is louder, on a scale to 1
    var BITS_PER_SECOND = 64000; // Good for speech, and 29 MB for an hour
    var maxBytes = Number(section.dataset.maxMegabytes) * 1024 * 1024;
    var list = section.querySelector('.recording-list');
    var error = section.querySelector('.recording-error');
    var idle = section.querySelector('.recorder-idle');
    var active = section.querySelector('.recorder-active');
    var failed = section.querySelector('.recorder-failed');
    var time = section.querySelector('.recorder-time');
    var level = section.querySelector('.recorder-level > div');
    var silent = section.querySelector('.recorder-silent');
    var pause = section.querySelector('.recorder-pause');
    var download = section.querySelector('.recorder-download');
    var startText = start.querySelector('span');
    var url = '/notes/recordings/' + section.dataset.noteId;

    var recorder; // While it records
    var unsaved; // The recording that isn't on the server yet
    var isVoiceNote = location.hash === '#record'; // The note was made for this recording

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

    function show(part) {
        [idle, active, failed].forEach(function (x) { x.hidden = x !== part; });
    }

    function format(seconds) {
        var parts = [Math.floor(seconds / 3600), Math.floor(seconds / 60) % 60, seconds % 60];
        if (!parts[0])
            parts.shift();
        return parts.map(function (x, i) { return i ? String(x).padStart(2, '0') : x; }).join(':');
    }

    function getMicrophoneError(e) {
        switch (e.name) {
            case 'NotAllowedError': return 'The browser doesn\'t let this page use the microphone. Allow it in the settings of the browser for this site.';
            case 'NotFoundError': return 'There is no microphone.';
            case 'NotReadableError': return 'The microphone can\'t be used. Is another program using it?';
            default: return 'Recording doesn\'t work: ' + e.message;
        }
    }

    // ---- Recording ----

    async function record() {
        error.textContent = '';
        if (!navigator.mediaDevices || !window.MediaRecorder) {
            error.textContent = window.isSecureContext
                ? 'This browser can\'t record.'
                : 'Browsers only record on a web address that starts with https, or on the computer that the app runs on.';
            return;
        }

        start.disabled = true;
        var stream;
        try {
            stream = await navigator.mediaDevices.getUserMedia({ audio: true });
            run(stream);
        } catch (e) {
            if (stream)
                stream.getTracks().forEach(function (x) { x.stop(); });
            recorder = null;
            error.textContent = getMicrophoneError(e);
        }
        start.disabled = false;
    }

    function run(stream) {
        var chunks = [], size = 0;
        var elapsed = 0, resumedAt = performance.now(); // Without the pauses
        var startedOn = new Date();
        var isCancelled = false, hasSound = false;
        var type = ['audio/webm;codecs=opus', 'audio/mp4', 'audio/ogg;codecs=opus'].find(function (x) { return MediaRecorder.isTypeSupported(x); });

        recorder = new MediaRecorder(stream, { mimeType: type, audioBitsPerSecond: BITS_PER_SECOND });
        var current = recorder;
        // Every second, so its size is known while it records
        recorder.start(1000);

        function getSeconds() {
            return (elapsed + (resumedAt === null ? 0 : performance.now() - resumedAt)) / 1000;
        }

        recorder.addEventListener('dataavailable', function (event) {
            chunks.push(event.data);
            size += event.data.size;
            if (size > maxBytes - 1024 * 1024 && current.state !== 'inactive') {
                error.textContent = 'This is the longest that one recording can be, so it was stopped and saved.';
                current.stop();
            }
        });
        recorder.addEventListener('pause', function () {
            elapsed += performance.now() - resumedAt;
            resumedAt = null;
        });
        recorder.addEventListener('resume', function () { resumedAt = performance.now(); });
        // Also when the microphone is unplugged
        recorder.addEventListener('stop', function () {
            var seconds = getSeconds();
            clearInterval(timer);
            if (audio)
                audio.close();
            stream.getTracks().forEach(function (x) { x.stop(); });
            recorder = null;
            if (isCancelled || size === 0) {
                if (!isCancelled)
                    error.textContent = 'Nothing was recorded.';
                show(idle);
                return;
            }
            unsaved = {
                blob: new Blob(chunks, { type: current.mimeType }),
                title: 'Recording ' + startedOn.toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' }),
                duration: Math.max(1, Math.round(seconds))
            };
            upload();
        });
        recorder.cancel = function () {
            isCancelled = true;
            current.stop();
        };

        // Shows that the microphone works
        var audio, analyser, samples;
        try {
            audio = new AudioContext();
            analyser = audio.createAnalyser();
            samples = new Float32Array(analyser.fftSize);
            audio.createMediaStreamSource(stream).connect(analyser);
        } catch {
            hasSound = true; // Unknown, so no warning
        }

        var timer = setInterval(update, 100);
        function update() {
            time.textContent = format(Math.floor(getSeconds()));
            if (!analyser)
                return;
            analyser.getFloatTimeDomainData(samples);
            var peak = samples.reduce(function (max, x) { return Math.max(max, Math.abs(x)); }, 0);
            // Browsers can keep it off until there is a click on the page. Then it says nothing about the microphone.
            hasSound = hasSound || peak > NO_SOUND || audio.state !== 'running';
            level.style.width = current.state === 'recording' ? Math.min(100, Math.sqrt(peak) * 100) + '%' : 0;
            silent.textContent = !hasSound && getSeconds() > 4 ? 'There is no sound yet. Is this the right microphone, and is it on?' : '';
        }

        pause.textContent = 'Pause';
        active.classList.remove('is-paused');
        update();
        show(active);
    }

    async function upload() {
        show(idle);
        start.disabled = true;
        startText.textContent = 'Saving...';
        try {
            var body = new FormData();
            body.append('file', unsaved.blob, 'recording');
            body.append('title', unsaved.title);
            body.append('duration', unsaved.duration);
            list.innerHTML = await post(url, body);
            unsaved = null;
            isVoiceNote = false;
        } catch (e) {
            error.textContent = 'The recording isn\'t saved yet, so keep this page open. ' + e.message;
            URL.revokeObjectURL(download.href);
            download.href = URL.createObjectURL(unsaved.blob);
            download.download = unsaved.title.replace(/[^\w ,-]/g, '-') + (unsaved.blob.type.includes('mp4') ? '.m4a' : unsaved.blob.type.includes('ogg') ? '.ogg' : '.webm');
            show(failed);
        }
        startText.textContent = 'Record';
        start.disabled = false;
    }

    start.addEventListener('click', record);
    section.querySelector('.recorder-stop').addEventListener('click', function () {
        if (recorder)
            recorder.stop();
    });
    pause.addEventListener('click', function () {
        if (!recorder)
            return;
        var isPaused = recorder.state === 'paused';
        if (isPaused)
            recorder.resume();
        else
            recorder.pause();
        pause.textContent = isPaused ? 'Pause' : 'Resume';
        active.classList.toggle('is-paused', !isPaused);
    });
    section.querySelector('.recorder-cancel').addEventListener('click', function () {
        // It can have stopped by itself while the question was open
        if (recorder && confirm('Stop without saving this recording?') && recorder) {
            recorder.cancel();
            if (isVoiceNote)
                removeNote();
        }
    });
    section.querySelector('.recorder-retry').addEventListener('click', function () {
        error.textContent = '';
        upload();
    });
    section.querySelector('.recorder-discard').addEventListener('click', function () {
        if (!confirm('Discard this recording? This cannot be undone.'))
            return;
        unsaved = null;
        error.textContent = '';
        show(idle);
    });
    window.addEventListener('beforeunload', function (event) {
        if (recorder || unsaved)
            event.preventDefault();
    });

    // ---- The Voice Note button of the Home page ----

    // Without its recording there is nothing in the note, unless something was added in the meantime
    async function removeNote() {
        var form = section.closest('form');
        var title = form.querySelector('[name="Note.Title"]');
        var text = form.querySelector('.note-editable');
        if (title.value !== title.defaultValue || !text || text.textContent.trim() || form.querySelector('.note-recording, .note-image, .note-file'))
            return;
        var body = new FormData();
        body.append('Note.Id', section.dataset.noteId);
        try {
            // To the trash
            var response = await fetch('/Notes/Delete', {
                method: 'POST',
                headers: { 'X-CSRF-TOKEN': form.querySelector('[name=__RequestVerificationToken]').value },
                body: body
            });
            if (response.ok)
                location.href = '/';
        } catch {
            // The note stays, and can be deleted
        }
    }

    if (isVoiceNote) {
        // Not again after a refresh
        history.replaceState(null, '', location.pathname);
        // The editor changes the height of the page
        window.addEventListener('load', function () { section.scrollIntoView({ block: 'center' }); });
        record();
    }

    // ---- The list ----

    function getAddress(element) {
        return url + '/' + element.closest('[data-recording-id]').dataset.recordingId;
    }

    list.addEventListener('click', async function (event) {
        var remove = event.target.closest('.recording-remove');
        if (!remove || !confirm('Remove this recording? This cannot be undone.'))
            return;
        error.textContent = '';
        try {
            await post(getAddress(remove) + '/remove');
            // Not the new list: that would stop another one that is playing
            remove.closest('.note-recording').remove();
        } catch (e) {
            error.textContent = e.message;
        }
    });

    list.addEventListener('change', async function (event) {
        if (!event.target.matches('.recording-title'))
            return;
        error.textContent = '';
        try {
            var body = new FormData();
            body.append('title', event.target.value);
            await post(getAddress(event.target) + '/update', body);
        } catch (e) {
            error.textContent = 'The new title isn\'t saved. ' + e.message;
        }
    });
    list.addEventListener('keydown', function (event) {
        // Enter would submit the form of the note
        if (event.key === 'Enter' && event.target.matches('.recording-title')) {
            event.preventDefault();
            event.target.blur();
        }
    });
})();
