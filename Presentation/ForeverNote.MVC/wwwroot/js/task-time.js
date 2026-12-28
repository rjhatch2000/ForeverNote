// Picks one of the tasks on the page
(function () {
    var button = document.getElementById('task-pick');
    if (!button)
        return;
    button.addEventListener('click', function () {
        var last = document.querySelector('.task-picked');
        var open = Array.from(document.querySelectorAll('.pick-tasks .task-item')).filter(function (item) { return !item.querySelector('input[type=checkbox]').checked; });
        // Another one, if there is
        var others = open.filter(function (item) { return item !== last; });
        var items = others.length ? others : open;
        if (last)
            last.classList.remove('task-picked');
        if (!items.length)
            return;
        var item = items[Math.floor(Math.random() * items.length)];
        item.classList.add('task-picked');
        item.scrollIntoView({ block: 'nearest' });
        item.querySelector('.task-text').focus({ preventScroll: true });
    });
})();
