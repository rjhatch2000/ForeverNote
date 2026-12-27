// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// AdminLTE only expands a menu item that has children, wherever it is clicked. Let just the arrow do that,
// so the rest of the item opens its page (e.g. a notebook that contains other notebooks).
document.addEventListener('click', function (event) {
    var link = event.target.closest('.nav-sidebar a.nav-link');
    if (link && link.getAttribute('href') !== '#' && !event.target.closest('.menu-toggle'))
        event.stopPropagation();
}, true);

// The server only knows UTC; show times in the time zone of the browser.
document.querySelectorAll('time[datetime]').forEach(function (time) {
    time.textContent = new Date(time.dateTime).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
});
