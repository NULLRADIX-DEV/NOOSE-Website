(function () {
    'use strict';

    var KEY = 'noose-fluid';
    var root = document.documentElement;

    function level() {
        return root.getAttribute('data-fluid') === 'mittel' ? 'mittel' : 'krass';
    }

    function setLevel(next) {
        var value = next === 'mittel' ? 'mittel' : 'krass';
        root.setAttribute('data-fluid', value);
        try { localStorage.setItem(KEY, value); } catch (e) { /* ignore */ }
    }

    function spring(k, c) {
        var pts = [];
        var x = 0, v = 0, t = 0, calm = 0;
        var dt = 1 / 240;
        while (t < 2) {
            v += (k * (1 - x) - c * v) * dt;
            x += v * dt;
            t += dt;
            if (Math.abs(1 - x) < 0.002 && Math.abs(v) < 0.02) {
                if (++calm > 24) { break; }
            } else {
                calm = 0;
            }
            if (Math.round(t * 240) % 4 === 0) { pts.push(x); }
        }
        pts.push(1);
        return {
            easing: 'linear(0, ' + pts.map(function (p) { return +p.toFixed(4); }).join(', ') + ')',
            duration: Math.round(t * 1000)
        };
    }

    var lastPoint = null;
    var tracked = new Map();
    var popoverSelector = '.mud-popover:not(.noose-nachbild):not(.noose-kopfmenue-popover):not([class*="mud-tooltip"])';
    var resizer = typeof ResizeObserver === 'function' ? new ResizeObserver(function (entries) {
        entries.forEach(function (e) { remember(e.target); });
    }) : null;

    function notePoint(x, y) {
        lastPoint = { x: x, y: y, t: performance.now() };
    }

    document.addEventListener('pointerdown', function (e) {
        notePoint(e.clientX, e.clientY);
        refreshAll();
    }, true);

    document.addEventListener('keydown', function (e) {
        if ((e.key === 'Enter' || e.key === ' ') && e.target && e.target.getBoundingClientRect) {
            var r = e.target.getBoundingClientRect();
            notePoint(r.left + r.width / 2, r.top + r.height / 2);
        } else {
            lastPoint = null;
        }
    }, true);

    document.addEventListener('animationend', function (e) {
        if (tracked.has(e.target)) { remember(e.target); }
        if (e.animationName === 'noose-tab-ein') { e.target.classList.remove('noose-reiter-neu'); }
    }, true);

    var tabWatch = new WeakMap();

    function markNewPanel(el, panels) {
        if (!el || el.nodeType !== 1 || el.parentNode !== panels) { return; }
        if (window.getComputedStyle(el).display === 'none') { return; }
        el.classList.add('noose-reiter-neu');
        window.setTimeout(function () { el.classList.remove('noose-reiter-neu'); }, 1200);
    }

    function startTabSwitch(e) {
        var tab = e.target && e.target.closest ? e.target.closest('.mud-tab') : null;
        var tabs = tab ? tab.closest('.mud-tabs') : null;
        if (!tabs) { return; }
        var panels = tabs.querySelector('.mud-tabs-panels') || tabs;
        var old = tabWatch.get(tabs);
        if (old) { old.observer.disconnect(); window.clearTimeout(old.timer); }
        var observer = new MutationObserver(function (records) {
            records.forEach(function (r) {
                if (r.type === 'childList') {
                    r.addedNodes.forEach(function (n) { markNewPanel(n, panels); });
                } else if (r.target.parentNode === panels) {
                    markNewPanel(r.target, panels);
                }
            });
        });
        observer.observe(panels, { childList: true, attributes: true, attributeFilter: ['style', 'hidden'], subtree: true });
        tabWatch.set(tabs, { observer: observer, timer: window.setTimeout(function () { observer.disconnect(); tabWatch.delete(tabs); }, 1000) });
    }

    document.addEventListener('click', startTabSwitch, true);
    document.addEventListener('keydown', function (e) {
        var key = e.key || '';
        if (key === 'Enter' || key === ' ' || key.indexOf('Arrow') === 0) { startTabSwitch(e); }
    }, true);

    function refreshAll() {
        tracked.forEach(function (info, el) { remember(el); });
    }

    function remember(el) {
        var info = tracked.get(el);
        if (!info) { return; }
        var running = el.getAnimations().some(function (a) { return a.animationName && a.animationName.indexOf('noose-') === 0; });
        if (running) { return; }
        var r = el.getBoundingClientRect();
        if (r.width < 1 || r.height < 1 || r.left < -5000 || r.top < -5000) { return; }
        info.rect = { left: r.left, top: r.top, width: r.width, height: r.height };
        if (info.snap !== undefined) { info.snap = el.firstElementChild ? build(el, info.rect) : null; }
    }

    function setOrigin(el, clamp) {
        el.style.removeProperty('--noose-ursprung-x');
        el.style.removeProperty('--noose-ursprung-y');
        if (!lastPoint || performance.now() - lastPoint.t > 1000) { return true; }
        var r = el.getBoundingClientRect();
        if (r.width < 1 || r.height < 1 || r.left < -5000 || r.top < -5000) { return false; }
        var w = r.width;
        var h = r.height;
        var left = r.left;
        var top = r.top;
        if (!clamp) {
            w = el.offsetWidth;
            h = el.offsetHeight;
            left = r.left + r.width / 2 - w / 2;
            top = r.top + r.height / 2 - h / 2;
        }
        var x = lastPoint.x - left;
        var y = lastPoint.y - top;
        if (clamp) {
            x = Math.min(Math.max(x, 0), w);
            y = Math.min(Math.max(y, 0), h);
        }
        el.style.setProperty('--noose-ursprung-x', Math.round(x) + 'px');
        el.style.setProperty('--noose-ursprung-y', Math.round(y) + 'px');
        return true;
    }

    function opened(el, clamp) {
        if (tracked.has(el)) { return; }
        tracked.set(el, clamp ? { rect: null, snap: null } : { rect: null });
        if (resizer) { resizer.observe(el); }
        var tries = 0;
        var settle = function () {
            if (!el.isConnected || !tracked.has(el)) { return; }
            if (!setOrigin(el, clamp) && ++tries < 4) { requestAnimationFrame(settle); return; }
            remember(el);
        };
        settle();
        requestAnimationFrame(function () { requestAnimationFrame(function () { remember(el); }); });
    }

    function untrack(el) {
        var info = tracked.get(el);
        tracked.delete(el);
        if (resizer) { resizer.unobserve(el); }
        return info;
    }

    function build(el, rect) {
        if (!rect || el.querySelector('input[type=password]')) { return null; }
        var g = el.cloneNode(true);
        g.removeAttribute('id');
        [].forEach.call(g.querySelectorAll('[id]'), function (n) { n.removeAttribute('id'); });
        [].forEach.call(g.querySelectorAll('iframe, video, audio, object, embed'), function (n) { n.remove(); });
        g.classList.add('noose-nachbild');
        g.setAttribute('aria-hidden', 'true');
        g.setAttribute('inert', '');
        var s = g.style;
        s.position = 'fixed';
        s.left = rect.left + 'px';
        s.top = rect.top + 'px';
        s.right = 'auto';
        s.bottom = 'auto';
        s.width = rect.width + 'px';
        s.height = rect.height + 'px';
        s.margin = '0';
        s.boxSizing = 'border-box';
        s.pointerEvents = 'none';
        s.setProperty('max-width', 'none', 'important');
        s.setProperty('max-height', 'none', 'important');
        return g;
    }

    function show(g) {
        if (!g) { return; }
        document.body.appendChild(g);
        setTimeout(function () { g.remove(); }, 180);
    }

    function closed(el) {
        var info = untrack(el);
        if (!info) { return; }
        show(info.snap !== undefined ? info.snap : build(el, info.rect));
    }

    function eachMatch(node, selector, fn) {
        if (node.matches(selector)) { fn(node); }
        [].forEach.call(node.querySelectorAll(selector), fn);
    }

    var addedSelector = '[data-fluid-zahl], .mud-dialog, .mud-popover-open';
    var hadOpen = /(^|\s)mud-popover-open(\s|$)/;
    var ROW_STEP = 30;
    var ROW_MAX = 8;
    var ROW_TOTAL = 280;
    var ROW_LIVE = 3;
    var ROW_FADE_MAX = 3;
    var bumps = new WeakMap();
    var ROW_FADE = 120;
    var rowEase = null;
    var badgeSpring = null;
    var lastText = new WeakMap();
    var badgeObserver = typeof MutationObserver === 'function' ? new MutationObserver(function (records) {
        var seen = new Set();
        records.forEach(function (rec) {
            var el = rec.target.nodeType === 1 ? rec.target : rec.target.parentElement;
            while (el && !el.hasAttribute('data-fluid-zahl')) { el = el.parentElement; }
            if (el && !seen.has(el)) { seen.add(el); bumpBadge(el); }
        });
    }) : null;

    function inPrint(el) {
        return !!el.closest('.druck-seite, .noose-druck');
    }

    function watchBadge(el) {
        if (!badgeObserver || lastText.has(el)) { return; }
        lastText.set(el, el.textContent);
        badgeObserver.observe(el, { characterData: true, childList: true, subtree: true });
    }

    function bumpBadge(el) {
        if (!el || !el.isConnected || inPrint(el)) { return; }
        var text = el.textContent;
        var before = lastText.get(el);
        lastText.set(el, text);
        if (before === text || !text.trim()) { return; }
        var target = el.querySelector('.mud-badge');
        if (!target && el.classList.contains('mud-badge-root')) { return; }
        target = target || el;
        if (!target.animate) { return; }
        if (!badgeSpring) { badgeSpring = spring(15, 0.3); }
        var up = !(parseInt(text, 10) < parseInt(before, 10));
        var last = bumps.get(target);
        if (last) { last.cancel(); }
        bumps.set(target, target.animate(
            [{ transform: up ? 'scale(1.3, 0.7)' : 'scale(0.7, 1.3)' }, { transform: 'scale(1, 1)' }],
            { duration: 850, easing: badgeSpring.easing }
        ));
    }

    function enterRows(rows, live) {
        if (live) {
            rows.forEach(function (r) {
                r.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 200, easing: 'cubic-bezier(0.3, 0.7, 0.4, 1)', fill: 'backwards' });
            });
            return;
        }
        if (!rowEase) {
            rowEase = getComputedStyle(root).getPropertyValue('--noose-feder-ruhig').trim() || 'ease-out';
        }
        rows.forEach(function (r, i) {
            var delay = Math.min(i, ROW_MAX - 1) * ROW_STEP;
            r.animate(
                [{ opacity: 0, transform: 'translateY(14px)' }, { opacity: 1, transform: 'translateY(0)' }],
                { duration: ROW_TOTAL - delay, delay: delay, easing: rowEase, fill: 'backwards' }
            );
        });
    }

    function readFade(x, body, br) {
        var ref = x.next && x.next.isConnected ? x.next : (x.prev && x.prev.isConnected ? x.prev : null);
        if (!ref || x.node.querySelector('input[type=password]')) { return null; }
        var rr = ref.getBoundingClientRect();
        if (rr.height < 1) { return null; }
        return {
            node: x.node,
            top: ref === x.next ? rr.top : rr.bottom,
            height: rr.height,
            widths: [].map.call(ref.children, function (c) { return c.getBoundingClientRect().width; })
        };
    }

    function writeFade(f, br) {
        var g = f.node.cloneNode(true);
        g.removeAttribute('id');
        [].forEach.call(g.querySelectorAll('[id]'), function (n) { n.removeAttribute('id'); });
        [].forEach.call(g.querySelectorAll('iframe, video, audio, object, embed'), function (n) { n.remove(); });
        g.classList.add('noose-nachbild');
        g.setAttribute('aria-hidden', 'true');
        g.setAttribute('inert', '');
        [].forEach.call(g.children, function (c, i) {
            c.style.flex = '0 0 ' + (f.widths[i] || 0) + 'px';
            c.style.boxSizing = 'border-box';
            c.style.overflow = 'hidden';
        });
        var s = g.style;
        s.display = 'flex';
        s.position = 'fixed';
        s.left = br.left + 'px';
        s.top = f.top + 'px';
        s.width = br.width + 'px';
        s.height = f.height + 'px';
        s.margin = '0';
        s.pointerEvents = 'none';
        document.body.appendChild(g);
        g.animate([{ opacity: 1 }, { opacity: 0 }], { duration: ROW_FADE, easing: 'ease-out', fill: 'forwards' });
        setTimeout(function () { g.remove(); }, 180);
    }

    function settleRows(batch, body) {
        if (!body.isConnected || inPrint(body)) { return; }
        var added = batch.added.filter(function (r) { return r.isConnected; });
        if (added.length) { enterRows(added, !batch.removed.length && added.length <= ROW_LIVE); return; }
        if (!batch.removed.length || batch.removed.length > ROW_FADE_MAX) { return; }
        var br = body.getBoundingClientRect();
        if (br.width < 1) { return; }
        var reads = batch.removed.map(function (x) { return readFade(x, body, br); }).filter(Boolean);
        reads.forEach(function (f) { writeFade(f, br); });
    }

    function onMutations(records) {
        var batches = null;
        records.forEach(function (rec) {
            if (rec.type === 'attributes') {
                var t = rec.target;
                if (!t.classList.contains('mud-popover') || !t.matches(popoverSelector)) { return; }
                var was = hadOpen.test(rec.oldValue || '');
                var now = t.classList.contains('mud-popover-open');
                if (!was && now) { opened(t, true); }
                else if (was && !now) { closed(t); }
                return;
            }
            if (rec.target.classList && rec.target.classList.contains('mud-table-body')) {
                if (!batches) { batches = new Map(); }
                var batch = batches.get(rec.target);
                if (!batch) { batch = { added: [], removed: [] }; batches.set(rec.target, batch); }
                [].forEach.call(rec.addedNodes, function (n) {
                    if (n.nodeType === 1 && n.tagName === 'TR' && !n.classList.contains('noose-nachbild')) { batch.added.push(n); }
                });
                [].forEach.call(rec.removedNodes, function (n) {
                    if (n.nodeType === 1 && n.tagName === 'TR' && !n.classList.contains('noose-nachbild')) {
                        batch.removed.push({ node: n, prev: rec.previousSibling, next: rec.nextSibling });
                    }
                });
            }
            [].forEach.call(rec.addedNodes, function (n) {
                if (n.nodeType !== 1 || n.classList.contains('noose-nachbild')) { return; }
                eachMatch(n, addedSelector, function (m) {
                    if (m.hasAttribute('data-fluid-zahl')) { watchBadge(m); }
                    if (m.matches('.mud-dialog:not(.noose-nachbild)')) { opened(m, false); }
                    else if (m.matches('.mud-popover-open') && m.matches(popoverSelector)) { opened(m, true); }
                });
            });
            if (!tracked.size) { return; }
            [].forEach.call(rec.removedNodes, function (n) {
                if (n.nodeType !== 1 || n.classList.contains('noose-nachbild')) { return; }
                eachMatch(n, '.mud-dialog, .mud-popover', function (d) { if (tracked.has(d)) { closed(d); } });
            });
        });
        if (batches) { batches.forEach(settleRows); }
    }

    function watchOverlays() {
        new MutationObserver(onMutations).observe(document.body, {
            childList: true, subtree: true, attributes: true, attributeFilter: ['class'], attributeOldValue: true
        });
    }

    function start() {
        watchOverlays();
        [].forEach.call(document.querySelectorAll('[data-fluid-zahl]'), watchBadge);
    }

    if (document.body) { start(); } else { document.addEventListener('DOMContentLoaded', start); }

    var WAIT_MAX = 250;
    var REPEAT_GAP = 3000;
    var LIST_TYPES = ['personen', 'fraktionen', 'vorgaenge', 'operationen', 'personengruppen', 'parteien', 'drogenrouten', 'taskforces'];
    var vt = null;
    var lastBegin = null;
    var interactive = false;
    var currentPath = norm(location.pathname);

    function norm(path) {
        var p = String(path || '');
        if (!/^[a-z][a-z0-9+.-]*:/i.test(p) && p.charAt(0) !== '/') { p = '/' + p; }
        try { p = new URL(p, location.href).pathname; } catch (e) { p = p.split('?')[0].split('#')[0]; }
        try { p = decodeURI(p); } catch (e) { /* ignore */ }
        return p.replace(/^\/+|\/+$/g, '').toLowerCase();
    }

    function recordType(path) {
        var parts = path.split('/');
        return parts.length === 2 && parts[1] && parts[1] !== 'neu' && LIST_TYPES.indexOf(parts[0]) >= 0 ? parts[0] : null;
    }

    function isPrint(path) {
        return /(^|\/)druck$/.test(path) || path === 'urkunden' || path.indexOf('urkunden/') === 0;
    }

    function content() {
        return document.querySelector('.noose-seite-inhalt') || document.body;
    }

    function canRun() {
        return interactive && typeof document.startViewTransition === 'function'
            && document.visibilityState !== 'hidden' && !document.querySelector('[data-fluid-aus]');
    }

    function pathOf(href) {
        var url;
        try { url = new URL(href, location.href); } catch (e) { return null; }
        return url.origin === location.origin ? norm(url.pathname) : null;
    }

    function recordLink(row, type) {
        return [].filter.call(row.querySelectorAll('a[href]'), function (a) {
            var p = pathOf(a.href);
            return p && recordType(p) === type;
        })[0] || null;
    }

    function findRow(path) {
        return [].filter.call(content().querySelectorAll('tr.mud-table-row a[href]'), function (a) {
            return pathOf(a.href) === path;
        }).map(function (a) { return a.closest('tr'); })[0] || null;
    }

    function name(state, el) {
        el.style.setProperty('view-transition-name', 'noose-akte');
        state.named.push(el);
    }

    function unname(state) {
        state.named.forEach(function (el) {
            el.style.removeProperty('view-transition-name');
            el.classList.remove('noose-akte-zeile');
        });
        state.named = [];
    }

    function counterpart(state, late) {
        if (state.mode === 'ein') {
            return content().querySelector('.noose-aktenkopf:not([aria-busy])')
                || (late ? content().querySelector('.noose-aktenkopf') : null);
        }
        if (state.mode === 'aus') { return findRow(state.from); }
        return null;
    }

    function settle(state, late) {
        if (state.settled) { return; }
        state.settled = true;
        window.clearTimeout(state.timer);
        try {
            if (state.observer) { state.observer.disconnect(); }
            if (state.dead) { return; }
            var el = counterpart(state, late);
            if (el) {
                name(state, el);
                finishEntry(el);
            } else if (state.mode === 'aus') {
                root.classList.remove('noose-auftauchen');
            }
            var box = content();
            if (box !== document.body) {
                var top = box.getBoundingClientRect().top;
                var bar = document.querySelector('.mud-appbar');
                var edge = bar ? bar.getBoundingClientRect().bottom : 0;
                root.style.setProperty('--noose-seite-versatz', Math.round(state.oldTop - top) + 'px');
                root.style.setProperty('--noose-seite-kante', Math.max(0, Math.round(edge - top)) + 'px');
            }
        } finally {
            if (state.resolve) { state.resolve(); }
        }
    }

    function finishEntry(el) {
        el.getAnimations().forEach(function (a) {
            if (a.animationName !== 'noose-eintritt') { return; }
            try { a.finish(); } catch (x) { /* ignore */ }
        });
    }

    function waitFor(state) {
        if (state.settled || !state.resolve || !state.ready) { return; }
        if (state.mode === 'seite' || counterpart(state)) { settle(state); return; }
        if (!state.observer) {
            state.observer = new MutationObserver(function () { if (counterpart(state)) { settle(state); } });
            state.observer.observe(content(), { childList: true, subtree: true });
        }
    }

    function tuneFlight() {
        var s = getComputedStyle(root);
        var ms = parseFloat(s.getPropertyValue('--noose-fluss-flug'));
        var ease = s.getPropertyValue('--noose-feder').trim();
        if (!ms) { return; }
        document.getAnimations().forEach(function (a) {
            var e = a.effect;
            if (!e || e.pseudoElement !== '::view-transition-group(noose-akte)') { return; }
            try { e.updateTiming({ duration: ms, easing: ease || 'ease' }); } catch (x) { /* ignore */ }
        });
    }

    function cleanup(state) {
        unname(state);
        if (vt !== state) { return; }
        vt = null;
        var diving = root.classList.contains('noose-eintauchen');
        root.classList.remove('noose-uebergang', 'noose-eintauchen', 'noose-auftauchen');
        root.style.removeProperty('--noose-seite-versatz');
        root.style.removeProperty('--noose-seite-kante');
        if (diving) { [].forEach.call(content().querySelectorAll('.noose-aktenkopf.noose-eintritt'), finishEntry); }
    }

    function stop(state) {
        state.dead = true;
        unname(state);
        settle(state);
        try { state.transition.skipTransition(); } catch (e) { /* ignore */ }
    }

    function begin(from, to, row) {
        if (!canRun() || to === from || isPrint(to) || isPrint(from)) { return; }
        if (vt && vt.to === to) { return; }
        var now = performance.now();
        if (!vt && lastBegin && lastBegin.from === from && lastBegin.to === to && now - lastBegin.t < REPEAT_GAP) { return; }
        lastBegin = { from: from, to: to, t: now };
        if (vt) { var old = vt; vt = null; stop(old); }

        var state = { from: from, to: to, mode: 'seite', named: [], ready: false, settled: false };
        var type = recordType(to);
        var head = recordType(from) && from.split('/')[0] === to ? content().querySelector('.noose-aktenkopf') : null;
        if (row && type && type === from) {
            state.mode = 'ein';
            row.classList.add('noose-akte-zeile');
            name(state, row);
        } else if (head) {
            state.mode = 'aus';
            name(state, head);
        }
        root.style.removeProperty('--noose-seite-versatz');
        root.style.removeProperty('--noose-seite-kante');
        root.classList.remove('noose-eintauchen', 'noose-auftauchen');
        root.classList.add('noose-uebergang');
        if (state.mode === 'ein') { root.classList.add('noose-eintauchen'); }
        if (state.mode === 'aus') { root.classList.add('noose-auftauchen'); }
        vt = state;

        try {
            state.transition = document.startViewTransition(function () {
                state.oldTop = content().getBoundingClientRect().top;
                return new Promise(function (resolve) {
                    state.resolve = resolve;
                    if (state.dead) { resolve(); return; }
                    state.timer = window.setTimeout(function () { settle(state, true); }, WAIT_MAX);
                    waitFor(state);
                });
            });
        } catch (e) {
            cleanup(state);
            return;
        }
        state.transition.ready.then(function () { if (state.mode !== 'seite') { tuneFlight(); } }, noop);
        if (state.transition.updateCallbackDone) { state.transition.updateCallbackDone.then(noop, noop); }
        state.transition.finished.then(function () { cleanup(state); }, function () { cleanup(state); });
    }

    function safeBegin(from, to, row) {
        try { begin(from, to, row); } catch (e) { /* ignore */ }
    }

    function pageReady(path) {
        interactive = true;
        if (vt && vt.to === norm(path)) {
            vt.ready = true;
            waitFor(vt);
        }
    }

    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) { return; }
        var t = e.target && e.target.closest ? e.target : null;
        if (!t) { return; }
        var a = t.closest('a[href]');
        var row = t.closest('tr.mud-table-row');
        var to;
        if (a) {
            if ((a.target && a.target !== '_self') || a.hasAttribute('download')) { return; }
            to = pathOf(a.href);
        } else if (row && LIST_TYPES.indexOf(currentPath) >= 0) {
            if (t.closest('button, input, select, textarea, label, [role=button], [role=checkbox], [role=menuitem], .mud-menu')) { return; }
            var link = recordLink(row, currentPath);
            to = link ? pathOf(link.href) : null;
        }
        if (to === null || to === undefined || to === currentPath) { return; }
        safeBegin(currentPath, to, row && LIST_TYPES.indexOf(currentPath) >= 0 ? row : null);
    }, true);

    var pushState = history.pushState;
    var replaceState = history.replaceState;

    history.pushState = function () {
        var from = currentPath;
        var result = pushState.apply(this, arguments);
        currentPath = norm(location.pathname);
        if (currentPath !== from) { safeBegin(from, currentPath, null); }
        return result;
    };

    history.replaceState = function () {
        var from = currentPath;
        var result = replaceState.apply(this, arguments);
        currentPath = norm(location.pathname);
        if (vt && !vt.settled && currentPath !== from) { vt.to = currentPath; }
        return result;
    };

    window.addEventListener('popstate', function () {
        var from = currentPath;
        currentPath = norm(location.pathname);
        if (currentPath !== from) { safeBegin(from, currentPath, null); }
    });

    if (window.navigation && typeof window.navigation.addEventListener === 'function') {
        window.navigation.addEventListener('navigate', function (e) {
            if (vt && e.destination && e.destination.sameDocument === false) { var old = vt; stop(old); cleanup(old); }
        });
    }

    function noop() { }

    window.nooseFluid = {
        setLevel: setLevel,
        level: level,
        spring: spring,
        pageReady: pageReady,
        attachDrops: noop,
        detachDrops: noop,
        bumpBadge: bumpBadge,
        get transitioning() { return vt !== null; }
    };
})();
