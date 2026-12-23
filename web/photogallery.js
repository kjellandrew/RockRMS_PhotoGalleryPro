/*
 * Photo Gallery Pro: the public gallery (the photogallery Lava shortcode,
 * shortcode-gallery.lava). Loaded by the shortcode with AddScriptLink.
 *
 * The page carries each photo's details as JSON (data-photos). This filters them
 * (search over keyword names, minimum rating), lays them out (bento,
 * grid, filmstrip) and adds tiles in batches as the end of the list nears the
 * screen. Each image starts as a tiny blurred copy and fades to the real one once
 * it has loaded. The choices live in the URL (?q, rating, view) so a filtered view
 * can be shared or bookmarked.
 *
 * Row: [image guid, version, width, height, thumb guid, thumb version, thumb width,
 *       rating, description, keywords, photographer, download name]
 * Keywords are names joined with |; photographer is a name ("Photo by …" under the
 * filmstrip stage). Audience is for staff and isn't shown or searched here.
 * The image is the photo's mid-res copy (or the original when it is 3840 px or less).
 *
 * photoshare (shortcode-share.lava, photoshare.js) reuses this for a shared event: its
 * section has data-pg-manual (not started on load) and data-download-url, a template
 * with {photo} (the thumbnail Guid) and {size} (large or medium); window.pgpGallery.init
 * starts it once the photos are in data-photos.
 *
 * Download: a round icon on each tile and on the stage. Photos over 1920 px open a small
 * menu (data-pg-sizes): Large (the image as it is, up to 3840 px) and Medium (1920 px);
 * smaller photos download at once. Without a template Large is GetFile.ashx and Medium
 * GetImage.ashx at 1920 px.
 */
(function () {
    'use strict';

    var reduced = window.matchMedia ? window.matchMedia('(prefers-reduced-motion: reduce)') : { matches: false };
    var DOWNLOAD_ICON = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M5 21h14"/></svg>';

    function init(gallery) {
        if (gallery.hasAttribute('data-pg-ready')) { return; }
        gallery.setAttribute('data-pg-ready', '');

        var BATCH = 36;         // photos at a time (grid, filmstrip)
        var BENTO_BATCH = 8;    // bento sets at a time (about 35 photos)
        var canDownload = gallery.getAttribute('data-download') !== 'false';
        var raw;
        try { raw = JSON.parse(gallery.getAttribute('data-photos') || '[]'); } catch (e) { raw = []; }
        gallery.removeAttribute('data-photos');   // the DOM needn't keep it

        function names(s) { return s ? String(s).split('|').filter(Boolean) : []; }
        function words(s) { return String(s || '').toLowerCase().replace(/['’]/g, '').replace(/[^a-z0-9]+/g, ' ').trim(); }
        var all = raw.map(function (r) {
            var p = {
                image: r[0], v: r[1], w: r[2] || 0, h: r[3] || 0,
                thumb: r[4], tv: r[5], tw: r[6] || 0,
                rating: r[7] || 0, desc: r[8] || '', keywords: names(r[9]), by: r[10] || '', file: r[11] || 'photo.jpg'
            };
            p.ar = p.w && p.h ? p.w / p.h : 1.5;
            p.hay = ' ' + words(p.keywords.join(' ')) + ' ';
            return p;
        });

        var body = gallery.querySelector('[data-pg-body]');
        var items = gallery.querySelector('[data-pg-items]');
        var more = gallery.querySelector('[data-pg-more]');
        var empty = gallery.querySelector('[data-pg-empty]');
        var count = gallery.querySelector('[data-pg-count]');
        var qInput = gallery.querySelector('[data-pg-q]');
        var ratingSelect = gallery.querySelector('[data-pg-rating]');
        var views = gallery.querySelector('[data-pg-views]');
        var stage = gallery.querySelector('[data-pg-stage]');
        var stageImg = gallery.querySelector('[data-pg-stage-img]');
        var stageLqip = gallery.querySelector('[data-pg-stage-lqip]');
        var stageDesc = gallery.querySelector('[data-pg-desc]');
        var stageTags = gallery.querySelector('[data-pg-stage-tags]');
        var stageCredit = gallery.querySelector('[data-pg-credit]');
        var stageDl = gallery.querySelector('[data-pg-stage-dl]');
        var sizesMenu = gallery.querySelector('[data-pg-sizes]');
        var stepPrev = gallery.querySelector('[data-pg-step="-1"]');
        var stepNext = gallery.querySelector('[data-pg-step="1"]');
        items.appendChild(more);   // the marker sits at the end of the list (sideways in the filmstrip)

        /* Search suggestions: every keyword name */
        var tagList = gallery.querySelector('[data-pg-tags]');
        var seen = {};
        all.forEach(function (p) { p.keywords.forEach(function (n) { seen[n.toLowerCase()] = n; }); });
        if (tagList) {
            Object.keys(seen).sort().forEach(function (k) {
                var o = document.createElement('option'); o.value = seen[k]; tagList.appendChild(o);
            });
        }

        /* Image URLs: the thumbnail as it is, the mid-res copy at a width */
        function thumbUrl(p, w) { return '/GetImage.ashx?guid=' + p.thumb + (w ? '&w=' + w : '') + '&v=' + p.tv; }
        function imageUrl(p, w) { return '/GetImage.ashx?guid=' + p.image + '&w=' + w + '&v=' + p.v; }
        var downloadTemplate = gallery.getAttribute('data-download-url');
        function downloadUrl(p, size) {
            if (!downloadTemplate) { return '/GetFile.ashx?guid=' + p.image; }
            return downloadTemplate.replace('{photo}', encodeURIComponent(p.thumb)).replace('{size}', size || 'large');
        }
        function sizeUrl(p, size) {
            if (downloadTemplate || size !== 'medium') { return downloadUrl(p, size); }
            return '/GetImage.ashx?guid=' + p.image + '&w=1920&h=1920&mode=max&v=' + p.v;
        }
        /* The sizes a photo can be downloaded at, with their pixel sizes */
        function sizesOf(p) {
            var edge = Math.max(p.w, p.h);
            function dims(max) {
                if (!edge) { return ''; }
                var k = edge > max ? max / edge : 1;
                return Math.round(p.w * k) + ' × ' + Math.round(p.h * k) + ' px';
            }
            if (edge <= 1920) { return [{ size: 'large', name: 'Download', dims: dims(edge) }]; }
            return [{ size: 'large', name: 'Large', dims: dims(edge) }, { size: 'medium', name: 'Medium', dims: dims(1920) }];
        }
        function downloadName(p, size) {
            if (size !== 'medium') { return p.file; }
            var dot = p.file.lastIndexOf('.');
            return dot > 0 ? p.file.slice(0, dot) + '-medium' + p.file.slice(dot) : p.file + '-medium';
        }
        function label(p) { return p.desc || p.keywords.join(', ') || 'Photo'; }

        /* State, from the URL */
        var params = new URLSearchParams(location.search);
        var defaultView = gallery.getAttribute('data-view-default') || 'bento';
        var view = params.get('view');
        /* The layouts this gallery offers (photoshare has no bento), and whether it has search */
        var allowedViews = Array.prototype.map.call(views.querySelectorAll('[data-view]'), function (b) { return b.getAttribute('data-view'); });
        if (allowedViews.indexOf(view) < 0) { view = defaultView; }
        var q = qInput ? params.get('q') || '' : '';
        var minRating = ratingSelect ? parseInt(params.get('rating'), 10) || 0 : 0;
        var list = [], sets = [], shown = 0, current = 0, io = null;   // shown: photos (grid, filmstrip) or sets (bento)
        if (qInput) { qInput.value = q; }
        if (ratingSelect) { ratingSelect.value = minRating ? String(minRating) : ''; }

        function syncUrl() {
            var u = new URL(location.href);
            ['q', 'rating', 'view'].forEach(function (k) { u.searchParams.delete(k); });
            if (q) { u.searchParams.set('q', q); }
            if (minRating) { u.searchParams.set('rating', minRating); }
            if (view !== defaultView) { u.searchParams.set('view', view); }
            history.replaceState(history.state, '', u);
        }

        function filter() {
            var terms = words(q).split(' ').filter(Boolean);
            list = all.filter(function (p) {
                if (minRating && p.rating < minRating) { return false; }
                /* Every word must start a word in the photo's keywords
                   ("stud" finds students; "men" doesn't find women) */
                for (var i = 0; i < terms.length; i++) { if (p.hay.indexOf(' ' + terms[i]) < 0) { return false; } }
                return true;
            });
            var n = list.length.toLocaleString();
            count.textContent = list.length === all.length
                ? n + (all.length === 1 ? ' photo' : ' photos')
                : n + ' of ' + all.length.toLocaleString() + ' photos';
            empty.hidden = list.length > 0;
            sets = buildBento();
        }

        /* Bento: the photos in sets, each a 4 × 2 block (2 × 4 on phones) in one of
           eight patterns (photogallery.css) of big (2 × 2, 4:3), tall (1 × 2, 2:3) and
           single (4:3) cells, so every photo keeps close to its own shape. Portrait
           photos go to the tall cells (picked from the next few photos, so the order
           shifts a little); the pattern changes from set to set. Slot types by grid
           area a, b, c…: B big, T tall, S single. */
        var PATTERNS = { p1: 'BSSSS', p2: 'BSSSS', p3: 'TSBS', p4: 'TSBS', p5: 'TTSSSS', p6: 'TBT', p7: 'BSSSS', p8: 'BB', solo: 'B' };
        var BY_SIZE = { 1: 'solo', 2: 'p8', 3: 'p6', 4: 'p3', 5: 'p1', 6: 'p5' };   // the last set fits what's left exactly
        var LOOKAHEAD = 10;
        function isPortrait(i) { return list[i].ar <= 0.85; }
        function buildBento() {
            var pool = list.map(function (p, i) { return i; });
            var out = [], last = '';
            while (pool.length) {
                var pat;
                if (pool.length <= 6) {
                    pat = BY_SIZE[pool.length];
                } else {
                    var portraits = pool.slice(0, LOOKAHEAD).filter(isPortrait).length;
                    var options = portraits >= 2 ? ['p5', 'p6', 'p3', 'p4']
                        : portraits === 1 ? ['p3', 'p4', 'p1', 'p7', 'p2']
                        : ['p1', 'p7', 'p2', 'p8', 'p2', 'p1', 'p7'];
                    /* A steady shuffle (the same every time for the same photos) */
                    var k = ((out.length + 1) * 2654435761 >>> 0) % options.length;
                    pat = options[k];
                    if (pat === last) { pat = options[(k + 1) % options.length]; }
                }
                var picked = PATTERNS[pat].split('').map(function (slot) {
                    var want = slot === 'T';
                    var j = 0;
                    for (var x = 0; x < Math.min(pool.length, LOOKAHEAD); x++) {
                        if (isPortrait(pool[x]) === want) { j = x; break; }
                    }
                    return { index: pool.splice(j, 1)[0], slot: slot };
                });
                out.push({ pattern: pat, cells: picked });
                last = pat;
            }
            return out;
        }

        function tile(p, i, slot) {
            var fig = document.createElement('figure');
            fig.className = 'pgp-gallery__tile';
            fig.style.setProperty('--pg-ar', p.ar.toFixed(4));   // the photo's shape, for the natural grid
            if (view === 'filmstrip' && i === current) { fig.classList.add('is-active'); }

            var open = document.createElement('button');
            open.type = 'button';
            open.className = 'pgp-gallery__open';
            open.setAttribute('data-pg-index', i);
            open.setAttribute('aria-label', (view === 'filmstrip' ? 'Show photo: ' : 'View photo: ') + label(p));

            var lqip = document.createElement('img');
            lqip.className = 'pgp-gallery__lqip';
            lqip.alt = '';
            lqip.setAttribute('aria-hidden', 'true');
            lqip.loading = 'lazy';
            lqip.src = thumbUrl(p, 32);

            var photo = document.createElement('img');
            photo.className = 'pgp-gallery__img';
            photo.alt = '';
            photo.loading = 'lazy';
            photo.decoding = 'async';
            photo.onload = function () { open.classList.add('is-loaded'); fig.classList.add('is-loaded'); };
            if (view === 'filmstrip') {
                photo.src = thumbUrl(p);
            } else {
                photo.sizes = slot === 'B'
                    ? '(min-width: 1600px) 25vw, (min-width: 560px) 50vw, 100vw'
                    : view === 'bento'
                        ? '(min-width: 1600px) 13vw, (min-width: 560px) 25vw, 50vw'
                        : '(min-width: 900px) 25vw, 50vw';
                photo.srcset = (p.tw ? thumbUrl(p) + ' ' + p.tw + 'w, ' : '') + imageUrl(p, 960) + ' 960w';
                photo.src = thumbUrl(p);
            }
            open.appendChild(lqip);
            open.appendChild(photo);
            fig.appendChild(open);

            if (canDownload) {
                var dl = document.createElement('button');
                dl.type = 'button';
                dl.className = 'pgp-gallery__download';
                dl.setAttribute('data-pg-dl', i);
                dl.setAttribute('aria-label', 'Download photo: ' + label(p));
                if (sizesOf(p).length > 1) { dl.setAttribute('aria-haspopup', 'menu'); dl.setAttribute('aria-expanded', 'false'); }
                dl.innerHTML = DOWNLOAD_ICON;
                fig.appendChild(dl);
            }
            return fig;
        }

        function total() { return view === 'bento' ? sets.length : list.length; }
        function renderTo(target) {
            var frag = document.createDocumentFragment();
            var end = Math.min(Math.max(target, shown), total());
            for (var i = shown; i < end; i++) {
                if (view === 'bento') {
                    var set = document.createElement('div');
                    set.className = 'pgp-gallery__set pgp-gallery__set--' + sets[i].pattern;
                    sets[i].cells.forEach(function (c) { set.appendChild(tile(list[c.index], c.index, c.slot)); });
                    frag.appendChild(set);
                } else {
                    frag.appendChild(tile(list[i], i));
                }
            }
            items.insertBefore(frag, more);
            shown = end;
            more.hidden = shown >= total();
        }
        function renderMore() { renderTo(shown + (view === 'bento' ? BENTO_BATCH : BATCH)); }

        /* Infinite scroll: the marker after the last tile; down the page, or sideways inside the filmstrip */
        function watch() {
            if (io) { io.disconnect(); }
            if (!('IntersectionObserver' in window)) { renderTo(total()); return; }
            var strip = view === 'filmstrip';
            io = new IntersectionObserver(function (entries) {
                if (!entries[0].isIntersecting || shown >= total()) { return; }
                renderMore();
                /* Still in range (a tall screen): observe again to get the next batch */
                if (shown < total()) { io.unobserve(more); io.observe(more); }
            }, { root: strip ? items : null, rootMargin: strip ? '0px 800px 0px 0px' : '0px 0px 1200px 0px' });
            io.observe(more);
        }

        function rebuild() {
            var target = view === 'bento' ? BENTO_BATCH : BATCH;
            if (view === 'filmstrip') { target = Math.max(target, current + BATCH); }
            Array.prototype.slice.call(items.querySelectorAll(':scope > :not([data-pg-more])')).forEach(function (t) { t.remove(); });
            shown = 0;
            renderTo(target);
            watch();
        }

        /* Filmstrip stage */
        function show(i, focusThumb) {
            if (!list.length) { return; }
            current = Math.max(0, Math.min(i, list.length - 1));
            if (current >= shown) { renderTo(current + BATCH); }
            var p = list[current];
            var frame = stageImg.parentNode;
            frame.classList.remove('is-loaded');
            stageImg.setAttribute('data-guid', p.image);
            stageImg.onload = function () { if (stageImg.getAttribute('data-guid') === p.image) { frame.classList.add('is-loaded'); } };
            stageLqip.src = thumbUrl(p);   // the thumbnail, already loaded: shows at once, blurred
            stageImg.src = imageUrl(p, 1600);
            stageImg.alt = label(p);
            stageDesc.textContent = p.desc;
            if (stageCredit) { stageCredit.textContent = p.by ? 'Photo by ' + p.by : ''; }
            stageTags.textContent = '';
            if (qInput) p.keywords.forEach(function (n) {
                var li = document.createElement('li');
                var b = document.createElement('button');
                b.type = 'button'; b.className = 'pgp-gallery__tag'; b.textContent = n;
                b.setAttribute('data-pg-tag', n);
                b.setAttribute('aria-label', 'Search for ' + n);
                li.appendChild(b); stageTags.appendChild(li);
            });
            closeSizes(false);
            if (stageDl) {
                if (sizesOf(p).length > 1) { stageDl.setAttribute('aria-haspopup', 'menu'); stageDl.setAttribute('aria-expanded', 'false'); }
                else { stageDl.removeAttribute('aria-haspopup'); stageDl.removeAttribute('aria-expanded'); }
            }
            stepPrev.disabled = current === 0;
            stepNext.disabled = current >= list.length - 1;
            /* The next photo, fetched ahead */
            if (list[current + 1]) { var pre = new Image(); pre.src = imageUrl(list[current + 1], 1600); }

            var active = items.querySelector('.pgp-gallery__tile.is-active');
            if (active) { active.classList.remove('is-active'); }
            var btn = items.querySelector('[data-pg-index="' + current + '"]');
            if (btn) {
                btn.parentNode.classList.add('is-active');
                /* Centre the thumbnail in the strip without scrolling the page */
                var left = btn.parentNode.offsetLeft - (items.clientWidth - btn.parentNode.offsetWidth) / 2;
                items.scrollTo({ left: left, behavior: reduced.matches ? 'auto' : 'smooth' });
                if (focusThumb) { btn.focus({ preventScroll: true }); }
            }
        }

        function setView(v, index) {
            view = v;
            body.setAttribute('data-view', v);
            views.setAttribute('data-active', v);
            Array.prototype.forEach.call(views.querySelectorAll('[data-view]'), function (b) {
                b.setAttribute('aria-pressed', b.getAttribute('data-view') === v ? 'true' : 'false');
            });
            stage.hidden = v !== 'filmstrip' || !list.length;
            if (typeof index === 'number') { current = index; }
            rebuild();
            if (v === 'filmstrip') { show(current); }
            syncUrl();
        }

        function apply() {
            filter();
            current = 0;
            stage.hidden = view !== 'filmstrip' || !list.length;
            rebuild();
            if (view === 'filmstrip') { show(0); }
            syncUrl();
        }

        /* Events */
        var typing;
        if (qInput) qInput.addEventListener('input', function () {
            clearTimeout(typing);
            typing = setTimeout(function () { q = qInput.value.trim(); apply(); }, 180);
        });
        if (qInput) qInput.addEventListener('keydown', function (e) {
            /* Rock's page is one WebForms form: Enter would submit it */
            if (e.key === 'Enter') { e.preventDefault(); clearTimeout(typing); q = qInput.value.trim(); apply(); }
        });
        if (ratingSelect) ratingSelect.addEventListener('change', function () {
            minRating = parseInt(ratingSelect.value, 10) || 0; apply();
        });
        views.addEventListener('click', function (e) {
            var b = e.target.closest('[data-view]');
            if (b && b.getAttribute('data-view') !== view) { setView(b.getAttribute('data-view')); }
        });
        /* Download: one size downloads at once; more open the size menu by the button */
        var menuFor = null;
        function closeSizes(focusBack) {
            if (!sizesMenu || sizesMenu.hidden) { return; }
            sizesMenu.hidden = true;
            if (menuFor) {
                menuFor.setAttribute('aria-expanded', 'false');
                if (focusBack) { menuFor.focus(); }
            }
            menuFor = null;
        }
        function download(p, button) {
            if (!p) { return; }
            var sizes = sizesOf(p);
            if (sizes.length === 1 || !sizesMenu) {
                var a = document.createElement('a');
                a.href = sizeUrl(p, 'large'); a.setAttribute('download', downloadName(p, 'large'));
                document.body.appendChild(a); a.click(); a.remove();
                return;
            }
            if (menuFor === button) { closeSizes(true); return; }
            closeSizes(false);
            sizesMenu.textContent = '';
            sizes.forEach(function (s) {
                var item = document.createElement('a');
                item.className = 'pgp-gallery__size';
                item.setAttribute('role', 'menuitem');
                item.href = sizeUrl(p, s.size);
                item.setAttribute('download', downloadName(p, s.size));
                var name = document.createElement('span'); name.textContent = s.name;
                var dims = document.createElement('small'); dims.textContent = s.dims;
                item.appendChild(name); item.appendChild(dims);
                sizesMenu.appendChild(item);
            });
            sizesMenu.hidden = false;
            menuFor = button;
            button.setAttribute('aria-expanded', 'true');
            /* Above the button, right edges lined up; below it when there's no room */
            var r = button.getBoundingClientRect(), m = sizesMenu.getBoundingClientRect();
            var top = r.top - m.height - 8;
            if (top < 8) { top = r.bottom + 8; }
            var left = Math.min(Math.max(8, r.right - m.width), window.innerWidth - m.width - 8);
            sizesMenu.style.top = top + 'px';
            sizesMenu.style.left = left + 'px';
            sizesMenu.querySelector('a').focus();
        }
        if (sizesMenu) {
            sizesMenu.addEventListener('click', function (e) {
                if (e.target.closest('a')) { setTimeout(function () { closeSizes(true); }, 0); }
            });
            sizesMenu.addEventListener('keydown', function (e) {
                var links = Array.prototype.slice.call(sizesMenu.querySelectorAll('a'));
                var at = links.indexOf(document.activeElement);
                if (e.key === 'Escape' || e.key === 'Tab') { e.preventDefault(); closeSizes(true); }
                else if (e.key === 'ArrowDown') { e.preventDefault(); links[(at + 1) % links.length].focus(); }
                else if (e.key === 'ArrowUp') { e.preventDefault(); links[(at - 1 + links.length) % links.length].focus(); }
                else { return; }
                e.stopPropagation();
            });
            document.addEventListener('pointerdown', function (e) {
                if (menuFor && !sizesMenu.contains(e.target) && !menuFor.contains(e.target)) { closeSizes(false); }
            });
            window.addEventListener('scroll', function () { closeSizes(false); }, { passive: true });
            window.addEventListener('resize', function () { closeSizes(false); });
            items.addEventListener('scroll', function () { closeSizes(false); }, { passive: true });
        }
        if (stageDl) { stageDl.addEventListener('click', function () { download(list[current], stageDl); }); }

        items.addEventListener('click', function (e) {
            var d = e.target.closest('[data-pg-dl]');
            if (d) { download(list[parseInt(d.getAttribute('data-pg-dl'), 10)], d); return; }
            var b = e.target.closest('[data-pg-index]');
            if (!b) { return; }
            var i = parseInt(b.getAttribute('data-pg-index'), 10);
            if (view === 'filmstrip') { show(i); return; }
            /* From the bento or grid: open that photo on the filmstrip's stage
               (scroll-margin-top in photogallery.css leaves room for a fixed header) */
            setView('filmstrip', i);
            gallery.querySelector('.pgp-gallery__frame').scrollIntoView({ behavior: reduced.matches ? 'auto' : 'smooth', block: 'start' });
        });
        stepPrev.addEventListener('click', function () { show(current - 1); });
        stepNext.addEventListener('click', function () { show(current + 1); });
        stageTags.addEventListener('click', function (e) {
            var b = e.target.closest('[data-pg-tag]');
            if (!b) { return; }
            if (!qInput) { return; }
            q = b.getAttribute('data-pg-tag'); qInput.value = q; apply();
        });
        gallery.querySelector('[data-pg-reset]').addEventListener('click', function () {
            q = ''; minRating = 0;
            if (qInput) { qInput.value = ''; }
            if (ratingSelect) { ratingSelect.value = ''; }
            apply();
            if (qInput) { qInput.focus(); }
        });
        /* ← / → step through the filmstrip (not while typing or choosing) */
        document.addEventListener('keydown', function (e) {
            if (view !== 'filmstrip' || e.altKey || e.ctrlKey || e.metaKey) { return; }
            if (e.target.closest && e.target.closest('input, select, textarea, [contenteditable]')) { return; }
            if (e.key === 'ArrowLeft') { e.preventDefault(); show(current - 1, items.contains(e.target)); }
            if (e.key === 'ArrowRight') { e.preventDefault(); show(current + 1, items.contains(e.target)); }
        });

        filter();
        setView(view);
    }

    function start() {
        Array.prototype.forEach.call(document.querySelectorAll('[data-pgp-gallery]:not([data-pg-manual])'), init);
    }

    window.pgpGallery = { init: init };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start);
    } else {
        start();
    }
})();
