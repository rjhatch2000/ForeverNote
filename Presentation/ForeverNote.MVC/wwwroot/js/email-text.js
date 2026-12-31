// The text of an email: a plain text box, or an editor when it is HTML
(function () {
    var form = document.getElementById('email-text-form');
    var textarea = document.getElementById('email-body');
    var subject = document.getElementById('email-subject');
    var isHtml = document.getElementById('email-is-html');
    var body = $(textarea);
    var hasEditor = false;
    var last = textarea; // Where a placeholder goes: the text or the subject

    // Bootstrap only adds this to jQuery after the page is loaded, but the editor needs it now
    $.fn.tooltip = $.fn.tooltip || bootstrap.Tooltip.jQueryInterface;

    function openEditor() {
        body.summernote({
            minHeight: 320,
            dialogsInBody: true, // Not in the form: Enter would submit it
            disableDragAndDrop: true,
            allowClipboardImagePasting: false, // Mail programs don't show images that are in the text itself
            toolbar: [
                ['history', ['undo', 'redo']],
                ['style', ['style']],
                ['font', ['bold', 'italic', 'underline', 'clear']],
                ['color', ['color']],
                ['para', ['ul', 'ol', 'paragraph']],
                ['insert', ['link', 'table', 'hr']],
                ['view', ['codeview']]
            ],
            styleTags: ['p', 'h1', 'h2', 'h3', 'blockquote'],
            popover: { image: [], air: [], link: [['link', ['linkDialogShow', 'unlink']]] },
            // A link can go to {Link}. The dialog has put http:// before it already, and mailto:// before an email address.
            onCreateLink: function (url) {
                url = url.trim().replace(/^https?:\/\/(\{[A-Za-z]+\})$/i, '$1').replace(/^(mailto|tel):\/\//i, '$1:');
                return /^(\{[A-Za-z]+\}|[A-Za-z][A-Za-z0-9+.-]*:|#|\/)/.test(url) ? url : 'https://' + url;
            },
            callbacks: {
                onFocus: function () { last = textarea; },
                onChange: showChange
            }
        });
        form.querySelector('.note-editable').setAttribute('aria-label', 'Text');
        hasEditor = true;
    }

    function showChange() {
        if (!hasEditor)
            return; // It is still starting
        textarea.value = getBody();
        saveButtons.update(form);
    }

    function getBody() {
        return hasEditor ? body.summernote('code') : textarea.value;
    }

    async function send(url, values) {
        var response = await postForm(url, values, true);
        if (!response.ok)
            throw new Error(response.status);
        return response.json();
    }

    isHtml.addEventListener('change', async function () {
        var toHtml = isHtml.checked;
        if (!toHtml && !confirm('Change it to plain text? The formatting is lost.')) {
            isHtml.checked = true;
            return;
        }
        isHtml.disabled = true;
        try {
            var result = await send('/settings/email-texts/convert', { body: getBody(), isHtml: toHtml });
            if (hasEditor) {
                body.summernote('destroy');
                hasEditor = false;
            }
            textarea.value = result.body;
            if (toHtml)
                openEditor();
        } catch (error) {
            isHtml.checked = !toHtml;
            alert("That didn't work. Is the app running?");
        }
        isHtml.disabled = false; // A disabled one isn't sent with the form
        saveButtons.update(form);
    });

    form.addEventListener('input', showChange); // Also in the view with the HTML code

    form.addEventListener('submit', function () {
        // Also from the view with the HTML code
        if (hasEditor)
            textarea.value = getBody();
    });

    subject.addEventListener('focus', function () { last = subject; });
    textarea.addEventListener('focus', function () { last = textarea; });
    form.querySelectorAll('[data-placeholder]').forEach(function (button) {
        // Keeps the cursor where it is
        button.addEventListener('mousedown', function (event) { event.preventDefault(); });
        button.addEventListener('click', function () {
            var text = button.dataset.placeholder;
            if (last === textarea && hasEditor && !body.summernote('codeview.isActivated')) {
                if (text === '{Link}')
                    body.summernote('pasteHTML', '<a href="{Link}">{Link}</a>');
                else
                    body.summernote('insertText', text);
                return;
            }
            var field = last === textarea && hasEditor ? form.querySelector('.note-codable') : last;
            field.focus();
            field.setRangeText(text, field.selectionStart, field.selectionEnd, 'end');
            showChange();
            saveButtons.update(form);
        });
    });

    document.getElementById('email-preview-button').addEventListener('click', async function () {
        var result;
        try {
            result = await send('/settings/email-texts/' + form.dataset.kind + '/preview', { subject: subject.value, body: getBody(), isHtml: isHtml.checked });
        } catch (error) {
            result = { error: "The preview didn't work. Is the app running?", subject: '', body: '', isHtml: false };
        }
        var problem = document.getElementById('email-preview-error');
        var frame = document.getElementById('email-preview-html');
        var text = document.getElementById('email-preview-text');
        problem.hidden = !result.error;
        problem.textContent = result.error || '';
        document.getElementById('email-preview-subject').textContent = result.subject;
        frame.hidden = !result.isHtml;
        text.hidden = result.isHtml;
        frame.srcdoc = result.isHtml ? result.body : '';
        text.textContent = result.isHtml ? '' : result.body;
        var preview = document.getElementById('email-preview');
        preview.hidden = false;
        preview.scrollIntoView({ block: 'nearest' });
    });

    if (isHtml.checked) {
        openEditor();
        // The editor can write the same HTML in another way
        textarea.value = textarea.defaultValue = getBody();
    }
})();
