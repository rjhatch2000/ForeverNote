// Checks a file first, and imports it after that
(function () {
    var form = document.getElementById('import-form');
    var input = document.getElementById('import-file');
    var result = document.getElementById('import-result');

    function showError(text) {
        result.innerHTML = '<div class="alert alert-danger import-error" role="alert"></div>';
        result.firstChild.textContent = text;
    }

    async function send(isCheck) {
        var button = isCheck ? form.querySelector('[type=submit]') : result.querySelector('.import-start');
        var text = button.textContent;
        button.disabled = true;
        button.textContent = isCheck ? 'Checking...' : 'Importing...';
        var values = new FormData(form); // With the token that the form has
        values.append('isCheck', isCheck);
        try {
            var response = await fetch(form.action, { method: 'POST', body: values });
            if (response.redirected)
                showError('You are signed out. Sign in again, then try again.');
            else if (response.status === 403)
                showError('Nothing was imported. ' + await response.text());
            else if (!response.ok)
                showError('Something went wrong on the server. Nothing was imported.');
            else
                result.innerHTML = await response.text();
        } catch {
            showError('The file could not be sent. If it was changed since you chose it, choose it again.');
        }
        button.disabled = false;
        button.textContent = text;
    }

    // What was checked is not what is chosen now
    form.addEventListener('change', function () {
        result.textContent = '';
        var megabytes = input.dataset.maxMegabytes;
        var isTooLarge = input.files.length > 0 && input.files[0].size > megabytes * 1024 * 1024;
        input.setCustomValidity(isTooLarge ? 'The file is larger than ' + megabytes + ' MB.' : '');
    });
    form.addEventListener('submit', function (event) {
        event.preventDefault();
        send(true);
    });
    result.addEventListener('click', function (event) {
        if (event.target.closest('.import-start'))
            send(false);
    });
})();
