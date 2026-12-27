// Due dates of checklist items, like 2026-12-31. What "today" is depends on where the browser is, so the server doesn't decide that.
var dueDates = (function () {
    var style;

    function toText(date) {
        return [String(date.getFullYear()).padStart(4, '0'), date.getMonth() + 1, date.getDate()]
            .map(function (part) { return String(part).padStart(2, '0'); }).join('-');
    }

    function addDays(days) {
        var date = new Date();
        return toText(new Date(date.getFullYear(), date.getMonth(), date.getDate() + days));
    }

    function isDate(text) {
        return /^\d{4}-\d\d-\d\d$/.test(text || '');
    }

    // 'late', 'today' or 'later'
    function getState(due) {
        var today = addDays(0);
        return due < today ? 'late' : due === today ? 'today' : 'later';
    }

    function format(due) {
        var names = {};
        names[addDays(-1)] = 'Yesterday';
        names[addDays(0)] = 'Today';
        names[addDays(1)] = 'Tomorrow';
        if (names[due])
            return names[due];
        var options = { month: 'short', day: 'numeric' };
        if (due.substring(0, 4) !== addDays(0).substring(0, 4))
            options.year = 'numeric';
        return new Date(due + 'T00:00').toLocaleDateString([], options);
    }

    // The dates in the text of a note are shown with style rules, so the text itself doesn't change
    function show(parent) {
        var dates = new Set(Array.from(parent.querySelectorAll('.checklist li[data-due]'))
            .map(function (item) { return item.dataset.due; }).filter(isDate));
        var css = Array.from(dates).map(function (due) {
            var state = getState(due);
            // The attribute twice, to win from due-dates.css
            var rule = '.checklist li[data-due][data-due="' + due + '"]::after { content: ' + JSON.stringify(format(due)) + '; }';
            return state === 'later' ? rule
                : rule + ' .checklist li[data-due][data-due="' + due + '"]:not(.checked)::after { color: var(--due-' + state + '); font-weight: 700; }';
        }).join('\n');
        if (!style)
            style = document.head.appendChild(document.createElement('style'));
        if (style.textContent !== css)
            style.textContent = css;
    }

    var close;

    // Asks for a date next to the rectangle. Resolves to the date, '' to remove it, or undefined to change nothing.
    function pick(rectangle, current) {
        if (close)
            close();
        return new Promise(function (resolve) {
            var form = document.createElement('form');
            form.className = 'due-picker card shadow';
            form.setAttribute('role', 'dialog');
            form.setAttribute('aria-label', 'Due date');
            form.innerHTML = '<div class="card-body p-2">' +
                '<div class="btn-group btn-group-sm d-flex mb-2"></div>' +
                '<div class="input-group input-group-sm"><input type="date" class="form-control" aria-label="Date" min="1900-01-01" max="2999-12-31" required>' +
                '<div class="input-group-append"><button type="submit" class="btn btn-primary">Set</button></div></div></div>';
            var input = form.querySelector('input');
            input.value = current || '';

            function finish(result) {
                close = undefined;
                document.removeEventListener('mousedown', onMouseDown, true);
                document.removeEventListener('keydown', onKeyDown, true);
                form.remove();
                resolve(result);
            }
            function onMouseDown(event) {
                if (!form.contains(event.target))
                    finish();
            }
            function onKeyDown(event) {
                if (event.key === 'Escape') {
                    event.preventDefault();
                    event.stopPropagation();
                    finish();
                }
            }

            var choices = [['Today', addDays(0)], ['Tomorrow', addDays(1)], ['In a week', addDays(7)]];
            choices.forEach(function (choice) {
                var button = document.createElement('button');
                button.type = 'button';
                button.className = 'btn btn-default text-nowrap';
                button.textContent = choice[0];
                button.addEventListener('click', function () { finish(choice[1]); });
                form.querySelector('.btn-group').append(button);
            });
            if (current) {
                var remove = document.createElement('button');
                remove.type = 'button';
                remove.className = 'due-remove btn btn-default btn-sm btn-block mt-2';
                remove.textContent = 'Remove the date';
                remove.addEventListener('click', function () { finish(''); });
                form.firstElementChild.append(remove);
            }
            form.addEventListener('submit', function (event) {
                event.preventDefault();
                finish(input.value);
            });

            document.body.append(form);
            var left = Math.max(8, Math.min(rectangle.left, document.documentElement.clientWidth - form.offsetWidth - 8));
            var isAbove = rectangle.bottom + form.offsetHeight + 8 > window.innerHeight && rectangle.top > form.offsetHeight + 8;
            form.style.left = left + window.scrollX + 'px';
            form.style.top = (isAbove ? rectangle.top - form.offsetHeight - 4 : rectangle.bottom + 4) + window.scrollY + 'px';
            form.querySelector('button').focus({ preventScroll: true });

            close = finish;
            document.addEventListener('mousedown', onMouseDown, true);
            document.addEventListener('keydown', onKeyDown, true);
        });
    }

    return { isDate: isDate, getState: getState, format: format, show: show, pick: pick };
})();
