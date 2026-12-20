/*
 * Photo Gallery Pro: "Insert from Photo Gallery Pro" for Rock's HTML editor.
 *
 * Adds a toolbar button to every Summernote editor on the page (HTML Content block,
 * content channel items, ...). The button opens a panel that browses the gallery
 * (search, rating filter, sort), then inserts an <img> tag at the cursor. Works in
 * the visual editor and in Rock's code editor mode. With an image selected in the
 * visual editor, the panel replaces that image instead.
 *
 * It also runs the "Photo Gallery Pro Photo" attribute's edit controls: Choose from gallery /
 * Change opens the same panel in "choose" mode, which stores the photo's Guid instead of
 * inserting HTML.
 * - WebForms screens: PhotoPicker.cs renders the control; a click handler here drives it.
 * - Obsidian screens: this file registers the field type with Obsidian's field type registry
 *   (registerFieldType from @Obsidian/Utility/fieldTypes, not an official extension point).
 *   Rock looks a field type up once, when the field is created, so the registration has to
 *   happen before Obsidian blocks render: load this file without defer.
 *
 * Load it on every internal page with an HTML Content block (site Header zone):
 *   <script src="/Plugins/dev_uplands/PhotoGalleryPro/picker.js?v=3" data-gallery-url="/photo-gallery"></script>
 * The plugin adds that tag for you (migration 15, updated by 22 and 23: an HTML Content block
 * in the internal site's Header zone, at site level). The Photo attribute's WebForms control
 * also adds it (PhotoPicker.ScriptPath), for pages outside the internal site.
 * Bump ?v= after changing this file so browsers fetch the new copy.
 * data-gallery-url is optional; it adds an "Open gallery" link to the panel.
 *
 * Data comes from the Lava app's browse endpoint (view=picker), so the user needs
 * Browse access to Photo Gallery Pro. Only processed photos not marked Public No are
 * listed. Inserted images use the photo's mid-res copy (or the original when it is
 * 3840 px or smaller), so Rock never resizes a full-size original for a page.
 */
(function () {
    'use strict';

    if (window.pgpPicker || !window.jQuery) { return; }

    var $ = window.jQuery;
    var script = document.currentScript;
    var BROWSE_URL = '/api/v2/lava-app/1/photo-gallery-pro/browse';
    var GALLERY_URL = (script && script.getAttribute('data-gallery-url')) || '';
    var STORE_KEY = 'pgp.picker.size';
    var NONE = '⊘';
    var STAR = '★';

    var PRESETS = [
        { label: 'Largest (up to 3840)', w: 0, h: 0, mode: 'max' },
        { label: 'Thumbnail 480', w: 480, h: 0, mode: 'max' },
        { label: 'Card 800×600', w: 800, h: 600, mode: 'crop' },
        { label: 'Square 1080', w: 1080, h: 1080, mode: 'crop' },
        { label: 'Full width 1920', w: 1920, h: 0, mode: 'max' },
        { label: 'Hero 1920×1080', w: 1920, h: 1080, mode: 'crop' }
    ];
    var DEFAULT_SIZE = { w: 1920, h: 0, mode: 'max', anchor: 'middlecenter' };

    /* ---------- helpers ---------- */

    function escapeHtml(value) {
        return String(value == null ? '' : value)
            .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;').replace(/'/g, '&#39;');
    }

    function positiveInt(value) {
        var n = parseInt(value, 10);
        return n > 0 ? n : 0;
    }

    function loadSize() {
        try {
            var saved = JSON.parse(localStorage.getItem(STORE_KEY) || 'null');
            if (saved && typeof saved === 'object') { return $.extend({}, DEFAULT_SIZE, saved); }
        } catch (e) { /* storage blocked or bad JSON */ }
        return $.extend({}, DEFAULT_SIZE);
    }

    function saveSize(size) {
        try { localStorage.setItem(STORE_KEY, JSON.stringify(size)); } catch (e) { /* ignore */ }
    }

    /* Same URL rules as the gallery's URL builder; item.image is the mid-res copy (or the original) */
    function buildImageUrl(item, size) {
        var params = ['guid=' + (item.image || item.guid)];
        if (size.w) { params.push('w=' + size.w); }
        if (size.h) { params.push('h=' + size.h); }
        if (size.w && size.h) {
            /* Always send mode with both sizes; without it Rock drops the smaller one */
            params.push('mode=' + size.mode);
            if (size.mode === 'crop' && size.anchor && size.anchor !== 'middlecenter') { params.push('anchor=' + size.anchor); }
        }
        return '/GetImage.ashx?' + params.join('&');
    }

    /* Pixel size the URL will produce (no upscaling), for the width/height attributes */
    function outputSize(item, size) {
        var ow = positiveInt(item.width);
        var oh = positiveInt(item.height);
        if (size.w && size.h && size.mode === 'crop') { return { w: size.w, h: size.h }; }
        if (!ow || !oh) { return null; }
        var scale = 1;
        if (size.w && size.h) { scale = Math.min(size.w / ow, size.h / oh, 1); }
        else if (size.w) { scale = Math.min(size.w / ow, 1); }
        else if (size.h) { scale = Math.min(size.h / oh, 1); }
        return { w: Math.round(ow * scale), h: Math.round(oh * scale) };
    }

    function buildImgHtml(item, size, alt) {
        var dims = outputSize(item, size);
        return '<img src="' + escapeHtml(buildImageUrl(item, size)) + '" alt="' + escapeHtml(alt) + '"' +
            (dims ? ' width="' + dims.w + '" height="' + dims.h + '"' : '') +
            ' style="max-width: 100%; height: auto;">';
    }

    function starsHtml(n) {
        if (!n) { return NONE; }
        var html = '';
        for (var i = 1; i <= 5; i++) { html += i <= n ? STAR : '☆'; }
        return html;
    }

    /* ---------- styles ---------- */

    function injectStyles() {
        if (document.getElementById('pgp-pk-styles')) { return; }
        var css = [
            'dialog.pgp-pk { width: min(1100px, 94vw); height: min(820px, 90vh); max-width: none; max-height: none; padding: 0; border: 1px solid var(--color-interface-soft, #d9d9e3); border-radius: 8px; background: var(--color-interface-softest, #fff); color: var(--color-interface-strongest, #0a0a0a); box-shadow: 0 12px 40px rgba(0,0,0,.35); overflow: hidden; }',
            'dialog.pgp-pk[open] { display: flex; flex-direction: column; }',
            'dialog.pgp-pk::backdrop { background: rgba(0,0,0,.45); }',
            '.pgp-pk-head { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; padding: 12px 16px; border-bottom: 1px solid var(--color-interface-soft, #d9d9e3); }',
            '.pgp-pk-title { margin: 0 8px 0 0; font-size: 16px; font-weight: 600; }',
            '.pgp-pk-search { position: relative; flex: 1 1 220px; min-width: 160px; }',
            '.pgp-pk-search .form-control { padding-right: 28px; }',
            '.pgp-pk-clear { position: absolute; top: 50%; right: 4px; transform: translateY(-50%); border: 0; background: none; padding: 2px 6px; color: var(--color-interface-medium, #8b8ba7); cursor: pointer; }',
            '.pgp-pk-clear.is-hidden { display: none !important; }',
            '.pgp-pk-head select.form-control { width: auto; }',
            '.pgp-pk-link { white-space: nowrap; font-size: 13px; }',
            '.pgp-pk-close { margin-left: auto; border: 0; background: none; font-size: 22px; line-height: 1; padding: 0 4px; color: var(--color-interface-strong, #3d444d); cursor: pointer; }',
            '.pgp-pk-body { flex: 1 1 auto; min-height: 0; overflow: auto; padding: 12px 16px; }',
            '.pgp-pk-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 8px; }',
            '.pgp-pk-item { position: relative; display: block; width: 100%; aspect-ratio: 4 / 3; padding: 0; border: 2px solid transparent; border-radius: 6px; overflow: hidden; background: var(--color-interface-softer, #f8f8fc); cursor: pointer; }',
            '.pgp-pk-item img { display: block; width: 100%; height: 100%; object-fit: cover; }',
            '.pgp-pk-item:hover, .pgp-pk-item:focus-visible { border-color: var(--color-interface-medium, #8b8ba7); outline: none; }',
            '.pgp-pk-item.is-selected { border-color: var(--color-primary, #337ab7); box-shadow: 0 0 0 2px var(--color-primary, #337ab7); }',
            '.pgp-pk-stars { position: absolute; left: 4px; bottom: 4px; padding: 0 4px; border-radius: 3px; background: rgba(0,0,0,.55); color: #fff; font-size: 10px; line-height: 15px; }',
            '.pgp-pk-stars i { font-style: normal; color: rgba(255,255,255,.35); }',
            '.pgp-pk-stars i.is-on { color: #f5b301; }',
            '.pgp-pk-msg { padding: 24px 0; text-align: center; color: var(--color-interface-medium, #8b8ba7); }',
            '.pgp-pk-more { height: 1px; grid-column: 1 / -1; }',
            '.pgp-pk-foot { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 12px; padding: 12px 16px; border-top: 1px solid var(--color-interface-soft, #d9d9e3); }',
            '.pgp-pk-preview { flex: 0 0 auto; width: 96px; height: 72px; border-radius: 4px; background: var(--color-interface-softer, #f8f8fc); object-fit: contain; }',
            '.pgp-pk-picked { flex: 1 1 160px; min-width: 140px; font-size: 13px; }',
            '.pgp-pk-picked strong { display: block; word-break: break-all; }',
            '.pgp-pk-picked span { color: var(--color-interface-medium, #8b8ba7); }',
            '.pgp-pk-field { display: flex; flex-direction: column; gap: 2px; }',
            '.pgp-pk-field label { margin: 0; font-size: 12px; font-weight: 600; }',
            '.pgp-pk-field .form-control { width: auto; }',
            '.pgp-pk-num { width: 84px !important; }',
            '.pgp-pk-alt { flex: 1 1 220px; }',
            '.pgp-pk-alt .form-control { width: 100%; }',
            '.pgp-pk-actions { display: flex; gap: 8px; margin-left: auto; }',
            '.pgp-pk-hide { display: none !important; }',
            /* Choose mode (Photo attribute): no size or alt text, the attribute stores the photo itself */
            'dialog.pgp-pk.is-choose .pgp-pk-field { display: none !important; }',
            '.pgp-pk-group .note-btn i { font-size: 15px; }'
        ].join('\n');
        var style = document.createElement('style');
        style.id = 'pgp-pk-styles';
        style.textContent = css;
        document.head.appendChild(style);
    }

    /* ---------- panel ---------- */

    /* mode: insert, replace (an image is selected in the editor) or choose (Photo attribute) */
    function panelMarkup(mode) {
        var title = { insert: 'Insert photo', replace: 'Replace photo', choose: 'Choose photo' }[mode];
        var action = { insert: 'Insert', replace: 'Replace', choose: 'Choose' }[mode];
        var presets = PRESETS.map(function (p, i) {
            return '<option value="' + i + '">' + escapeHtml(p.label) + '</option>';
        }).join('') + '<option value="custom">Custom</option>';

        var ratings = '<option value="">Any rating</option><option value="0">' + NONE + ' No rating</option>';
        for (var r = 1; r <= 5; r++) { ratings += '<option value="' + r + '">' + starsHtml(r) + '</option>'; }

        return '' +
            '<div class="pgp-pk-head">' +
                '<h4 class="pgp-pk-title">' + title + '</h4>' +
                '<div class="pgp-pk-search">' +
                    '<input type="search" class="form-control input-sm" data-pk="q" placeholder="Search keywords & audience" aria-label="Search photos">' +
                    '<button type="button" class="pgp-pk-clear is-hidden" data-pk="clear" aria-label="Clear search">&times;</button>' +
                '</div>' +
                '<select class="form-control input-sm" data-pk="ratingop" aria-label="Rating comparison">' +
                    '<option value="gte">&ge;</option><option value="eq">=</option><option value="lte">&le;</option>' +
                '</select>' +
                '<select class="form-control input-sm" data-pk="rating" aria-label="Rating">' + ratings + '</select>' +
                '<select class="form-control input-sm" data-pk="sort" aria-label="Sort">' +
                    '<option value="newest">Newest</option><option value="oldest">Oldest</option><option value="name">Name</option>' +
                '</select>' +
                (GALLERY_URL ? '<a class="pgp-pk-link" href="' + escapeHtml(GALLERY_URL) + '" target="_blank" rel="noopener"><i class="ti ti-external-link"></i> Open gallery</a>' : '') +
                '<button type="button" class="pgp-pk-close" data-pk="close" aria-label="Close">&times;</button>' +
            '</div>' +
            '<div class="pgp-pk-body" data-pk="body">' +
                '<div class="pgp-pk-grid" data-pk="grid"></div>' +
                '<div class="pgp-pk-msg pgp-pk-hide" data-pk="msg"></div>' +
            '</div>' +
            '<div class="pgp-pk-foot">' +
                '<img class="pgp-pk-preview pgp-pk-hide" data-pk="preview" alt="">' +
                '<div class="pgp-pk-picked" data-pk="picked"><span>Select a photo</span></div>' +
                '<div class="pgp-pk-field"><label>Size</label><select class="form-control input-sm" data-pk="preset">' + presets + '</select></div>' +
                '<div class="pgp-pk-field"><label>Width</label><input type="number" min="1" step="1" class="form-control input-sm pgp-pk-num" data-pk="w" placeholder="Auto"></div>' +
                '<div class="pgp-pk-field"><label>Height</label><input type="number" min="1" step="1" class="form-control input-sm pgp-pk-num" data-pk="h" placeholder="Auto"></div>' +
                '<div class="pgp-pk-field" data-pk="mode-group"><label>Fit</label><select class="form-control input-sm" data-pk="mode">' +
                    '<option value="max">Fit within</option><option value="crop">Crop to fill</option>' +
                '</select></div>' +
                '<div class="pgp-pk-field" data-pk="anchor-group"><label>Keep in frame</label><select class="form-control input-sm" data-pk="anchor">' +
                    '<option value="topcenter">Top</option><option value="middlecenter">Center</option><option value="bottomcenter">Bottom</option>' +
                    '<option value="middleleft">Left</option><option value="middleright">Right</option>' +
                '</select></div>' +
                '<div class="pgp-pk-field pgp-pk-alt"><label>Alt text</label><input type="text" class="form-control input-sm" data-pk="alt" placeholder="Describe the photo for screen readers"></div>' +
                '<div class="pgp-pk-actions">' +
                    '<button type="button" class="btn btn-default btn-sm" data-pk="cancel">Cancel</button>' +
                    '<button type="button" class="btn btn-primary btn-sm" data-pk="insert" disabled>' + action + '</button>' +
                '</div>' +
            '</div>';
    }

    function openPanel(target) {
        injectStyles();

        var dialog = document.createElement('dialog');
        var mode = target.choose ? 'choose' : (target.image ? 'replace' : 'insert');
        dialog.className = 'pgp-pk' + (mode === 'choose' ? ' is-choose' : '');
        dialog.setAttribute('aria-label', { insert: 'Insert photo', replace: 'Replace photo', choose: 'Choose photo' }[mode]);
        dialog.innerHTML = panelMarkup(mode);

        /* Inside the editor's modal (if any) so Bootstrap's focus trap leaves our inputs alone */
        (target.editor.closest('.modal') || document.body).appendChild(dialog);

        var el = function (name) { return dialog.querySelector('[data-pk="' + name + '"]'); };
        var grid = el('grid');
        var body = el('body');
        var msg = el('msg');
        var size = loadSize();
        var selected = null; /* { guid, name, desc, width, height } */
        var page = 1;
        var request = null;
        var searchTimer = null;
        var observer = null;

        /* Size controls */
        function syncSizeControls() {
            el('w').value = size.w || '';
            el('h').value = size.h || '';
            el('mode').value = size.mode;
            el('anchor').value = size.anchor;
            var match = 'custom';
            PRESETS.forEach(function (p, i) {
                if (p.w === size.w && p.h === size.h && (!(p.w && p.h) || p.mode === size.mode)) { match = String(i); }
            });
            el('preset').value = match;
            var both = size.w && size.h;
            el('mode').disabled = !both;
            el('anchor-group').classList.toggle('pgp-pk-hide', !(both && size.mode === 'crop'));
            updatePicked();
        }

        function readSizeControls() {
            size.w = positiveInt(el('w').value);
            size.h = positiveInt(el('h').value);
            size.mode = el('mode').value === 'crop' ? 'crop' : 'max';
            size.anchor = el('anchor').value || 'middlecenter';
            syncSizeControls();
        }

        function updatePicked() {
            var picked = el('picked');
            if (!selected) {
                picked.innerHTML = '<span>Select a photo</span>';
                return;
            }
            var dims = outputSize(selected, size);
            picked.innerHTML = '<strong>' + escapeHtml(selected.name) + '</strong>' +
                '<span>Largest ' + escapeHtml(selected.width || '?') + ' × ' + escapeHtml(selected.height || '?') +
                (dims ? ' · Inserts at ' + dims.w + ' × ' + dims.h : '') + '</span>';
        }

        function select(button) {
            Array.prototype.forEach.call(grid.querySelectorAll('.pgp-pk-item.is-selected'), function (b) {
                b.classList.remove('is-selected');
                b.setAttribute('aria-pressed', 'false');
            });
            button.classList.add('is-selected');
            button.setAttribute('aria-pressed', 'true');
            selected = {
                guid: button.dataset.guid,
                image: button.dataset.image || button.dataset.guid,
                name: button.dataset.name || '',
                desc: button.dataset.desc || '',
                width: button.dataset.width || '',
                height: button.dataset.height || '',
                thumb: button.querySelector('img').src
            };
            el('alt').value = selected.desc;
            var preview = el('preview');
            preview.src = button.querySelector('img').src;
            preview.classList.remove('pgp-pk-hide');
            el('insert').disabled = false;
            updatePicked();
        }

        /* Loading */
        function showMessage(text) {
            msg.textContent = text;
            msg.classList.toggle('pgp-pk-hide', !text);
        }

        function query(pageNumber) {
            var params = new URLSearchParams({
                view: 'picker',
                page: String(pageNumber),
                q: el('q').value.trim(),
                sort: el('sort').value,
                rating: el('rating').value,
                ratingop: el('ratingop').value
            });
            return BROWSE_URL + '?' + params.toString();
        }

        function load(pageNumber) {
            if (request) { request.abort(); }
            if (observer) { observer.disconnect(); }
            request = new AbortController();
            page = pageNumber;
            if (pageNumber === 1) {
                grid.innerHTML = '';
                body.scrollTop = 0;
                showMessage('Loading…');
            }

            fetch(query(pageNumber), {
                credentials: 'same-origin',
                headers: { 'X-Helix-CSRF-Protection': 'true', 'HX-Request': 'true' },
                signal: request.signal
            }).then(function (response) {
                return response.text().then(function (text) {
                    if (response.status === 401 || response.status === 403) {
                        throw new Error('You don’t have access to Photo Gallery Pro.');
                    }
                    if (!response.ok) {
                        throw new Error('Couldn’t load photos (' + response.status + ' ' + response.statusText + ').');
                    }
                    return text;
                });
            }).then(function (text) {
                var reply = document.createElement('template');
                reply.innerHTML = text;
                var items = reply.content.querySelectorAll('.pgp-pk-item');
                var empty = reply.content.querySelector('.pgp-empty');
                var more = reply.content.querySelector('.pgp-pk-more');

                if (!items.length && !empty) {
                    /* An error panel or Lava error instead of items */
                    throw new Error(reply.content.textContent.trim().replace(/\s+/g, ' ') || 'Unexpected reply from the gallery.');
                }

                showMessage(empty && pageNumber === 1 ? empty.textContent.trim() : '');
                Array.prototype.forEach.call(items, function (item) {
                    item.setAttribute('aria-pressed', 'false');
                    if (selected && item.dataset.guid === selected.guid) {
                        item.classList.add('is-selected');
                        item.setAttribute('aria-pressed', 'true');
                    }
                    grid.appendChild(document.importNode(item, true));
                });

                if (more) {
                    var sentinel = document.createElement('div');
                    sentinel.className = 'pgp-pk-more';
                    grid.appendChild(sentinel);
                    observer = new IntersectionObserver(function (entries) {
                        if (entries.some(function (e) { return e.isIntersecting; })) {
                            observer.disconnect();
                            sentinel.remove();
                            load(positiveInt(more.dataset.page) || page + 1);
                        }
                    }, { root: body, rootMargin: '200px' });
                    observer.observe(sentinel);
                }
            }).catch(function (error) {
                if (error.name === 'AbortError') { return; }
                showMessage(error.message);
            });
        }

        /* Insert */
        function insert() {
            if (!selected) { return; }
            if (target.choose) {
                close();
                target.choose(selected);
                return;
            }
            readSizeControls();
            saveSize(size);
            var alt = el('alt').value.trim();
            var html = buildImgHtml(selected, size, alt);
            close();
            target.insert(html, selected, size, alt);
        }

        function close() {
            if (request) { request.abort(); }
            if (observer) { observer.disconnect(); }
            clearTimeout(searchTimer);
            if (dialog.open) { dialog.close(); }
            dialog.remove();
        }

        /* Events */
        dialog.addEventListener('click', function (e) {
            var item = e.target.closest('.pgp-pk-item');
            if (item) { select(item); return; }
            var action = e.target.closest('[data-pk]');
            if (!action) { return; }
            switch (action.dataset.pk) {
                case 'close':
                case 'cancel':
                    close();
                    break;
                case 'insert':
                    insert();
                    break;
                case 'clear':
                    el('q').value = '';
                    el('clear').classList.add('is-hidden');
                    el('q').focus();
                    load(1);
                    break;
            }
        });

        dialog.addEventListener('dblclick', function (e) {
            var item = e.target.closest('.pgp-pk-item');
            if (item) { select(item); insert(); }
        });

        dialog.addEventListener('input', function (e) {
            var name = e.target.dataset.pk;
            if (name === 'q') {
                el('clear').classList.toggle('is-hidden', !e.target.value);
                clearTimeout(searchTimer);
                searchTimer = setTimeout(function () { load(1); }, 300);
            } else if (name === 'w' || name === 'h') {
                readSizeControls();
            }
        });

        dialog.addEventListener('change', function (e) {
            var name = e.target.dataset.pk;
            if (name === 'sort' || name === 'rating' || name === 'ratingop') {
                load(1);
            } else if (name === 'preset') {
                var preset = PRESETS[positiveInt(e.target.value) || 0];
                if (e.target.value !== 'custom' && preset) {
                    size.w = preset.w;
                    size.h = preset.h;
                    size.mode = preset.mode;
                    syncSizeControls();
                }
            } else if (name === 'mode' || name === 'anchor') {
                readSizeControls();
            }
        });

        dialog.addEventListener('keydown', function (e) {
            /* Keep keys away from the page: Enter would submit Rock's WebForms form */
            e.stopPropagation();
            if (e.key === 'Enter' && e.target.matches('input')) {
                e.preventDefault();
                if (e.target.dataset.pk === 'alt' && selected) { insert(); }
            }
        });

        dialog.addEventListener('cancel', function (e) {
            e.preventDefault();
            close();
        });

        syncSizeControls();
        dialog.showModal();
        el('q').focus();
        load(1);
    }

    /* ---------- Summernote integration ---------- */

    function findContext(editor) {
        var found = null;
        $(editor).siblings().each(function () {
            var ctx = $(this).data('summernote');
            if (ctx && ctx.layoutInfo && ctx.layoutInfo.editor && ctx.layoutInfo.editor[0] === editor) {
                found = ctx;
                return false;
            }
        });
        return found;
    }

    function openFor(editor, ctx) {
        var target = { editor: editor, image: null };

        if (editor.classList.contains('code-editor-visible')) {
            /* Rock's code editor mode (Ace) */
            var aceEl = editor.querySelector('[id^="codeeditor-div-"]');
            var aceEditor = aceEl && window.ace ? window.ace.edit(aceEl.id) : null;
            if (!aceEditor) { return; }
            target.insert = function (html) {
                aceEditor.insert(html);
                aceEditor.focus();
            };
        } else {
            /* Visual editor: replace the selected image, or insert at the saved cursor */
            var selection = editor.querySelector('.note-control-selection');
            var img = $(ctx.layoutInfo.editable.data('target'))[0];
            if (img && img.tagName === 'IMG' && selection && $(selection).is(':visible') &&
                ctx.layoutInfo.editable[0].contains(img)) {
                target.image = img;
            }
            /*
             * Keep our own copy of the cursor. Summernote resets its saved range whenever the
             * editor regains focus, which happens when the panel closes, and that fallback is
             * the end of the content.
             */
            var savedRange = ctx.invoke('editor.createRange');

            target.insert = function (html, item, size, alt) {
                if (target.image) {
                    var dims = outputSize(item, size);
                    target.image.setAttribute('src', buildImageUrl(item, size));
                    target.image.setAttribute('alt', alt);
                    if (dims) {
                        target.image.setAttribute('width', dims.w);
                        target.image.setAttribute('height', dims.h);
                    } else {
                        target.image.removeAttribute('width');
                        target.image.removeAttribute('height');
                    }
                    target.image.style.width = '';
                    target.image.style.height = 'auto';
                    target.image.style.maxWidth = '100%';
                } else {
                    var holder = document.createElement('div');
                    holder.innerHTML = html;
                    ctx.layoutInfo.editable.focus(); /* fires Summernote's focus reset first */
                    savedRange.select();
                    ctx.invoke('editor.setLastRange', savedRange);
                    ctx.invoke('editor.insertNode', holder.firstChild);
                }
                /* Same as Rock's image browser: let Rock know the content changed */
                ctx.invoke('triggerEvent', 'change', ctx.code());
            };
        }

        openPanel(target);
    }

    function decorate(editor) {
        if (editor.hasAttribute('data-pgp-pk')) { return; }
        var toolbar = $(editor).children('.note-toolbar')[0];
        var ctx = findContext(editor);
        if (!toolbar || !ctx) { return; }
        editor.setAttribute('data-pgp-pk', '');

        var group = document.createElement('div');
        group.className = 'note-btn-group btn-group pgp-pk-group';
        /* note-codeview-keep: Rock keeps this button enabled in code editor mode */
        group.innerHTML = '<button type="button" class="note-btn btn btn-default btn-sm note-codeview-keep" tabindex="-1" title="Insert from Photo Gallery Pro" aria-label="Insert from Photo Gallery Pro"><i class="ti ti-photo-plus"></i></button>';
        var button = group.firstChild;
        /* Same hover tooltip as Summernote's own buttons */
        if ($.fn.tooltip) {
            $(button).tooltip({ container: ctx.options.container || 'body', trigger: 'hover', placement: 'bottom' });
        }
        button.addEventListener('mousedown', function (e) { e.preventDefault(); }); /* keep the cursor in the editor */
        button.addEventListener('click', function (e) {
            e.preventDefault();
            if ($.fn.tooltip) { $(button).tooltip('hide'); }
            openFor(editor, ctx);
        });
        toolbar.appendChild(group);
    }

    /* ---------- Photo attribute (PhotoPicker.cs) ---------- */

    function fieldPart(field, name) { return field.querySelector('[data-pgp-pf-part="' + name + '"]'); }

    function setField(field, item) {
        var input = field.querySelector('input[type="hidden"]');
        var thumb = fieldPart(field, 'thumb');
        var name = fieldPart(field, 'name');
        var problem = fieldPart(field, 'problem');
        var choose = field.querySelector('[data-pgp-pf-act="choose"]');
        var remove = field.querySelector('[data-pgp-pf-act="remove"]');

        input.value = item ? item.guid : '';
        thumb.style.display = item ? 'block' : 'none';
        if (item) { thumb.src = item.thumb; } else { thumb.removeAttribute('src'); }
        name.textContent = item ? (item.desc || item.name) : '';
        name.style.display = item ? '' : 'none';
        problem.style.display = 'none'; /* the picker lists only photos that pages may show */
        choose.querySelector('span').textContent = item ? choose.dataset.pgpPfSetText : choose.dataset.pgpPfEmptyText;
        remove.style.display = item ? '' : 'none';

        /* Let WebForms validators and change handlers know */
        input.dispatchEvent(new Event('change', { bubbles: true }));
        if (window.ValidatorValidate && input.Validators) {
            Array.prototype.forEach.call(input.Validators, function (v) { window.ValidatorValidate(v); });
        }
    }

    function bindFields() {
        document.addEventListener('click', function (e) {
            var button = e.target.closest && e.target.closest('[data-pgp-pf-act]');
            var field = button && button.closest('[data-pgp-pf]');
            if (!field) { return; }
            e.preventDefault();
            if (button.dataset.pgpPfAct === 'remove') {
                setField(field, null);
                return;
            }
            openPanel({
                editor: field,
                image: null,
                choose: function (item) { setField(field, item); }
            });
        });
    }

    function scan(root) {
        if (root.nodeType !== 1) { return; }
        if (root.classList.contains('note-editor')) { decorate(root); }
        Array.prototype.forEach.call(root.querySelectorAll('.note-editor'), decorate);
    }

    function start() {
        bindFields();
        scan(document.body);
        /* Editors appear later too (UpdatePanel postbacks, modals) */
        new MutationObserver(function (mutations) {
            mutations.forEach(function (m) {
                Array.prototype.forEach.call(m.addedNodes, scan);
            });
        }).observe(document.body, { childList: true, subtree: true });
    }

    /* ---------- Photo attribute on Obsidian screens ---------- */

    var PHOTO_FIELD_TYPE_GUID = '3321fd16-de9a-4089-a6fc-e70088154c10';

    /* The edit value is JSON from PhotoFieldType.GetPublicEditValue; older or pasted values may be a bare Guid */
    function parsePhotoValue(value) {
        if (!value) { return { value: '', text: '', thumbUrl: '', problem: '' }; }
        if (value.charAt(0) === '{') {
            try {
                var parsed = JSON.parse(value);
                return { value: parsed.value || '', text: parsed.text || '', thumbUrl: parsed.thumbUrl || '', problem: parsed.problem || '' };
            } catch (e) { /* fall through */ }
        }
        return { value: value, text: '', thumbUrl: '', problem: '' };
    }

    function registerObsidianField() {
        var obsidian = window.Obsidian;
        if (!obsidian || typeof obsidian.onReady !== 'function' || !window.System) { return; }

        obsidian.onReady(function () {
            Promise.all([
                System.import('vue'),
                System.import('@Obsidian/Utility/fieldTypes'),
                System.import('@Obsidian/FieldTypes/fieldType'),
                System.import('@Obsidian/Controls/rockFormField.obs')
            ]).then(function (modules) {
                var vue = modules[0];
                var fieldTypes = modules[1];
                var FieldTypeBase = modules[2].FieldTypeBase;
                var RockFormField = modules[3].default;

                var EditComponent = vue.defineComponent({
                    name: 'PhotoGalleryProPhoto.Edit',
                    components: { RockFormField: RockFormField },
                    props: {
                        modelValue: { type: String, required: true },
                        configurationValues: { type: Object, default: function () { return {}; } },
                        dataEntryMode: { type: String }
                    },
                    emits: ['update:modelValue'],
                    setup: function (props, ctx) {
                        var root = vue.ref(null);
                        var photo = vue.computed(function () { return parsePhotoValue(props.modelValue); });
                        function choose() {
                            openPanel({
                                editor: root.value,
                                image: null,
                                choose: function (item) {
                                    ctx.emit('update:modelValue', JSON.stringify({
                                        value: item.guid, text: item.desc || item.name, thumbUrl: item.thumb, problem: ''
                                    }));
                                }
                            });
                        }
                        function remove() { ctx.emit('update:modelValue', ''); }
                        return { root: root, photo: photo, choose: choose, remove: remove };
                    },
                    /* label, help and rules fall through to RockFormField; its value is the Guid so "required" works */
                    template: '' +
                        '<RockFormField :modelValue="photo.value" name="pgp-photo" formGroupClasses="pgp-photo-field">' +
                            '<template #default="{ uniqueId }">' +
                                '<div :id="uniqueId" ref="root" class="pgp-pf">' +
                                    '<img v-if="photo.thumbUrl" :src="photo.thumbUrl" alt="" style="display: block; max-width: 160px; max-height: 120px; margin-bottom: 6px; border-radius: 4px;">' +
                                    '<div v-if="photo.text">{{ photo.text }}</div>' +
                                    '<div v-if="photo.problem" class="text-warning small">Pages won\'t show this photo: {{ photo.problem }}.</div>' +
                                    '<div style="margin-top: 4px;">' +
                                        '<button type="button" class="btn btn-default btn-xs" @click="choose"><i class="ti ti-photo"></i> {{ photo.value ? "Change" : "Choose from gallery" }}</button> ' +
                                        '<button v-if="photo.value" type="button" class="btn btn-link btn-xs" @click="remove">Remove</button>' +
                                    '</div>' +
                                '</div>' +
                            '</template>' +
                        '</RockFormField>'
                });

                /* No settings: the attribute editor shows nothing under Field Type */
                var ConfigurationComponent = vue.defineComponent({
                    name: 'PhotoGalleryProPhoto.Configuration',
                    props: { modelValue: Object, configurationProperties: Object },
                    template: '<div></div>'
                });

                class PhotoFieldType extends FieldTypeBase {
                    getTextValue(value) {
                        var photo = parsePhotoValue(value);
                        return value && value.charAt(0) === '{' ? photo.text : (value || '');
                    }
                    /* View mode: thumbnail and name; grids (condensed): the name only */
                    getHtmlValue(value) {
                        var photo = parsePhotoValue(value);
                        if (!photo.value) { return ''; }
                        return (photo.thumbUrl ? '<img src="' + escapeHtml(photo.thumbUrl) + '" alt="" style="display: block; max-width: 160px; max-height: 120px; margin-bottom: 4px; border-radius: 4px;">' : '') +
                            '<div>' + escapeHtml(this.getTextValue(value)) + '</div>' +
                            (photo.problem ? '<div class="text-warning small">Pages won\'t show this photo: ' + escapeHtml(photo.problem) + '.</div>' : '');
                    }
                    getCondensedHtmlValue(value) { return escapeHtml(this.getTextValue(value)); }
                    getEditComponent() { return EditComponent; }
                    getConfigurationComponent() { return ConfigurationComponent; }
                    isFilterable() { return false; }
                }

                try {
                    fieldTypes.registerFieldType(PHOTO_FIELD_TYPE_GUID, new PhotoFieldType());
                } catch (e) { /* already registered by another copy of this file */ }
                window.pgpPicker.obsidian = true;
            }).catch(function (error) {
                console.warn('Photo Gallery Pro: the Photo attribute is not available on Obsidian screens.', error);
            });
        });
    }

    window.pgpPicker = { version: 3, obsidian: false };
    registerObsidianField();

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start);
    } else {
        start();
    }
})();
