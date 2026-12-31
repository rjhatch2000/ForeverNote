// Turns the text of the note into an editor, and saves the form while the page stays open.
(function () {
    var SAVE_DELAY = 1000; // After the last change
    var MAX_SAVE_DELAY = 5000; // While changes keep coming
    var RETRY_DELAY = 10000;
    var MAX_KEEPALIVE_BYTES = 60000; // Browsers send at most 64 KB while a page is closing

    var form = document.getElementById('note-form');
    var isSmall = form.dataset.isSmall === 'true'; // The scratchpad on the Home page
    var body = $('#Note_Body');
    var status = document.getElementById('note-status');
    var conflict = document.getElementById('note-conflict');
    var version = form.querySelector('[name=Version]');
    var noteId = form.querySelector('[name="Note.Id"]').value;
    var editorId = Array.from(crypto.getRandomValues(new Uint32Array(4))).join('-');

    // ---- Editor ----

    // Also in NoteBody.cs, which has the last word
    var TAGS = ('p div br hr span font b strong i em u s strike del sub sup h1 h2 h3 h4 h5 h6 blockquote pre code ul ol li a ' +
        'table thead tbody tfoot tr th td').split(' ');
    var TAGS_WITHOUT_TEXT = 'script style noscript template iframe object svg math title textarea select meta link head'.split(' ');
    var STYLES = ['font-weight', 'font-style', 'text-decoration-line', 'text-align'];

    // Pasted text keeps its structure, but not the fonts, sizes and colors of the page it came from
    function clean(html) {
        var pasted = new DOMParser().parseFromString(html, 'text/html');
        // Checklists of other programs
        pasted.querySelectorAll('ul > li > input[type=checkbox], ul > li > label > input[type=checkbox], ul > li > p > input[type=checkbox], ul > li[role=checkbox]').forEach(function (box) {
            var item = box.closest('li');
            item.parentNode.classList.add('checklist');
            item.classList.toggle('checked', box.hasAttribute('checked') || box.getAttribute('aria-checked') === 'true');
        });
        Array.from(pasted.body.querySelectorAll('*')).forEach(function (element) {
            var tag = element.localName;
            if (TAGS_WITHOUT_TEXT.includes(tag)) {
                element.remove();
                return;
            }
            if (!TAGS.includes(tag)) {
                element.replaceWith.apply(element, Array.from(element.childNodes));
                return;
            }
            var due = tag === 'li' && dueDates.isDate(element.dataset.due) && element.dataset.due;
            var repeat = dueDates.isRepeat(element.dataset.repeat) && element.dataset.repeat;
            var taskId = tag === 'li' && hasTask(element.dataset.task) && element.dataset.task;
            var className = ['checklist', 'checked'].find(function (name) { return element.classList.contains(name); });
            var styles = STYLES.map(function (name) { return [name, element.style.getPropertyValue(name)]; });
            Array.from(element.attributes).forEach(function (attribute) {
                var isLink = attribute.name === 'href' && /^(https?:|mailto:|tel:)/i.test(attribute.value.trim());
                if (!isLink && !['colspan', 'rowspan', 'start'].includes(attribute.name))
                    element.removeAttribute(attribute.name);
            });
            if (className && (tag === 'ul' || tag === 'li'))
                element.className = className;
            if (due)
                setDue(element, due, repeat);
            if (taskId)
                element.dataset.task = taskId;
            styles.forEach(function (style) {
                if (style[1] && !['normal', 'none', 'start', '400'].includes(style[1]))
                    element.style.setProperty(style[0], style[1]);
            });
        });
        // Comments, like the ones that Office adds
        var comments = [], walker = pasted.createTreeWalker(pasted.body, NodeFilter.SHOW_COMMENT);
        while (walker.nextNode())
            comments.push(walker.currentNode);
        comments.forEach(function (comment) { comment.remove(); });
        return pasted.body.innerHTML.trim();
    }

    // The item of a checklist that has this node. The lists inside a checklist are part of it.
    function getCheckItem(node) {
        var element = node && (node.nodeType === Node.ELEMENT_NODE ? node : node.parentElement);
        var item = element && element.closest('.note-editable li');
        return item && item.parentNode.localName === 'ul' && item.closest('ul.checklist') ? item : null;
    }

    // The lists of the selection that aren't in another list
    function getSelectedLists() {
        var selection = getSelection();
        if (selection.rangeCount === 0)
            return [];
        return Array.from(editable.querySelectorAll('ul, ol')).filter(function (list) {
            return !list.parentElement.closest('.note-editable li') && selection.getRangeAt(0).intersectsNode(list);
        });
    }

    // Like the list button of the editor, but that one doesn't know checklists
    function toggleList(context, isChecklist) {
        var editor = context.modules.editor;
        editor.beforeCommand();
        var node = getSelection().anchorNode;
        var current = node && (node.nodeType === Node.ELEMENT_NODE ? node : node.parentElement).closest('.note-editable ul, .note-editable ol');
        var isOther = current && (current.localName === 'ol' || !!current.closest('ul.checklist') !== isChecklist);
        if (!isOther || current.localName === 'ol') {
            // The editor adds the new items to a list right above or below, also when that is of the other kind
            var walls = [];
            editable.querySelectorAll('ul, ol').forEach(function (list) {
                if (list.contains(node) || !!list.closest('ul.checklist') === isChecklist && list.localName === 'ul')
                    return;
                var before = document.createComment(''), after = document.createComment('');
                list.before(before);
                list.after(after);
                walls.push(before, after);
            });
            editor.bullet.insertUnorderedList(editor.editable);
            walls.forEach(function (wall) { wall.remove(); });
        }
        getSelectedLists().forEach(function (list) {
            if (list.localName !== 'ul')
                return;
            list.classList.toggle('checklist', isChecklist);
            [list].concat(isChecklist ? [] : Array.from(list.querySelectorAll('.checked'))).forEach(function (element) {
                if (!isChecklist)
                    element.classList.remove('checked');
                if (!element.className)
                    element.removeAttribute('class');
            });
            if (!isChecklist)
                list.querySelectorAll('li').forEach(function (item) {
                    setDue(item, '');
                    item.removeAttribute('data-task');
                });
        });
        editor.afterCommand();
    }

    function setChecked(item, isChecked) {
        item.classList.toggle('checked', isChecked);
        if (!item.className)
            item.removeAttribute('class');
    }

    // A repeating item isn't checked when it is done, but gets its next date
    function toggleChecked(item) {
        if (hasTask(item.dataset.task)) {
            projectTasks.setDone(item.dataset.task, !item.classList.contains('checked'));
            return;
        }
        if (!item.classList.contains('checked') && dueDates.isDate(item.dataset.due) && dueDates.isRepeat(item.dataset.repeat)) {
            var next = dueDates.getNext(item.dataset.due, item.dataset.repeat);
            setDue(item, next.due, next.repeat);
            var rectangle = item.getBoundingClientRect();
            dueDates.showNext(new DOMRect(rectangle.left, rectangle.top, 0, 24), next.due);
        } else {
            setChecked(item, !item.classList.contains('checked'));
        }
        body.summernote('editor.afterCommand');
    }

    function setDue(item, due, repeat) {
        if (due)
            item.dataset.due = due;
        else
            item.removeAttribute('data-due');
        if (due && repeat)
            item.dataset.repeat = repeat;
        else
            item.removeAttribute('data-repeat');
    }

    // The place of the date is the padding right of the first line, see due-dates.css
    async function pickDue(item) {
        var rectangle = item.getBoundingClientRect();
        var width = 112;
        var selection = getSelection();
        var range = editable.contains(selection.anchorNode) && selection.getRangeAt(0).cloneRange();
        var chosen = await dueDates.pick(new DOMRect(rectangle.right - width, rectangle.top, width, 24), item.dataset.due, item.dataset.repeat);
        // Back to where the cursor was, also for undo
        if (range) {
            editable.focus({ preventScroll: true });
            selection.removeAllRanges();
            selection.addRange(range);
        }
        // The item may be gone by now
        if (!chosen || !editable.contains(item))
            return;
        setDue(item, chosen.due, chosen.repeat);
        body.summernote('editor.afterCommand');
    }

    // ---- Tasks of projects ----

    // A line of a checklist can stand for one: it has the id of the task, and that knows whether it is done. When the
    // task is gone or not linked to this note anymore, it is an ordinary line again.
    var taskIds, taskStyle;

    function hasTask(id) {
        return !!id && taskIds.includes(id);
    }

    function setTasks(ids) {
        taskIds = ids.split(' ').filter(Boolean);
        taskStyle = taskStyle || document.head.appendChild(document.createElement('style'));
        // With style rules, so the text itself doesn't change
        taskStyle.textContent = taskIds.map(function (id) {
            var item = '.checklist li[data-task="' + id + '"]';
            return item + ' { padding-right: 4rem; } ' +
                item + ' > :is(ul, ol) { margin-right: -4rem; width: calc(100% + 4rem); } ' +
                item + '::after { content: "Task \\203a"; position: absolute; right: 0; top: 0; line-height: 1.5rem; font-size: .875rem; display: inline-block; cursor: pointer; color: var(--bs-primary); } ' +
                '[data-bs-theme=dark] ' + item + '::after { color: #8bbcff; }';
        }).join('\n');
    }
    setTasks(form.dataset.taskIds || '');

    function joinWords(text) {
        return text.replace(/\s+/g, ' ').trim();
    }

    function getTexts(parent) {
        var texts = [], walker = document.createTreeWalker(parent, NodeFilter.SHOW_TEXT);
        while (walker.nextNode())
            texts.push(walker.currentNode);
        return texts;
    }

    // Without the items below it
    function getItemText(item) {
        return joinWords(getTexts(item).filter(function (text) { return getCheckItem(text) === item; })
            .map(function (text) { return text.data; }).join(''));
    }

    // What to make tasks of: whole lines of checklists, or else the selected text, or nothing
    function getTaskSource() {
        var selection = getSelection();
        if (selection.rangeCount === 0 || !editable.contains(selection.anchorNode) || !editable.contains(selection.focusNode))
            return {};
        if (selection.isCollapsed) {
            var item = getCheckItem(selection.anchorNode);
            return item && getItemText(item) ? { items: [item] } : {};
        }
        var range = selection.getRangeAt(0);
        var items = new Map(), isOnlyItems = true;
        getTexts(editable).forEach(function (text) {
            if (!range.intersectsNode(text))
                return;
            var part = text.data.substring(text === range.startContainer ? range.startOffset : 0, text === range.endContainer ? range.endOffset : text.length);
            if (!part.trim())
                return;
            var item = getCheckItem(text);
            if (item)
                items.set(item, (items.get(item) || '') + part);
            else
                isOnlyItems = false;
        });
        var isWhole = items.size > 1 || Array.from(items).some(function (entry) { return joinWords(entry[1]) === getItemText(entry[0]); });
        if (isOnlyItems && isWhole)
            return { items: Array.from(items.keys()) };
        return { text: selection.toString().split('\n').map(joinWords).filter(Boolean).join('\n') };
    }

    function makeTasks() {
        var source = getTaskSource();
        if (!source.items) {
            noteTasks.open(source.text);
            return;
        }
        var items = source.items.filter(function (item) { return !item.classList.contains('checked') && !hasTask(item.dataset.task); });
        if (items.length === 0)
            alert('This is done, or a task already.');
        else
            noteTasks.open(items.map(getItemText).join('\n'), items);
    }

    // The date is on the task from now on
    function linkTasks(items, ids) {
        items.forEach(function (item, i) {
            item.dataset.task = ids[i];
            setDue(item, '');
        });
        body.summernote('editor.afterCommand');
    }

    async function openTask(item) {
        if (await save())
            location.href = '/projects/tasks/' + item.dataset.task;
    }

    function createButton(icon, tooltip, click) {
        return $.summernote.ui.button({ contents: '<i class="' + icon + '"></i>', tooltip: tooltip, click: click }).render();
    }

    // Bootstrap only adds this to jQuery after the page is loaded, but the editor needs it now
    $.fn.tooltip = $.fn.tooltip || bootstrap.Tooltip.jQueryInterface;
    body.summernote({
        minHeight: isSmall ? null : 420, // The scratchpad has it in home.css
        dialogsInBody: true, // Not in the form: Enter would submit it
        disableDragAndDrop: true, // note-images.js adds images below the text
        allowClipboardImagePasting: false,
        toolbar: isSmall ? [
            ['font', ['bold', 'italic', 'strikethrough']],
            ['para', ['bullets', 'checklist', 'due']],
            ['insert', ['link']]
        ] : [
            ['history', ['undo', 'redo']],
            ['style', ['style']],
            ['font', ['bold', 'italic', 'underline', 'strikethrough', 'clear']],
            ['color', ['color']],
            ['para', ['bullets', 'ol', 'checklist', 'due', 'task', 'paragraph']],
            ['insert', ['link', 'hr']]
        ],
        buttons: {
            bullets: function (context) {
                return createButton('note-icon-unorderedlist', 'Unordered list', function () { toggleList(context, false); });
            },
            checklist: function (context) {
                return createButton('far fa-check-square', 'Checklist (Ctrl+Enter checks an item)', function () { toggleList(context, true); });
            },
            due: function (context) {
                return createButton('far fa-calendar-alt', 'Due date of a checklist item', function () {
                    if (!getCheckItem(getSelection().anchorNode))
                        toggleList(context, true);
                    var item = getCheckItem(getSelection().anchorNode);
                    if (item && hasTask(item.dataset.task))
                        openTask(item); // It has the date
                    else if (item)
                        pickDue(item);
                });
            },
            task: function () {
                return createButton('fas fa-tasks', 'Make a task of the selected text or checklist item', makeTasks);
            }
        },
        styleTags: ['p', 'h2', 'h3', 'h4', 'blockquote', 'pre'],
        popover: { image: [], air: [], link: [['link', ['linkDialogShow', 'unlink']]] },
        callbacks: { onChange: changed }
    });

    var editable = form.querySelector('.note-editable');
    editable.setAttribute('aria-label', 'Body');
    form.querySelector('label[for=Note_Body]').addEventListener('click', function () { body.summernote('focus'); });
    editable.addEventListener('paste', function (event) {
        var data = event.clipboardData;
        var html = data.getData('text/html');
        // Only a picture: note-images.js adds it
        if (!html || data.files.length > 0 && !data.types.includes('text/plain'))
            return;
        event.preventDefault();
        event.stopImmediatePropagation();
        html = clean(html);
        // The editor pastes at the place it remembers, which can be an old one
        body.summernote('editor.setLastRange');
        if (html)
            body.summernote('pasteHTML', html);
        else
            document.execCommand('insertText', false, data.getData('text/plain'));
    }, true);

    // The box of an item is left of its first line
    function getClickedBox(event) {
        var item = event.button === 0 && getCheckItem(event.target);
        if (!item)
            return null;
        var rectangle = item.getBoundingClientRect();
        var size = parseFloat(getComputedStyle(item).paddingLeft);
        return event.clientX < rectangle.left + size && event.clientY < rectangle.top + size ? item : null;
    }

    function getClickedDue(event) {
        var item = event.button === 0 && getCheckItem(event.target);
        if (!item || !item.dataset.due && !hasTask(item.dataset.task))
            return null;
        var rectangle = item.getBoundingClientRect();
        return event.clientX > rectangle.right - parseFloat(getComputedStyle(item).paddingRight) && event.clientY < rectangle.top + 28 ? item : null;
    }

    // Keeps the cursor where it is, and the keyboard of a phone closed
    editable.addEventListener('mousedown', function (event) {
        if (getClickedBox(event) || getClickedDue(event))
            event.preventDefault();
    });
    editable.addEventListener('click', function (event) {
        var item = getClickedDue(event);
        if (item) {
            if (hasTask(item.dataset.task))
                openTask(item);
            else
                pickDue(item);
            return;
        }
        item = getClickedBox(event);
        if (item)
            toggleChecked(item);
    });
    editable.addEventListener('keydown', function (event) {
        var item = event.key === 'Enter' && !event.isComposing && getCheckItem(getSelection().anchorNode);
        if (!item)
            return;
        if (event.ctrlKey || event.metaKey) {
            // Otherwise the editor adds a line
            event.preventDefault();
            event.stopImmediatePropagation();
            toggleChecked(item);
        } else if ((item.classList.contains('checked') || item.dataset.due || item.dataset.task) && !event.shiftKey) {
            // The editor makes the new item a copy of this one, but an empty item isn't done yet and only one has the date and the task
            setTimeout(function () {
                var added = getCheckItem(getSelection().anchorNode);
                if (!added || added === item)
                    return;
                var previous = added.previousElementSibling;
                var isPreviousEmpty = previous && previous.textContent.trim() === '';
                [added, previous].forEach(function (one) {
                    if (one && one.textContent.trim() === '')
                        setChecked(one, false);
                });
                var copy = isPreviousEmpty ? previous : added;
                setDue(copy, '');
                copy.removeAttribute('data-task');
                changed();
            });
        }
    }, true);

    // ---- Saving ----

    function getContent() {
        var data = new FormData(form);
        data.set('Note.Body', body.summernote('isEmpty') ? '' : body.summernote('code'));
        data.delete('Version');
        return data;
    }

    function serialize(content) {
        return JSON.stringify(Array.from(content.entries()));
    }

    dueDates.show(form);
    var saved = serialize(getContent());
    var saveNumber = 0;
    var timer, firstChange, running, isBlocked, isLeaving, hasFailed;

    function isDirty() {
        return serialize(getContent()) !== saved;
    }

    function show(text, isError) {
        status.textContent = text;
        status.className = 'ms-2 ' + (isError ? 'text-danger' : 'text-muted');
    }

    // Gray when there is nothing to save
    var saveButton = form.querySelector('.btn-save');
    function showSaveButton() {
        if (saveButton)
            saveButton.disabled = !isDirty();
    }

    function changed() {
        dueDates.show(form);
        // The editor also calls this while it starts
        if (saved === undefined)
            return;
        showSaveButton();
        if (isBlocked || isLeaving)
            return;
        if (!isDirty()) {
            clearTimeout(timer);
            firstChange = undefined;
            if (!running)
                show(saveNumber > 0 ? 'Saved' : '');
            return;
        }
        if (!hasFailed)
            show('Not saved yet');
        firstChange = firstChange || Date.now();
        schedule(Math.max(0, Math.min(SAVE_DELAY, firstChange + MAX_SAVE_DELAY - Date.now())));
    }

    function schedule(delay) {
        clearTimeout(timer);
        timer = setTimeout(save, delay);
    }

    function send(content, keepalive) {
        content.set('Version', version.value);
        content.set('EditorId', editorId);
        content.set('SaveNumber', ++saveNumber);
        return fetch('/Notes/AutoSave', { method: 'POST', body: content, keepalive: keepalive });
    }

    // Resolves to whether everything on the page is saved
    async function save() {
        clearTimeout(timer);
        if (running) {
            await running;
            return save();
        }
        if (isBlocked)
            return false;
        if (!isDirty()) {
            show('Saved');
            return true;
        }
        running = saveOnce();
        var isSaved = await running;
        running = undefined;
        if (isSaved && isDirty())
            changed();
        return isSaved;
    }

    // Does something that changes the note on the server, while nothing is being saved. Resolves to false when it can't.
    async function hold(action) {
        if (!await save())
            return false;
        while (running)
            await running;
        running = action();
        try {
            await running;
        } finally {
            running = undefined;
        }
        changed();
        return true;
    }

    // The server did the same with the text it has
    function setTaskDone(id, isDone, newVersion) {
        var isSame = !isDirty();
        editable.querySelectorAll('li[data-task="' + id + '"]').forEach(function (item) { setChecked(item, isDone); });
        version.value = newVersion;
        if (isSame)
            saved = serialize(getContent());
        showSaveButton();
    }

    async function saveOnce() {
        var content = getContent();
        var serialized = serialize(content);
        firstChange = undefined;
        if (!hasFailed)
            show('Saving...');

        var response, result, refusal;
        try {
            response = await send(content, false);
            // Over a limit. A text that is shorter can be saved again.
            if (response.status === 403)
                refusal = await response.text();
            if (response.ok && !response.redirected || response.status === 409)
                result = await response.json();
        } catch {
            response = undefined;
        }

        if (response && response.status === 409) {
            block('');
            version.dataset.other = result.version;
            conflict.classList.remove('d-none');
            conflict.scrollIntoView({ block: 'nearest' });
            return false;
        }
        if (response && response.status === 404) {
            block('Not saved: this note was deleted.');
            return false;
        }
        if (refusal) {
            hasFailed = true;
            show('Not saved: ' + refusal, true);
            return false;
        }
        if (!result) {
            hasFailed = true;
            show('Not saved: ' + (!response ? 'the server could not be reached.'
                : response.redirected ? 'you are signed out. Sign in again in another tab.'
                : 'something went wrong on the server.') + ' Trying again soon.', true);
            if (!isLeaving)
                schedule(RETRY_DELAY);
            return false;
        }

        hasFailed = false;
        saved = serialized;
        version.value = result.version;
        show('Saved');
        showSaveButton();
        update(result, content);
        return true;
    }

    function block(message) {
        isBlocked = true;
        clearTimeout(timer);
        show(message, true);
    }

    // Shows what was saved in the rest of the page
    var notebookId = form.querySelector('[name="Note.NotebookId"]').value;
    function update(result, content) {
        showPinned(noteId, content.getAll('Note.ShowOnHomePage').includes('true'), result.pinnedCount);
        showMenuCount('Tasks', result.taskCount);

        // The menu counts the notes per notebook
        if (content.get('Note.NotebookId') !== notebookId) {
            notebookId = content.get('Note.NotebookId');
            if (!isLeaving && !isDirty()) {
                location.replace(result.path);
                return;
            }
        }

        if (isSmall)
            return; // Nothing else of the note is on the page
        document.title = (result.title.trim() ? result.title + ' - ' : '') + document.body.dataset.appName;
        var card = document.getElementById(noteId);
        var heading = document.getElementById('note-page-title');
        if (heading)
            heading.textContent = result.title;
        if (card) {
            card.querySelector('.note-title').textContent = result.title;
            card.querySelector('.note-short-body').textContent = result.shortBody;
        }
        [form, card].forEach(function (parent) {
            if (parent)
                showTags(parent.querySelector('.note-tags'), result.tags);
        });
        var time = document.querySelector('#note-updated time');
        if (time) {
            time.dateTime = result.updatedOn;
            showTime(time);
        }
    }

    // As in _NoteTags.cshtml
    function showTags(element, tags) {
        element.textContent = '';
        if (tags.length === 0)
            return;
        var list = document.createElement('div');
        list.className = 'mt-2';
        tags.forEach(function (tag) {
            var link = document.createElement('a');
            link.className = 'badge text-bg-info text-wrap text-break';
            link.href = tag.url;
            link.textContent = tag.name;
            link.addEventListener('click', function (event) { event.stopPropagation(); });
            list.append(link, ' ');
        });
        element.append(list);
    }

    form.addEventListener('input', function (event) {
        // Tags are saved when they are complete
        if (event.target.name !== 'Tags')
            changed();
        else
            showSaveButton();
    });
    form.addEventListener('change', changed);
    showSaveButton();

    form.addEventListener('submit', async function (event) {
        event.preventDefault();
        var button = event.submitter;
        if (!button || !/\/delete$/i.test(button.formAction)) {
            save();
            return;
        }
        // Its last changes go to the trash with it, and no save may come after that
        button.disabled = true;
        isLeaving = true;
        await save();
        form.action = button.formAction;
        form.submit();
    });

    document.addEventListener('keydown', function (event) {
        if ((event.ctrlKey || event.metaKey) && !event.altKey && event.key.toLowerCase() === 's') {
            event.preventDefault();
            save();
        }
    });

    conflict.addEventListener('click', function (event) {
        var action = event.target.dataset.action;
        if (action === 'load') {
            isLeaving = true;
            location.reload();
        } else if (action === 'keep') {
            version.value = version.dataset.other;
            conflict.classList.add('d-none');
            isBlocked = false;
            save();
        }
    });

    // For tasks.js, which changes checklists of notes that may be open here
    window.noteEditor = {
        noteId: noteId,
        save: save,
        hold: hold,
        hasTask: hasTask,
        setTasks: setTasks,
        setTaskDone: setTaskDone,
        linkTasks: linkTasks,
        reload: function () {
            isLeaving = true;
            location.reload();
        }
    };

    if (location.hash === '#scratchpad') {
        history.replaceState(null, '', location.pathname);
        body.summernote('focus');
    }

    // ---- Leaving the page ----

    function getSize(content) {
        return Array.from(content.values()).reduce(function (size, value) { return size + new Blob([value]).size + 200; }, 0);
    }

    // The page for paper has what is stored
    var print = document.getElementById('note-print');
    if (print) {
        print.addEventListener('click', async function (event) {
            event.preventDefault();
            if (await save())
                location.href = print.href;
            else
                alert('The note can\'t be printed, because the changes are not saved.');
        });
    }

    window.addEventListener('beforeunload', function (event) {
        // Everything else is saved while the page closes
        if (!isLeaving && isDirty() && (isBlocked || hasFailed || getSize(getContent()) > MAX_KEEPALIVE_BYTES)) {
            if (!isBlocked)
                save();
            event.preventDefault();
        }
    });

    window.addEventListener('pagehide', function () {
        if (isLeaving || isBlocked || !isDirty())
            return;
        var content = getContent();
        if (getSize(content) <= MAX_KEEPALIVE_BYTES)
            send(content, true).catch(function () { });
    });

    // Phones can close a page in the background without telling it
    document.addEventListener('visibilitychange', function () {
        if (document.visibilityState === 'hidden' && !isLeaving && !isBlocked && isDirty())
            save();
    });

    // The browser kept the page as it was when it was left, but the note may have changed since
    window.addEventListener('pageshow', function (event) {
        if (event.persisted)
            location.reload();
    });
})();
