/*
 * Photo Gallery Pro: shared event galleries (the photoshare Lava shortcode,
 * shortcode-share.lava). Loaded by the shortcode with AddScriptLink, after photogallery.js.
 *
 * Choosing an event asks Share/Photos for its photos. Without a valid unlock cookie that
 * answers 401, so the password dialog opens; Share/Unlock checks the password and sets the
 * cookie, then the photos load. They open in a copy of the public gallery (the
 * <template data-share-gallery>, run by window.pgpGallery.init) with Large and Medium
 * downloads through Share/Download. The address keeps the open event (?event=guid), so
 * Back and a shared link work.
 */
(function () {
    'use strict';

    function init(root) {
        if (root.hasAttribute('data-ps-ready')) { return; }
        root.setAttribute('data-ps-ready', '');

        var api = root.getAttribute('data-api');
        var only = root.hasAttribute('data-only');
        var template = root.querySelector('template[data-share-gallery]');
        var galleryView = root.querySelector('.pgp-share__gallery');
        var status = root.querySelector('.pgp-share__status');
        var back = root.querySelector('.pgp-share__back');
        var dialog = root.querySelector('.pgp-share__dialog');
        var dialogEvent = root.querySelector('.pgp-share__dialog-event');
        var input = root.querySelector('.pgp-share__password');
        var error = root.querySelector('.pgp-share__error');
        var unlockBtn = root.querySelector('.pgp-share__unlock');
        var cancelBtn = root.querySelector('.pgp-share__cancel');
        var pending = null;      // the event waiting on its password
        var lastButton = null;   // focus returns here

        if (only) { back.hidden = true; }

        function reply(response) {
            return response.json().catch(function () { return {}; }).then(function (data) {
                return { status: response.status, data: data || {} };
            });
        }

        function eventName(guid) {
            var b = root.querySelector('.pgp-share__event[data-event="' + guid + '"]');
            return b ? b.getAttribute('data-name') : '';
        }

        function setAddress(guid, push) {
            var u = new URL(location.href);
            if (guid) {
                u.searchParams.set('event', guid);
            } else {
                ['event', 'q', 'rating', 'view'].forEach(function (k) { u.searchParams.delete(k); });
            }
            if (u.href === location.href) { return; }
            if (push) { history.pushState({ pgpShare: guid || '' }, '', u.href); }
            else { history.replaceState({ pgpShare: guid || '' }, '', u.href); }
        }

        function clearGallery() {
            var old = galleryView.querySelector('[data-pgp-gallery]');
            if (old) { old.remove(); }
            status.textContent = '';
        }

        function showList() {
            clearGallery();
            root.classList.remove('is-open');
            if (lastButton) { lastButton.focus(); }
        }

        function showPhotos(guid, data, push) {
            clearGallery();
            var section = template.content.firstElementChild.cloneNode(true);
            if (!section.matches('[data-pgp-gallery]')) { section = section.querySelector('[data-pgp-gallery]'); }
            section.setAttribute('data-photos', JSON.stringify(data.Photos || []));
            section.setAttribute('data-download-url', section.getAttribute('data-download-url').replace('{event}', encodeURIComponent(guid)));
            var title = section.querySelector('.pgp-gallery__title');
            if (title) { title.textContent = data.Name || eventName(guid) || 'Photos'; }
            galleryView.appendChild(section);
            root.classList.add('is-open');
            setAddress(guid, push);
            window.pgpGallery.init(section);
            var top = root.getBoundingClientRect().top + window.pageYOffset - 16;
            if (window.pageYOffset > top) { window.scrollTo(0, top); }
            (title || back).setAttribute('tabindex', '-1');
            (title || back).focus({ preventScroll: true });
        }

        function openEvent(guid, push) {
            if (!guid) { return; }
            fetch(api + 'Photos?event=' + encodeURIComponent(guid), { credentials: 'same-origin', headers: { 'Accept': 'application/json' } })
                .then(reply)
                .then(function (res) {
                    if (res.status === 200) { showPhotos(guid, res.data, push); return; }
                    if (res.status === 401) { askPassword(guid, push); return; }
                    showList();
                    root.classList.add('is-open');
                    status.textContent = res.data.Message || 'These photos can’t be shown right now.';
                })
                .catch(function () {
                    status.textContent = 'These photos can’t be shown right now. Check your connection and try again.';
                    root.classList.add('is-open');
                });
        }

        function askPassword(guid, push) {
            pending = { guid: guid, push: push };
            dialogEvent.textContent = eventName(guid);
            input.value = '';
            error.textContent = '';
            if (typeof dialog.showModal === 'function') { dialog.showModal(); } else { dialog.setAttribute('open', ''); }
            input.focus();
        }

        function closeDialog() {
            if (typeof dialog.close === 'function') { dialog.close(); } else { dialog.removeAttribute('open'); }
            pending = null;
        }

        function unlock() {
            if (!pending || unlockBtn.disabled) { return; }
            if (!input.value.trim()) { error.textContent = 'Type the password.'; input.focus(); return; }
            var target = pending;
            unlockBtn.disabled = true;
            unlockBtn.classList.add('is-busy');
            error.textContent = '';
            fetch(api + 'Unlock', {
                method: 'POST',
                credentials: 'same-origin',
                headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
                body: JSON.stringify({ Event: target.guid, Password: input.value })
            })
                .then(reply)
                .then(function (res) {
                    if (res.status === 200) { closeDialog(); openEvent(target.guid, target.push); return; }
                    error.textContent = res.data.Message || 'That didn’t work. Try again.';
                    input.select();
                })
                .catch(function () { error.textContent = 'That didn’t work. Check your connection and try again.'; })
                .then(function () { unlockBtn.disabled = false; unlockBtn.classList.remove('is-busy'); });
        }

        root.addEventListener('click', function (e) {
            var card = e.target.closest('.pgp-share__event');
            if (card) { lastButton = card; openEvent(card.getAttribute('data-event'), true); }
        });
        back.addEventListener('click', function () {
            if (history.state && history.state.pgpShare) { history.back(); }
            else { setAddress('', false); showList(); }
        });
        unlockBtn.addEventListener('click', unlock);
        cancelBtn.addEventListener('click', closeDialog);
        dialog.addEventListener('close', function () { pending = null; });
        /* Enter unlocks; the page may be one big form, so it must never submit it */
        input.addEventListener('keydown', function (e) {
            if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); unlock(); }
        });
        dialog.addEventListener('click', function (e) { if (e.target === dialog) { closeDialog(); } });

        window.addEventListener('popstate', function () {
            var guid = new URLSearchParams(location.search).get('event');
            if (guid) { openEvent(guid.toLowerCase(), false); } else if (!only) { showList(); }
        });

        var first = root.getAttribute('data-open');
        if (first) { openEvent(first, false); }
    }

    function start() {
        Array.prototype.forEach.call(document.querySelectorAll('[data-pgp-share]'), init);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', start);
    } else {
        start();
    }
})();
