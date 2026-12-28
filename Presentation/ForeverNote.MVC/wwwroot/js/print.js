// The pages for paper: what to print, and the way dates are written here
(function () {
    var STORAGE_KEY = 'print-hidden';
    var bar = document.getElementById('print-bar');

    document.querySelectorAll('time[data-day]').forEach(function (time) {
        var isInTable = time.closest('.print-daily');
        time.textContent = new Date(time.dataset.day + 'T00:00').toLocaleDateString([], isInTable ? { month: 'numeric', day: 'numeric' } : { month: 'short', day: 'numeric', year: 'numeric' });
    });

    // On paper a link can't be clicked, so its address is only of use when it can be read
    document.querySelectorAll('.note-body a[href^="http"]').forEach(function (link) {
        function simplify(text) { return text.trim().replace(/^https?:\/\//i, '').replace(/\/$/, ''); }
        if (link.textContent.trim() && simplify(link.textContent) !== simplify(link.getAttribute('href')))
            link.classList.add('has-address');
    });

    // The choices of the last time. "done" starts unchecked, so both are kept.
    var choices = {};
    try {
        choices = JSON.parse(localStorage.getItem(STORAGE_KEY)) || {};
    } catch {
        // The usual ones
    }
    function show(box) { document.body.classList.toggle('hides-' + box.dataset.part, !box.checked); }

    bar.querySelectorAll('[data-part]').forEach(function (box) {
        var part = box.dataset.part;
        if (!document.querySelector(part === 'links' ? '.has-address' : '.part-' + part))
            return;
        box.closest('label').hidden = false;
        if (part in choices)
            box.checked = choices[part] === true;
        show(box);
        box.addEventListener('change', function () {
            show(box);
            choices[part] = box.checked;
            try {
                localStorage.setItem(STORAGE_KEY, JSON.stringify(choices));
            } catch {
                // Only for this time
            }
        });
    });

    bar.addEventListener('submit', function (event) {
        event.preventDefault();
        window.print();
    });
})();
