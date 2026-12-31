// Adds, changes and removes alerts, on the page of a note and on the Alerts page
(function () {
    var section = document.getElementById('note-alerts'); // Only on the page of a note
    var modal = document.getElementById('alert-modal');
    var form = document.getElementById('alert-form');
    var fields = form.elements;
    var error = document.getElementById('alert-error');
    var blocked = document.getElementById('alert-blocked');

    function toLocal(date) {
        return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().substring(0, 16);
    }

    function showBlocked() {
        var isBrowser = fields.namedItem('delivery').value !== '3';
        var isBlocked = !('Notification' in window) || Notification.permission === 'denied';
        blocked.classList.toggle('d-none', !isBrowser || !isBlocked);
        blocked.classList.toggle('d-block', isBrowser && isBlocked);
        var noEmail = document.getElementById('alert-no-email');
        if (noEmail)
            noEmail.classList.toggle('d-none', fields.namedItem('delivery').value === '2');
        if (noEmail)
            noEmail.classList.toggle('d-block', fields.namedItem('delivery').value !== '2');
    }

    function open(noteId, alert) {
        var time;
        if (alert && new Date(alert.time) > new Date()) {
            time = new Date(alert.time);
        } else {
            // The next whole hour, but not in a few minutes
            time = new Date(Date.now() + 3900000);
            time.setMinutes(0, 0, 0);
        }
        error.textContent = '';
        fields.namedItem('noteId').value = noteId;
        fields.namedItem('id').value = alert ? alert.alertId : '';
        fields.namedItem('time').value = toLocal(time);
        fields.namedItem('message').value = alert ? alert.message || '' : '';
        fields.namedItem('repeat').value = alert ? alert.repeat || '' : '';
        fields.namedItem('delivery').value = alert ? alert.delivery : '0';
        // A new alert can be saved with the time that is suggested
        saveButtons.setClean(Array.from(fields));
        form.dataset.suggested = !alert || fields.namedItem('time').value !== toLocal(new Date(alert.time));
        showBlocked();
        $(modal).one('shown.bs.modal', function () { fields.namedItem('time').focus(); }).modal('show');
    }

    async function post(url, values) {
        var response;
        try {
            response = await postForm(url, values);
        } catch {
            throw new Error('The server could not be reached.');
        }
        if (response.redirected)
            throw new Error('You are signed out. Sign in again in another tab, then try again.');
        if (!response.ok)
            throw new Error([400, 403, 404].includes(response.status) && await response.text() || 'Something went wrong on the server.');
        return response.text();
    }

    fields.namedItem('delivery').addEventListener('change', showBlocked);

    form.addEventListener('submit', async function (event) {
        event.preventDefault();
        var button = form.querySelector('[type=submit]');
        if (button.disabled)
            return;
        button.disabled = true;
        error.textContent = '';
        try {
            // Browsers only ask after a click, and this is the moment that it makes sense
            if (fields.namedItem('delivery').value !== '3' && 'Notification' in window && Notification.permission === 'default')
                await Notification.requestPermission();
            var values = Object.fromEntries(new FormData(form));
            values.timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;
            var html = await post('/alerts/save', values);
            saveButtons.setClean(Array.from(fields)); // The page can be loaded again now
            hideModal(modal);
            if (section) {
                var list = section.querySelector('.alert-list');
                list.innerHTML = html;
                list.querySelectorAll('time[datetime]').forEach(showTime);
            } else {
                location.reload();
            }
            noteAlerts.check();
        } catch (e) {
            error.textContent = e.message;
        }
        button.disabled = false;
    });

    if (section)
        section.querySelector('.alert-add').addEventListener('click', function () { open(section.dataset.noteId); });

    document.addEventListener('click', async function (event) {
        var alert = event.target.closest('.note-alert');
        if (!alert)
            return;
        if (event.target.closest('.alert-edit')) {
            open(alert.dataset.noteId, alert.dataset);
        } else if (event.target.closest('.alert-remove') && confirm('Remove this alert?')) {
            try {
                await post('/alerts/' + alert.dataset.alertId + '/remove', {});
                if (section)
                    alert.parentElement.remove();
                else
                    location.reload();
                noteAlerts.check();
            } catch (e) {
                window.alert('The alert could not be removed. ' + e.message);
            }
        }
    });
})();
