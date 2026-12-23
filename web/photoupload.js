/*
 * Photo Gallery Pro: the photoupload shortcode (shortcode-upload.lava).
 * Steps: event -> upload -> details -> done (data-step on .pgp-upload).
 *
 * Server calls, all existing and all checked again on the server:
 *   POST /FileUploader.ashx?isBinaryFile=T&fileTypeGuid=…&IsTemporary=false   Rock's uploader (one file each)
 *   POST /api/v2/lava-app/1/photo-gallery-pro/duplicates   names already in the gallery (skip same name and size)
 *   POST /api/v2/lava-app/1/photo-gallery-pro/batch        event link and preset keywords per photo; details for the whole upload
 *   POST /api/dev_uplands/PhotoGalleryPro/Process          start thumbnails, mid-res and metadata import
 * Lava endpoints get the same CSRF header Helix adds to htmx requests.
 */
(function () {
    'use strict';

    var APP = '/api/v2/lava-app/1/photo-gallery-pro/';
    var PROCESS_URL = '/api/dev_uplands/PhotoGalleryPro/Process';
    var BATCH_SIZE = 400;

    var SUPPORTED = ['jpg', 'jpeg', 'jpe', 'png', 'gif', 'tif', 'tiff', 'bmp', 'webp'];
    var CAMERA = ['heic', 'heif', 'cr2', 'cr3', 'crw', 'nef', 'nrw', 'arw', 'srf', 'sr2', 'dng', 'raf', 'orf', 'rw2', 'pef', 'srw', 'x3f', 'raw', '3fr', 'iiq', 'erf', 'mos'];

    function ready(fn) {
        if (document.readyState === 'loading') { document.addEventListener('DOMContentLoaded', fn); } else { fn(); }
    }

    ready(function () {
        var root = document.getElementById('pgp-upload');
        if (!root || root.dataset.bound) { return; }
        root.dataset.bound = '1';

        function q(selector) { return root.querySelector(selector); }
        function qa(selector) { return Array.prototype.slice.call(root.querySelectorAll(selector)); }

        var fileTypeGuid = root.dataset.fileType;
        var presetEvent = root.dataset.presetEvent || '';
        var presetKeywords = root.dataset.keywords || '';

        var state = {
            event: presetEvent,
            queue: [],        // items waiting to upload
            items: [],        // every row this round
            uploaded: [],     // Guids added this round
            busy: false
        };

        /* ---------- Helpers ---------- */

        function setStep(step) {
            root.dataset.step = step;
            var panel = q('[data-step-panel~="' + step + '"]');
            var heading = panel && panel.querySelector('.pgp-upload__heading');
            if (heading) { heading.setAttribute('tabindex', '-1'); heading.focus({ preventScroll: true }); }
            if (root.getBoundingClientRect().top < 0) { root.scrollIntoView({ behavior: 'smooth', block: 'start' }); }
        }

        function post(url, data) {
            return fetch(url, {
                method: 'POST',
                credentials: 'same-origin',
                headers: {
                    'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                    'X-Helix-CSRF-Protection': 'true',
                    'HX-Request': 'true'
                },
                body: new URLSearchParams(data).toString()
            }).then(function (response) {
                return response.text().then(function (text) {
                    if (!response.ok) { throw new Error('The server answered ' + response.status + '.'); }
                    return text;
                });
            });
        }

        function replyText(html) {
            var t = document.createElement('template');
            t.innerHTML = html;
            return { ok: !!t.content.querySelector('.pgp-saved'), text: t.content.textContent.trim().replace(/\s+/g, ' ') };
        }

        function extension(name) {
            var dot = String(name).lastIndexOf('.');
            return dot > 0 ? String(name).slice(dot + 1).toLowerCase() : '';
        }

        function sizeText(bytes) {
            if (!(bytes > 0)) { return ''; }
            if (bytes < 1024 * 1024) { return Math.max(1, Math.round(bytes / 1024)) + ' KB'; }
            return (bytes / 1024 / 1024).toFixed(1) + ' MB';
        }

        /* The name Rock stores (FileUploader.ashx: ScrubFileName, then ReplaceSpecialCharacters("_")) */
        function storedName(name) {
            return String(name).split(/[\\/]/).pop()
                .replace(/[\x00-\x1f"<>|:*?]/g, '')
                .replace(/ /g, '_')
                .replace(/[#()&%]/g, '')
                .replace(/[^0-9A-Za-z._]/g, '_');
        }

        function plural(n, word) { return n + ' ' + word + (n === 1 ? '' : 's'); }

        /* ---------- Step 1: event ---------- */

        var filter = q('#pgp-upload-event-filter');
        var continueButton = q('.pgp-upload__continue');
        var picker = q('.pgp-upload__event-picker');
        var pickButton = q('.pgp-upload__pick-event');
        var eventChoice = q('.pgp-upload__event-choice');

        /* "Yes, choose event" swaps the two buttons for the event list (and the question for
           "Which event…"); Back swaps them back */
        var eventHeading = q('#pgp-upload-event-title');
        var askText = eventHeading ? eventHeading.textContent : '';
        function showPicker(open) {
            if (!picker) { return; }
            if (eventHeading) { eventHeading.textContent = open ? (eventHeading.getAttribute('data-picking-text') || askText) : askText; }
            picker.classList.toggle('pgp-upload__hidden', !open);
            eventChoice.classList.toggle('pgp-upload__hidden', open);
            root.classList.toggle('is-picking-event', open);
            pickButton.setAttribute('aria-expanded', open ? 'true' : 'false');
            if (open && filter) { filter.focus(); } else if (!open) { pickButton.focus(); }
        }
        if (pickButton) { pickButton.addEventListener('click', function () { showPicker(true); }); }
        var backButton = q('.pgp-upload__event-back');
        if (backButton) { backButton.addEventListener('click', function () { showPicker(false); }); }
        if (filter) {
            /* No list until they search (2+ letters): picking an event should be deliberate.
               Events that ended over 90 days ago only count with "Show older events" ticked. */
            var older = q('#pgp-upload-older');
            var eventHelp = q('#pgp-upload-event-help');
            var recentText = eventHelp ? eventHelp.textContent : '';
            filter.addEventListener('input', function () {
                var words = filter.value.toLowerCase().split(/\s+/).filter(Boolean);
                var searching = words.join('').length >= 2;
                var withOlder = !!(older && older.checked);
                var shown = 0;
                qa('.pgp-upload__event').forEach(function (li) {
                    var text = li.textContent.toLowerCase();
                    var match = searching && (withOlder || !li.hasAttribute('data-older'))
                        && words.every(function (w) { return text.indexOf(w) >= 0; });
                    li.classList.toggle('pgp-upload__hidden', !match);
                    if (match) { shown++; }
                    /* A choice that drops out of the list is no longer chosen */
                    var radio = li.querySelector('input[type="radio"]');
                    if (!match && radio && radio.checked) {
                        radio.checked = false;
                        li.classList.remove('is-selected');
                        continueButton.disabled = true;
                    }
                });
                q('.pgp-upload__events').classList.toggle('pgp-upload__hidden', !shown);
                var none = q('.pgp-upload__none');
                if (none) { none.classList.toggle('pgp-upload__hidden', !searching || shown > 0); }
            });
            if (older) {
                older.addEventListener('change', function () {
                    if (eventHelp) { eventHelp.textContent = older.checked ? (eventHelp.getAttribute('data-older-text') || recentText) : recentText; }
                    filter.dispatchEvent(new Event('input'));
                    filter.focus();
                });
            }
            filter.dispatchEvent(new Event('input'));
        }
        root.addEventListener('change', function (e) {
            if (e.target.name === 'pgp-upload-event') {
                continueButton.disabled = false;
                qa('.pgp-upload__event').forEach(function (li) { li.classList.toggle('is-selected', li.contains(e.target)); });
            }
        });
        /* Enter in a text box would submit Rock's page form */
        root.addEventListener('keydown', function (e) {
            if (e.key === 'Enter' && e.target.tagName === 'INPUT' && e.target.type !== 'file') { e.preventDefault(); }
        });

        function chooseEvent(guid, label) {
            state.event = guid;
            q('.pgp-upload__chosen-name').textContent = label;
            setStep('upload');
        }
        if (continueButton) {
            continueButton.addEventListener('click', function () {
                var picked = q('input[name="pgp-upload-event"]:checked');
                if (picked) { chooseEvent(picked.value, picked.dataset.name || ''); }
            });
        }
        q('.pgp-upload__no-event').addEventListener('click', function () { chooseEvent('', 'No event'); });
        var change = q('.pgp-upload__change');
        if (change) {
            change.addEventListener('click', function () {
                if (state.items.length) { return; }
                setStep('event');
            });
        }

        /* ---------- Step 2: choosing files ---------- */

        var zone = q('.pgp-upload__zone');
        var list = q('.pgp-upload__list');

        /* Hidden files and folders (.DS_Store, __MACOSX, Thumbs.db) are left out quietly */
        function isJunk(path) {
            return String(path).split('/').some(function (part) {
                return part.charAt(0) === '.' || part === '__MACOSX' || /^thumbs\.db$/i.test(part) || /^desktop\.ini$/i.test(part);
            });
        }

        /* Every file in a dropped folder, however deep (readEntries returns up to 100 at a time) */
        function entryFiles(entry) {
            if (!entry) { return Promise.resolve([]); }
            if (entry.isFile) {
                return new Promise(function (resolve) {
                    entry.file(function (file) {
                        resolve(isJunk(entry.fullPath || file.name) ? [] : [file]);
                    }, function () { resolve([]); });
                });
            }
            if (!entry.isDirectory || isJunk(entry.name)) { return Promise.resolve([]); }
            var reader = entry.createReader();
            var all = [];
            return new Promise(function (resolve) {
                (function readMore() {
                    reader.readEntries(function (batch) {
                        if (!batch.length) {
                            Promise.all(all.map(entryFiles)).then(function (lists) {
                                resolve([].concat.apply([], lists));
                            });
                            return;
                        }
                        all = all.concat(Array.prototype.slice.call(batch));
                        readMore();
                    }, function () { resolve([]); });
                })();
            });
        }

        qa('.pgp-upload__input').forEach(function (input) {
            input.addEventListener('change', function () {
                var files = Array.prototype.filter.call(input.files || [], function (f) {
                    return !isJunk(f.webkitRelativePath || f.name);
                });
                input.value = '';
                addFiles(files);
            });
        });

        var dragDepth = 0;
        function overUpload() { return root.dataset.step === 'upload'; }
        root.addEventListener('dragenter', function (e) {
            e.preventDefault();
            if (!overUpload()) { return; }
            dragDepth++;
            zone.classList.add('is-dragover');
        });
        root.addEventListener('dragover', function (e) {
            e.preventDefault();
            if (e.dataTransfer) { e.dataTransfer.dropEffect = overUpload() ? 'copy' : 'none'; }
        });
        root.addEventListener('dragleave', function () {
            dragDepth = Math.max(0, dragDepth - 1);
            if (!dragDepth) { zone.classList.remove('is-dragover'); }
        });
        root.addEventListener('drop', function (e) {
            e.preventDefault();
            dragDepth = 0;
            zone.classList.remove('is-dragover');
            if (!overUpload() || !e.dataTransfer) { return; }
            var items = e.dataTransfer.items;
            /* Entries must be read during the drop event itself */
            var plain = Array.prototype.filter.call(e.dataTransfer.files || [], function (f) { return !isJunk(f.name); });
            var entries = items && items.length && items[0].webkitGetAsEntry
                ? Array.prototype.map.call(items, function (item) { return item.kind === 'file' ? item.webkitGetAsEntry() : null; }).filter(Boolean)
                : [];
            if (entries.length) {
                Promise.all(entries.map(entryFiles)).then(function (lists) { addFiles([].concat.apply([], lists)); });
            } else {
                addFiles(plain);
            }
        });

        /* ---------- Step 2: rows ---------- */

        function makeRow(file, status, text) {
            var item = { file: file, row: document.createElement('li') };
            item.row.className = 'pgp-upload__item';
            item.row.innerHTML = '<span class="pgp-upload__name"></span><span class="pgp-upload__size"></span>' +
                '<span class="pgp-upload__status"></span>';
            item.row.querySelector('.pgp-upload__name').textContent = file.webkitRelativePath || file.name;
            item.row.querySelector('.pgp-upload__size').textContent = sizeText(file.size);
            setRow(item, status, text);
            list.appendChild(item.row);
            state.items.push(item);
            return item;
        }

        function setRow(item, status, text) {
            item.status = status;
            item.row.dataset.state = status;
            item.row.querySelector('.pgp-upload__status').textContent = text || '';
        }

        function addFiles(files) {
            if (!files.length) { return; }
            var photos = [];
            files.forEach(function (file) {
                var ext = extension(file.name);
                if (SUPPORTED.indexOf(ext) >= 0) {
                    photos.push(file);
                } else if (CAMERA.indexOf(ext) >= 0) {
                    makeRow(file, 'rejected', 'Not accepted: export as JPEG');
                } else if (file.type && file.type.indexOf('image/') === 0) {
                    makeRow(file, 'rejected', 'Not accepted: ' + (ext ? ext.toUpperCase() + ' files aren’t supported' : 'unknown type'));
                }
                /* Anything else (documents, sidecar files) is left out without a row */
            });
            if (!photos.length) { summarize(); return; }
            root.classList.remove('is-adding-more');

            var items = photos.map(function (file) { return makeRow(file, 'waiting', 'Waiting'); });
            summarize();
            if (change) { change.disabled = true; }

            /* Same name and size as a photo already in the gallery: skipped, with Upload anyway */
            checkDuplicates(items).then(function () {
                items.forEach(function (item) { if (item.status === 'waiting') { state.queue.push(item); } });
                summarize();
                pump();
            });
        }

        function checkDuplicates(items) {
            var names = items.map(function (item) { return storedName(item.file.name); });
            return post(APP + 'duplicates', { names: names.join('/') }).then(function (text) {
                var byName = {};
                JSON.parse(text.trim() || '[]').forEach(function (photo) {
                    (byName[photo.name] = byName[photo.name] || []).push(photo);
                });
                items.forEach(function (item) {
                    var matches = byName[storedName(item.file.name).toLowerCase()] || [];
                    var same = matches.some(function (photo) { return photo.size === item.file.size; });
                    if (same) {
                        setRow(item, 'skipped', 'Already in the gallery');
                        var again = document.createElement('button');
                        again.type = 'button';
                        again.className = 'btn btn-link btn-xs pgp-upload__anyway';
                        again.textContent = 'Upload anyway';
                        again.addEventListener('click', function () {
                            again.remove();
                            setRow(item, 'waiting', 'Waiting');
                            state.queue.push(item);
                            summarize();
                            pump();
                        });
                        item.row.querySelector('.pgp-upload__status').after(again);
                    }
                });
            }).catch(function () { /* No check possible: upload them all */ });
        }

        /* ---------- Step 2: uploading, one at a time ---------- */

        function pump() {
            if (state.busy) { return; }
            var item = state.queue.shift();
            if (!item) { summarize(); return; }
            state.busy = true;
            root.classList.add('is-uploading');
            summarize();
            uploadOne(item).then(function (guid) {
                if (!guid) { return; }
                state.uploaded.push(guid);
                var steps = [];
                /* The event and the shortcode's keywords go on each photo as it lands, so Skip or
                   closing the page after uploading can't lose them; step 3 only adds what's typed there */
                if (state.event || presetKeywords) {
                    steps.push(post(APP + 'batch', { guids: guid, apply: '1', mode: 'add', events: state.event, newkeywords: presetKeywords, ispublic: '' })
                        .then(function (html) { if (!replyText(html).ok) { throw new Error(); } })
                        .catch(function () {
                            setRow(item, 'added', state.event ? 'Added, but not linked to the event' : 'Added, but without its keywords');
                            item.row.dataset.state = 'warning'; /* still counted as added, but listed */
                        }));
                }
                steps.push(fetch(PROCESS_URL, { method: 'POST', credentials: 'same-origin', body: '' }).catch(function () { }));
                return Promise.all(steps);
            }).then(function () {
                state.busy = false;
                if (!state.queue.length) { root.classList.remove('is-uploading'); }
                pump();
            });
        }

        function uploadOne(item) {
            return new Promise(function (resolve) {
                setRow(item, 'uploading', 'Uploading');
                item.loaded = 0;
                var data = new FormData();
                data.append('file', item.file, item.file.name);
                var xhr = new XMLHttpRequest();
                xhr.open('POST', '/FileUploader.ashx?isBinaryFile=T&fileTypeGuid=' + encodeURIComponent(fileTypeGuid) + '&IsTemporary=false');
                xhr.upload.onprogress = function (e) {
                    if (e.lengthComputable) {
                        item.loaded = e.loaded / e.total * item.file.size;
                        updateTotal();
                    }
                };
                xhr.onload = function () {
                    var result = null;
                    try { result = JSON.parse(xhr.responseText); } catch (err) { }
                    if (xhr.status === 200 && result && result.Guid) {
                        setRow(item, 'added', 'Added');
                        resolve(String(result.Guid).toLowerCase());
                    } else {
                        var reason = xhr.status === 401 || xhr.status === 403 ? 'Not allowed' :
                            xhr.status === 404 || xhr.status === 413 ? 'Too large' : 'Failed';
                        setRow(item, 'failed', reason);
                        resolve(null);
                    }
                };
                xhr.onerror = function () { setRow(item, 'failed', 'Network error'); resolve(null); };
                xhr.send(data);
            });
        }

        function count(status) { return state.items.filter(function (i) { return i.status === status; }).length; }

        /* One bar for the whole round, by bytes; failed files count as done */
        var totalBar = q('.pgp-upload__total');
        function updateTotal() {
            var total = 0, done = 0;
            state.items.forEach(function (i) {
                if (i.status === 'skipped' || i.status === 'rejected') { return; }
                total += i.file.size;
                done += i.status === 'added' || i.status === 'failed' ? i.file.size : i.status === 'uploading' ? (i.loaded || 0) : 0;
            });
            totalBar.value = total ? Math.round(done / total * 100) : 0;
        }

        function summarize() {
            var added = count('added'), skipped = count('skipped'), rejected = count('rejected'), failed = count('failed');
            var waiting = count('waiting') + count('uploading');
            var all = added + failed + waiting;
            var parts = [];
            if (waiting) { parts.push('Uploading ' + Math.min(added + failed + 1, all) + ' / ' + all); }
            else if (all) { parts.push(added + ' / ' + all + ' uploaded'); }
            if (skipped) { parts.push(skipped + ' skipped'); }
            if (rejected) { parts.push(rejected + ' not accepted'); }
            if (failed) { parts.push(failed + ' failed'); }
            q('.pgp-upload__summary').textContent = parts.join(' · ');
            root.classList.toggle('has-items', state.items.length > 0);
            /* Once photos are going up, the drop zone gives way to the progress bar */
            root.classList.toggle('is-started', all > 0);
            root.classList.toggle('is-done', all > 0 && !waiting);
            updateTotal();
            q('.pgp-upload__to-details').disabled = !!waiting || !state.uploaded.length;
        }

        window.addEventListener('beforeunload', function (e) {
            if (state.busy || state.queue.length) { e.preventDefault(); e.returnValue = ''; }
        });

        q('.pgp-upload__add-more').addEventListener('click', function () {
            root.classList.add('is-adding-more');
            zone.focus({ preventScroll: true });
            zone.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        });

        q('.pgp-upload__to-details').addEventListener('click', function () {
            if (state.busy || !state.uploaded.length) { return; }
            q('.pgp-upload__count').textContent = state.uploaded.length;
            var heading = q('#pgp-upload-details-title');
            if (heading) { heading.lastChild.textContent = state.uploaded.length === 1 ? ' photo' : ' photos'; }
            setStep('details');
        });

        /* ---------- Step 3: details ---------- */

        var errorBox = q('.pgp-upload__error');
        function showError(text) {
            errorBox.textContent = text || '';
            errorBox.classList.toggle('pgp-upload__hidden', !text);
        }

        q('.pgp-upload__save').addEventListener('click', function () {
            var button = this;
            var keywords = q('#pgp-upload-keywords').value
                .split(',').map(function (k) { return k.trim(); }).filter(Boolean).join(',');
            /* Audiences come only from the shortcode's audience parameter (hidden inputs) */
            var audience = qa('input[name="pgp-upload-audience"]').map(function (c) { return c.value; }).join(',');
            var pub = q('input[name="pgp-upload-public"]:checked');
            var photographer = q('#pgp-upload-photographer');
            var chunks = [];
            for (var i = 0; i < state.uploaded.length; i += BATCH_SIZE) { chunks.push(state.uploaded.slice(i, i + BATCH_SIZE)); }

            /* Saving can take a moment on a big upload: spinner and "Saving…" until it's done */
            var label = button.querySelector('.pgp-upload__save-text');
            button.disabled = true;
            button.setAttribute('aria-busy', 'true');
            q('.pgp-upload__skip').disabled = true;
            if (label) { label.textContent = 'Saving…'; }
            root.classList.add('is-saving');
            showError('');
            chunks.reduce(function (previous, guids) {
                return previous.then(function () {
                    return post(APP + 'batch', {
                        guids: guids.join(','), apply: '1', mode: 'add',
                        newkeywords: keywords, audience: audience,
                        ispublic: pub ? pub.value : '',
                        photographer: photographer ? photographer.value : ''
                    }).then(function (html) {
                        var reply = replyText(html);
                        if (!reply.ok) { throw new Error(reply.text || 'The details were not saved.'); }
                    });
                });
            }, Promise.resolve()).then(function () {
                finish();
            }).catch(function (error) {
                showError(error.message || 'The details were not saved.');
            }).then(function () {
                button.disabled = false;
                button.removeAttribute('aria-busy');
                q('.pgp-upload__skip').disabled = false;
                if (label) { label.textContent = 'Save details'; }
                root.classList.remove('is-saving');
            });
        });

        q('.pgp-upload__skip').addEventListener('click', finish);

        /* ---------- Done, and again ---------- */

        function finish() {
            var n = state.uploaded.length;
            var name = q('.pgp-upload__chosen-name').textContent;
            q('.pgp-upload__done-title').textContent = plural(n, 'photo') + ' added' + (state.event && name ? ' from ' + name : '');
            setStep('done');
        }

        q('.pgp-upload__again').addEventListener('click', function () {
            state.items = [];
            state.queue = [];
            state.uploaded = [];
            list.innerHTML = '';
            q('.pgp-upload__summary').textContent = '';
            root.classList.remove('has-items', 'is-started', 'is-done', 'is-adding-more');
            q('#pgp-upload-keywords').value = '';
            showError('');
            if (change) { change.disabled = false; }
            if (presetEvent) {
                summarize();
                setStep('upload');
                return;
            }
            state.event = '';
            qa('input[name="pgp-upload-event"]').forEach(function (r) { r.checked = false; });
            qa('.pgp-upload__event').forEach(function (li) { li.classList.remove('is-selected'); });
            if (continueButton) { continueButton.disabled = true; }
            if (filter) { filter.value = ''; filter.dispatchEvent(new Event('input')); }
            if (picker) { picker.classList.add('pgp-upload__hidden'); eventChoice.classList.remove('pgp-upload__hidden'); root.classList.remove('is-picking-event'); pickButton.setAttribute('aria-expanded', 'false'); }
            summarize();
            setStep('event');
        });

        summarize();
    });
})();
