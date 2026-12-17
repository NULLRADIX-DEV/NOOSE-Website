(function () {
    'use strict';

    var KEY = 'noose-fluid-stufe';
    var root = document.documentElement;

    function level() {
        return root.getAttribute('data-fluid') === 'krass' ? 'krass' : 'mittel';
    }

    function setLevel(next) {
        var value = next === 'krass' ? 'krass' : 'mittel';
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
        entries.forEach(function (e) { remember(e.target, true); });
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
        if (tracked.has(e.target)) { remember(e.target, true); }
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

    function remember(el, deep) {
        var info = tracked.get(el);
        if (!info) { return; }
        var running = el.getAnimations().some(function (a) { return a.animationName && a.animationName.indexOf('noose-') === 0; });
        if (running) { return; }
        var r = el.getBoundingClientRect();
        if (r.width < 1 || r.height < 1 || r.left < -5000 || r.top < -5000) { return; }
        info.rect = { left: r.left, top: r.top, width: r.width, height: r.height };
        // gone at close
        if (info.snap !== undefined && (deep || info.dirty || !info.snap)) {
            info.snap = el.firstElementChild ? copy(el) : null;
            info.dirty = false;
        }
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
            remember(el, true);
        };
        settle();
        requestAnimationFrame(function () { requestAnimationFrame(function () { remember(el, true); }); });
    }

    function untrack(el) {
        var info = tracked.get(el);
        tracked.delete(el);
        if (resizer) { resizer.unobserve(el); }
        return info;
    }

    function copy(el) {
        if (el.querySelector('input[type=password]')) { return null; }
        var g = el.cloneNode(true);
        g.removeAttribute('id');
        [].forEach.call(g.querySelectorAll('[id]'), function (n) { n.removeAttribute('id'); });
        [].forEach.call(g.querySelectorAll('iframe, video, audio, object, embed'), function (n) { n.remove(); });
        // never announced
        [g].concat([].slice.call(g.querySelectorAll('[role], [aria-live], [aria-atomic]'))).forEach(function (n) {
            n.removeAttribute('role');
            n.removeAttribute('aria-live');
            n.removeAttribute('aria-atomic');
        });
        g.classList.add('noose-nachbild');
        g.setAttribute('aria-hidden', 'true');
        g.setAttribute('inert', '');
        return g;
    }

    function build(el, rect) {
        return rect ? place(copy(el), rect) : null;
    }

    function place(g, rect) {
        if (!g || !rect) { return null; }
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
        show(info.snap !== undefined ? place(info.snap, info.rect) : build(el, info.rect));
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
            if (rec.type === 'attributes') { ringBell(rec.target); return; }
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
        var bell = el.hasAttribute('data-fluid-glocke');
        if (bell) { rings.set(el, ringCount(el)); }
        badgeObserver.observe(el, bell
            ? { characterData: true, childList: true, subtree: true, attributes: true, attributeFilter: ['data-fluid-glocke'] }
            : { characterData: true, childList: true, subtree: true });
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

    var SNACK_OUT = 260;
    var SNACK_FLOW = 640;
    var BELL_SWING = 18;
    var BELL_TIME = 800;
    var rings = new WeakMap();
    var swings = new WeakMap();
    var snacks = new Map();
    var snackEase = null;
    var swingFrames = null;

    function ringCount(el) {
        return parseInt(el.getAttribute('data-fluid-glocke'), 10) || 0;
    }

    function ringBell(el) {
        if (!el.isConnected || !el.hasAttribute('data-fluid-glocke')) { return; }
        var now = ringCount(el);
        var before = rings.has(el) ? rings.get(el) : now;
        rings.set(el, now);
        // rises only
        if (!(now > before)) { return; }
        var svg = el.querySelector('button svg');
        if (!svg || !svg.animate) { return; }
        if (!swingFrames) {
            swingFrames = [];
            for (var i = 0; i <= 16; i++) {
                var t = i / 16;
                var deg = BELL_SWING * Math.exp(-3 * t) * Math.sin(t * Math.PI * 5);
                swingFrames.push({ transform: 'rotate(' + deg.toFixed(2) + 'deg)' });
            }
        }
        var last = swings.get(svg);
        if (last) { last.cancel(); }
        svg.style.transformOrigin = '50% 10%';
        swings.set(svg, svg.animate(swingFrames, { duration: BELL_TIME, easing: 'linear' }));
    }

    function isSnack(n) {
        return n.nodeType === 1 && n.classList.contains('mud-snackbar') && !n.classList.contains('noose-nachbild');
    }

    // transform-free offsets
    function snackRect(box, br, s) {
        return { left: br.left + s.offsetLeft, top: br.top + s.offsetTop, width: s.offsetWidth, height: s.offsetHeight };
    }

    function measureSnacks(box, flow) {
        if (!box.isConnected) { return; }
        var br = box.getBoundingClientRect();
        [].forEach.call(box.children, function (s) {
            if (!isSnack(s)) { return; }
            var r = snackRect(box, br, s);
            var old = snacks.get(s);
            snacks.set(s, r);
            if (!flow || !old || !s.animate) { return; }
            var dy = old.top - r.top;
            if (Math.abs(dy) < 1) { return; }
            if (!snackEase) {
                snackEase = getComputedStyle(root).getPropertyValue('--noose-feder-fest-mittel').trim() || 'ease-out';
            }
            s.animate(
                [{ transform: 'translateY(' + dy + 'px)' }, { transform: 'translateY(0)' }],
                { duration: SNACK_FLOW, easing: snackEase, composite: 'add' }
            );
        });
    }

    function glideSnack(s) {
        // moved, not gone
        if (s.isConnected) { return; }
        var rect = snacks.get(s);
        snacks.delete(s);
        if (!rect || rect.width < 1 || rect.height < 1) { return; }
        var g = build(s, rect);
        if (!g || !g.animate) { return; }
        g.style.zIndex = 'var(--mud-zindex-snackbar)';
        g.style.animation = 'none';
        document.body.appendChild(g);
        g.animate(
            [{ transform: 'none' }, { opacity: 0, transform: 'translateY(24px) scale(0.94)' }],
            { duration: SNACK_OUT, easing: 'ease-in', fill: 'forwards' }
        );
        setTimeout(function () { g.remove(); }, SNACK_OUT + 40);
    }

    function measureAllSnacks() {
        snacks.forEach(function (r, s) { if (!s.isConnected) { snacks.delete(s); } });
        if (!snacks.size) { return; }
        [].forEach.call(document.querySelectorAll('#mud-snackbar-container'), function (box) { measureSnacks(box, false); });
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

    function markDirty(node) {
        var el = node.nodeType === 1 ? node : node.parentElement;
        var host = el && el.closest('.mud-popover');
        var info = host && tracked.get(host);
        if (info) { info.dirty = true; }
    }

    function onMutations(records) {
        var batches = null;
        var boxes = null;
        records.forEach(function (rec) {
            if (tracked.size) { markDirty(rec.target); }
            if (rec.type === 'characterData') { return; }
            if (rec.type === 'childList' && rec.target.id === 'mud-snackbar-container') {
                if (!boxes) { boxes = new Set(); }
                boxes.add(rec.target);
            }
            if (snacks.size) {
                [].forEach.call(rec.removedNodes, function (n) {
                    if (n.nodeType !== 1 || n.classList.contains('noose-nachbild')) { return; }
                    eachMatch(n, '.mud-snackbar', function (s) { if (snacks.has(s)) { glideSnack(s); } });
                });
            }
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
        if (boxes) { boxes.forEach(function (box) { measureSnacks(box, true); }); }
    }

    function watchOverlays() {
        new MutationObserver(onMutations).observe(document.body, {
            childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class'], attributeOldValue: true
        });
    }

    function start() {
        watchOverlays();
        [].forEach.call(document.querySelectorAll('[data-fluid-zahl]'), watchBadge);
        [].forEach.call(document.querySelectorAll('#mud-snackbar-container'), function (box) { measureSnacks(box, false); });
        window.addEventListener('resize', measureAllSnacks);
    }

    if (document.body) { start(); } else { document.addEventListener('DOMContentLoaded', start); }

    var DROP_LEVEL = {
        mittel: { k: 170, c: 22, stagger: 38, stretch: 3200, maxS: 0.14 },
        krass: { k: 240, c: 16, stagger: 46, stretch: 1500, maxS: 0.42 }
    };
    var DROP_D = 40;
    var DROP_GAP = 8;
    var DROP_DOWN = 12;
    var DROP_CLOSE = 300;
    var DROP_PAD = 8;
    var DROP_KEYS = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'];
    var dropHosts = new Map();
    var phoneQuery = window.matchMedia ? window.matchMedia('(max-width: 599.98px)') : null;

    function attachDrops(id) {
        var host = document.getElementById(id);
        var known = dropHosts.get(id);
        if (known && known.host === host) { return; }
        if (known) { detachDrops(id); }
        if (!host) { return; }
        var st = {
            host: host,
            trig: host.querySelector('.noose-tropfen-knopf'),
            list: host.querySelector('.noose-tropfen-liste'),
            goo: host.querySelector('.noose-tropfen-goo'),
            anchor: host.querySelector('.noose-tropfen-anker'),
            field: host.querySelector('.noose-tropfen-feld'),
            drops: [], open: false, hovered: false, running: false, last: 0, timer: 0,
            mode: 'links', gl: 0, gt: 0, off: [], dead: false, titleBottom: null,
            up: host.getAttribute('data-tropfen-richtung') === 'oben',
            fixed: DROP_LEVEL[host.getAttribute('data-tropfen-stufe')] ? host.getAttribute('data-tropfen-stufe') : null
        };
        if (!st.trig || !st.list || !st.goo) { return; }
        dropHosts.set(id, st);
        listen(st, host, 'pointerenter', function (e) {
            if (e.pointerType !== 'mouse') { return; }
            window.clearTimeout(st.timer);
            if (!st.open) { st.hovered = true; openDrops(st); }
        });
        listen(st, host, 'pointerleave', function (e) { if (e.pointerType === 'mouse') { armClose(st); } });
        listen(st, st.trig, 'click', function () {
            if (!st.open) { openDrops(st); } else if (st.hovered) { st.hovered = false; } else { closeDrops(st, false); }
        });
        listen(st, st.list, 'click', function (e) {
            var entry = entryOf(st, e.target);
            if (entry && !entry.querySelector('.mud-menu')) { window.setTimeout(function () { closeDrops(st, false); }, 0); }
        });
        listen(st, document, 'pointerdown', function (e) {
            var away = !host.contains(e.target) || e.target === st.field;
            if (st.open && away && !(e.target.closest && e.target.closest('.noose-tropfen-menue'))) { closeDrops(st, false); }
        }, true);
        listen(st, host, 'keydown', function (e) { dropKey(st, e); });
        listen(st, host, 'focusout', function (e) {
            var to = e.relatedTarget;
            if (st.open && to && !host.contains(to) && !(to.closest && to.closest('.noose-tropfen-menue'))) { closeDrops(st, false); }
        });
        st.width = window.innerWidth;
        listen(st, window, 'resize', function () {
            if (window.innerWidth !== st.width) { st.width = window.innerWidth; closeDrops(st, false); }
        });
        st.observer = new MutationObserver(function () { syncDrops(st); });
        st.observer.observe(st.list, { childList: true, subtree: true });
        syncDrops(st);
        host.setAttribute('data-tropfen-bereit', '');
    }

    function detachDrops(id) {
        var st = dropHosts.get(id);
        if (!st) { return; }
        dropHosts.delete(id);
        st.dead = true;
        window.clearTimeout(st.timer);
        if (st.observer) { st.observer.disconnect(); }
        st.off.forEach(function (f) { f(); });
        st.off = [];
    }

    // fixed level wins
    function dropCfg(st) {
        return DROP_LEVEL[st.fixed || level()];
    }

    function listen(st, target, type, fn, capture) {
        target.addEventListener(type, fn, !!capture);
        st.off.push(function () { target.removeEventListener(type, fn, !!capture); });
    }

    function entryOf(st, node) {
        while (node && node.parentElement !== st.list) { node = node.parentElement; }
        return node || null;
    }

    function dropButtons(st) {
        return [].slice.call(st.list.querySelectorAll('button, a[href]'));
    }

    function syncDrops(st) {
        if (st.dead) { return; }
        var entries = [].slice.call(st.list.children);
        var next = entries.map(function (el) {
            var d = st.drops.filter(function (x) { return x.el === el; })[0];
            if (!d) {
                var blob = document.createElement('span');
                blob.className = 'noose-tropfen-blase';
                st.goo.appendChild(blob);
                d = { el: el, blob: blob, x: 0, y: 0, vx: 0, vy: 0, tx: 0, ty: 0, start: 0 };
            }
            return d;
        });
        st.drops.forEach(function (d) { if (next.indexOf(d) < 0) { d.blob.remove(); } });
        st.drops = next;
        dropButtons(st).forEach(function (b) {
            if (st.open) { b.removeAttribute('tabindex'); } else { b.tabIndex = -1; }
        });
        if (st.open) {
            layoutDrops(st);
            runDrops(st);
        } else {
            sizeGoo(st, []);
            st.drops.forEach(function (d) { drawDrop(st, d, 0, 0); });
        }
    }

    function headOf(st) {
        return st.host.closest('.noose-aktenkopf, .noose-kopf-umbruch') || st.host.parentElement;
    }

    function freeLeft(st, hr) {
        var head = headOf(st);
        var edge = Math.max(0, head ? head.getBoundingClientRect().left : 0);
        var cy = hr.top + hr.height / 2;
        var top = cy - DROP_D / 2 - 4;
        var bottom = cy + DROP_D / 2 + 4;
        var take = function (r) {
            if (r.width < 1 || r.height < 1 || r.left >= hr.left - 1) { return; }
            if (r.bottom > top && r.top < bottom) { edge = Math.max(edge, r.right); }
        };
        if (head) {
            var walker = document.createTreeWalker(head, NodeFilter.SHOW_TEXT);
            var range = document.createRange();
            for (var n = walker.nextNode(); n; n = walker.nextNode()) {
                if (!n.data.trim() || st.host.contains(n)) { continue; }
                range.selectNodeContents(n);
                [].forEach.call(range.getClientRects(), take);
            }
            [].forEach.call(head.querySelectorAll('button, a, img, svg, input, .mud-chip'), function (el) {
                if (!st.host.contains(el)) { take(el.getBoundingClientRect()); }
            });
        }
        return hr.left - edge - DROP_GAP;
    }

    function rowTop(st, hr) {
        var head = headOf(st);
        var title = head ? head.querySelector('.noose-aktenkopf-titel h1, .mud-typography-h4') : null;
        var y = DROP_D + DROP_GAP * 2 + 6;
        st.titleBottom = null;
        if (title) {
            var range = document.createRange();
            range.selectNodeContents(title);
            var tr = range.getBoundingClientRect();
            y = Math.max(y, tr.bottom + DROP_GAP / 2 + DROP_D / 2 - (hr.top + hr.height / 2));
            st.titleBottom = tr.bottom - hr.top;
        }
        return y;
    }

    function layoutDrops(st) {
        var n = st.drops.length;
        var hr = st.host.getBoundingClientRect();
        var step = DROP_D + DROP_GAP;
        var targets = [];
        var i;
        st.host.classList.remove('noose-tropfen-rechts');
        if (st.up) {
            st.mode = 'oben';
            var lead = Math.max(0, (hr.height - DROP_D) / 2);
            var bar = document.querySelector('.mud-appbar');
            var space = hr.top - (bar ? bar.getBoundingClientRect().bottom : 0) - DROP_GAP - 4;
            var rise = Math.max(DROP_D + 4, Math.min(step, space / Math.max(n, 1)));
            for (i = 0; i < n; i++) { targets.push({ x: 0, y: -((i + 1) * rise + 4 + lead) }); }
            st.host.style.setProperty('--noose-tropfen-text-max', Math.max(40, Math.floor(hr.left + hr.width / 2 - DROP_D / 2 - DROP_GAP - 14)) + 'px');
        } else if (phoneQuery && phoneQuery.matches) {
            st.mode = 'unten';
            var below = window.innerHeight - hr.bottom - DROP_GAP;
            var above = hr.top - DROP_GAP;
            var want = n * (DROP_D + DROP_DOWN);
            var up = below < want && above > below;
            var room = up ? above : below;
            var down = Math.max(DROP_D + 4, Math.min(DROP_D + DROP_DOWN, room / Math.max(n, 1)));
            for (i = 0; i < n; i++) { targets.push({ x: 0, y: (up ? -1 : 1) * ((i + 1) * down + 4) }); }
            var vw = document.documentElement.clientWidth;
            var left = hr.left - DROP_GAP;
            var right = vw - hr.right - DROP_GAP;
            if (right > left) { st.host.classList.add('noose-tropfen-rechts'); }
            st.host.style.setProperty('--noose-tropfen-text-max', Math.max(40, Math.floor(Math.max(left, right) - 4)) + 'px');
        } else if (n * step + 4 <= freeLeft(st, hr)) {
            st.mode = 'links';
            for (i = 0; i < n; i++) { targets.push({ x: -(i + 1) * step - 4, y: 0 }); }
        } else {
            st.mode = 'reihe';
            var head = headOf(st);
            var minLeft = Math.max(DROP_GAP, head ? head.getBoundingClientRect().left : 0);
            var perRow = Math.max(1, Math.floor((hr.left + hr.width / 2 - DROP_D / 2 - minLeft) / step) + 1);
            var y0 = rowTop(st, hr);
            for (i = 0; i < n; i++) { targets.push({ x: -(i % perRow) * step, y: y0 + Math.floor(i / perRow) * step }); }
        }
        st.drops.forEach(function (d, j) { d.tx = targets[j].x; d.ty = targets[j].y; });
        st.list.setAttribute('aria-orientation', st.mode === 'links' ? 'horizontal' : 'vertical');
        sizeGoo(st, targets);
    }

    function sizeGoo(st, targets) {
        var w = st.host.offsetWidth || 40;
        var h = st.host.offsetHeight || 40;
        var l = 0, t = 0, r = w, b = h;
        var f = { l: Infinity, t: Infinity, r: -Infinity, b: -Infinity };
        targets.forEach(function (p) {
            var pl = w / 2 + p.x - DROP_D / 2 - DROP_PAD;
            var pt = h / 2 + p.y - DROP_D / 2 - DROP_PAD;
            var pr = pl + DROP_D + DROP_PAD * 2;
            var pb = pt + DROP_D + DROP_PAD * 2;
            l = Math.min(l, pl);
            t = Math.min(t, pt);
            b = Math.max(b, pb);
            f = { l: Math.min(f.l, pl), t: Math.min(f.t, pt), r: Math.max(f.r, pr), b: Math.max(f.b, pb) };
        });
        // never over title
        if (st.mode === 'reihe' && st.titleBottom !== null) { f.t = Math.max(f.t, st.titleBottom); }
        placeField(st, targets.length ? f : null);
        st.gl = l;
        st.gt = t;
        var s = st.goo.style;
        s.left = l + 'px';
        s.top = t + 'px';
        s.width = (r - l) + 'px';
        s.height = (b - t) + 'px';
        if (st.anchor) { st.anchor.style.transform = 'translate(' + (w / 2 - DROP_D / 2 - l) + 'px,' + (h / 2 - DROP_D / 2 - t) + 'px)'; }
    }

    // slots count inside
    function placeField(st, f) {
        if (!st.field) { return; }
        var s = st.field.style;
        s.left = (f ? f.l : 0) + 'px';
        s.top = (f ? f.t : 0) + 'px';
        s.width = (f ? f.r - f.l : 0) + 'px';
        s.height = (f ? f.b - f.t : 0) + 'px';
    }

    function drawDrop(st, d, s, a) {
        var w = st.host.offsetWidth || 40;
        var h = st.host.offsetHeight || 40;
        var bx = w / 2 + d.x - DROP_D / 2 - st.gl;
        var by = h / 2 + d.y - DROP_D / 2 - st.gt;
        d.blob.style.transform = 'translate(' + bx + 'px,' + by + 'px) rotate(' + a + 'rad) scale(' + (1 + s) + ',' + (1 - s * 0.55) + ') rotate(' + (-a) + 'rad)';
        d.el.style.transform = 'translate(' + d.x + 'px,' + d.y + 'px)';
    }

    function stepDrops(st, now) {
        if (st.dead) { st.running = false; return; }
        var total = Math.min((now - st.last) / 1000, 0.1);
        st.last = now;
        var cfg = dropCfg(st);
        var moving = false;
        st.drops.forEach(function (d) {
            if (now < d.start) { drawDrop(st, d, 0, 0); moving = true; return; }
            for (var t = 0; t < total; t += 1 / 240) {
                var dt = Math.min(1 / 240, total - t);
                d.vx += (cfg.k * (d.tx - d.x) - cfg.c * d.vx) * dt;
                d.vy += (cfg.k * (d.ty - d.y) - cfg.c * d.vy) * dt;
                d.x += d.vx * dt;
                d.y += d.vy * dt;
            }
            var v = Math.hypot(d.vx, d.vy);
            var rest = Math.hypot(d.tx - d.x, d.ty - d.y);
            if (v > 4 || rest > 0.4) { moving = true; } else { d.x = d.tx; d.y = d.ty; d.vx = 0; d.vy = 0; }
            drawDrop(st, d, Math.min(v / cfg.stretch, cfg.maxS), Math.atan2(d.vy, d.vx));
            d.el.toggleAttribute('data-tropfen-da', st.open && rest < 8);
        });
        if (moving) {
            requestAnimationFrame(function (n) { stepDrops(st, n); });
            return;
        }
        st.running = false;
        st.host.classList.remove('noose-tropfen-fliesst');
        if (!st.open) { sizeGoo(st, []); st.drops.forEach(function (d) { drawDrop(st, d, 0, 0); }); }
    }

    function runDrops(st) {
        st.host.classList.add('noose-tropfen-fliesst');
        if (st.running) { return; }
        st.running = true;
        st.last = performance.now();
        requestAnimationFrame(function (n) { stepDrops(st, n); });
    }

    function openDrops(st) {
        window.clearTimeout(st.timer);
        if (st.open || st.dead || !st.drops.length) { return; }
        st.open = true;
        st.host.classList.add('noose-tropfen-offen');
        st.trig.setAttribute('aria-expanded', 'true');
        st.list.removeAttribute('inert');
        st.list.removeAttribute('aria-hidden');
        dropButtons(st).forEach(function (b) { b.removeAttribute('tabindex'); });
        layoutDrops(st);
        var cfg = dropCfg(st);
        var now = performance.now();
        st.drops.forEach(function (d, i) { d.start = now + i * cfg.stagger; });
        runDrops(st);
    }

    function closeDrops(st, focusTrigger) {
        window.clearTimeout(st.timer);
        st.hovered = false;
        if (!st.open || st.dead) { return; }
        var inside = st.list.contains(document.activeElement);
        st.open = false;
        st.host.classList.remove('noose-tropfen-offen');
        st.trig.setAttribute('aria-expanded', 'false');
        dropButtons(st).forEach(function (b) { b.tabIndex = -1; });
        st.list.setAttribute('inert', '');
        st.list.setAttribute('aria-hidden', 'true');
        if (inside || focusTrigger) { st.trig.focus(); }
        var cfg = dropCfg(st);
        var now = performance.now();
        var n = st.drops.length;
        st.drops.forEach(function (d, i) {
            d.tx = 0;
            d.ty = 0;
            d.start = now + (n - 1 - i) * cfg.stagger * 0.5;
            d.el.removeAttribute('data-tropfen-da');
        });
        runDrops(st);
    }

    function armClose(st) {
        window.clearTimeout(st.timer);
        var tick = function () {
            if (document.querySelector('.mud-popover-open.noose-tropfen-menue')) { st.timer = window.setTimeout(tick, DROP_CLOSE); return; }
            closeDrops(st, false);
        };
        st.timer = window.setTimeout(tick, DROP_CLOSE);
    }

    function dropKey(st, e) {
        if (e.key === 'Escape') {
            if (st.open) { closeDrops(st, true); }
            return;
        }
        if (!st.open || DROP_KEYS.indexOf(e.key) < 0) { return; }
        var items = st.drops.map(function (d) { return d.el.querySelector('button:not(:disabled), a[href]'); }).filter(Boolean);
        if (!items.length) { return; }
        e.preventDefault();
        var ahead = st.mode === 'unten'
            ? e.key === 'ArrowDown' || e.key === 'ArrowRight'
            : st.mode === 'oben'
                ? e.key === 'ArrowUp' || e.key === 'ArrowLeft'
                : e.key === 'ArrowLeft' || e.key === 'ArrowDown';
        var i = items.indexOf(document.activeElement);
        items[i < 0 ? 0 : (i + (ahead ? 1 : items.length - 1)) % items.length].focus();
    }

    var WAIT_MAX = 250;
    var REPEAT_GAP = 3000;
    var LIST_TYPES = ['personen', 'fraktionen', 'vorgaenge', 'operationen', 'personengruppen', 'parteien', 'drogenrouten', 'taskforces'];
    var INTENT_MAX = 1000;
    var vt = null;
    var lastBegin = null;
    var intent = null;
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
        var hint = { from: currentPath, to: to, row: row && LIST_TYPES.indexOf(currentPath) >= 0 ? row : null, t: performance.now() };
        intent = hint;
        // page handlers first
        window.setTimeout(function () {
            if (intent !== hint || e.defaultPrevented) { return; }
            intent = null;
            // native load
            if (a) { return; }
            if (hint.from === currentPath) { safeBegin(hint.from, hint.to, hint.row); }
        }, 0);
    }, true);

    function takeRow(path) {
        var hint = intent;
        intent = null;
        if (!hint || hint.to !== path || performance.now() - hint.t > INTENT_MAX) { return null; }
        return hint.row && hint.row.isConnected ? hint.row : null;
    }

    var pushState = history.pushState;
    var replaceState = history.replaceState;

    history.pushState = function () {
        var from = currentPath;
        var result = pushState.apply(this, arguments);
        currentPath = norm(location.pathname);
        var row = takeRow(currentPath);
        if (currentPath !== from) { safeBegin(from, currentPath, row); }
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
        attachDrops: attachDrops,
        detachDrops: detachDrops,
        bumpBadge: bumpBadge,
        get transitioning() { return vt !== null; }
    };
})();
