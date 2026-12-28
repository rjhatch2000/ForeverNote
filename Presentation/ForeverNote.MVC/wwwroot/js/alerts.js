// Shows the alerts that went off, on every page. When a browser says that it showed one, the app doesn't have to email it.
var noteAlerts = (function () {
    var INTERVAL = 30000;
    var notified = {}; // The ones that this page made a notification for
    var timer, isBusy;

    function acknowledge(alert) {
        postForm('/alerts/' + alert.id + '/shown', { ring: alert.ring }).catch(function () { });
    }

    function notify(alert) {
        // Looking at the page is enough
        if (document.visibilityState === 'visible')
            acknowledge(alert);

        var key = alert.id + '-' + alert.ring;
        if (notified[key] || !('Notification' in window) || Notification.permission !== 'granted')
            return;
        try {
            // With the tag there is one, however many pages are open
            var notification = new Notification(alert.title, { body: alert.message, tag: key, requireInteraction: true, icon: '/favicon.ico' });
        } catch {
            return; // Phones don't have this kind
        }
        notified[key] = notification;
        notification.onshow = function () { acknowledge(alert); };
        notification.onclick = function () {
            window.focus();
            notification.close();
            // Not in this tab: it can have something that isn't saved
            if (!location.pathname.endsWith('/' + alert.noteId))
                window.open('/notes/note/' + alert.noteId);
        };
    }

    function createCard(alert) {
        var card = document.createElement('div');
        card.className = 'card shadow mb-2';
        card.dataset.key = alert.id + '-' + alert.ring;
        card.setAttribute('role', 'alert');
        card.innerHTML = '<div class="card-body p-3"><div class="d-flex"><i class="fas fa-bell text-warning mt-1 mr-2"></i>' +
            '<div class="flex-fill text-break"><a class="font-weight-bold"></a><div class="message"></div><div class="time small text-muted"></div>' +
            '<div class="email-error small text-danger"></div></div></div>' +
            '<div class="text-right mt-2"><button type="button" class="alert-dismiss btn btn-default btn-sm">Dismiss</button></div></div>';
        card.querySelector('a').href = '/notes/note/' + alert.noteId;
        card.querySelector('a').textContent = alert.title;
        card.querySelector('.message').textContent = alert.message;
        card.querySelector('.time').textContent = new Date(alert.time).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
        card.querySelector('.alert-dismiss').addEventListener('click', async function () {
            this.disabled = true;
            try {
                var response = await postForm('/alerts/' + alert.id + '/dismiss', { ring: alert.ring });
                if (!response.ok || response.redirected)
                    throw new Error();
                check();
            } catch {
                this.disabled = false;
            }
        });
        return card;
    }

    function show(alerts) {
        var container = document.getElementById('alerts');
        if (!container) {
            if (alerts.length === 0)
                return;
            container = document.createElement('div');
            container.id = 'alerts';
            document.body.append(container);
        }
        var keys = alerts.map(function (x) { return x.id + '-' + x.ring; });
        // Dismissed, maybe in another tab
        container.querySelectorAll('.card').forEach(function (card) {
            if (!keys.includes(card.dataset.key))
                card.remove();
        });
        Object.keys(notified).forEach(function (key) {
            if (!keys.includes(key)) {
                notified[key].close();
                delete notified[key];
            }
        });
        alerts.forEach(function (alert, i) {
            var card = container.querySelector('[data-key="' + keys[i] + '"]');
            if (!card)
                container.append(card = createCard(alert));
            card.querySelector('.email-error').textContent = alert.emailError ? 'The email was not sent. ' + alert.emailError : '';
            if (!alert.isShown)
                notify(alert);
        });
    }

    async function check() {
        clearTimeout(timer);
        if (isBusy) {
            isBusy = 'again';
            return;
        }
        isBusy = true;
        var wait = INTERVAL;
        try {
            var response = await fetch('/alerts/poll');
            if (response.ok && !response.redirected) {
                var result = await response.json();
                show(result.alerts);
                if (result.nextInMilliseconds !== null)
                    wait = Math.min(wait, result.nextInMilliseconds + 100);
            }
        } catch {
            // The server is off for now
        }
        if (isBusy === 'again')
            wait = 0;
        isBusy = false;
        clearTimeout(timer);
        timer = setTimeout(check, wait);
    }

    document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'visible')
            check();
    });
    check();

    return { check: check };
})();
