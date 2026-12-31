(function () {
    'use strict';

    var KEY = 'noose-fluid';
    var root = document.documentElement;

    function setLevel(next) {
        var value = next === 'mittel' || next === 'aus' ? next : 'krass';
        root.setAttribute('data-fluid', value);
        try { localStorage.setItem(KEY, value); } catch (e) { /* ignore */ }
    }

    function still() {
        return root.getAttribute('data-fluid') === 'aus';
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
    var popoverSelector = '.mud-popover:not(.noose-nachbild):not([class*="mud-tooltip"])';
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
    }, true);

    // fade plays once
    function settleFade(e) {
        if (e.animationName === 'noose-einblenden') { e.target.classList.remove('noose-einblenden'); }
    }
    document.addEventListener('animationend', settleFade, true);
    document.addEventListener('animationcancel', settleFade, true);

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
        if (!g || still()) { return; }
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
    var bumps = new WeakMap();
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
        if (before === text || !text.trim() || still()) { return; }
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
            { duration: 300, easing: badgeSpring.easing }
        ));
    }

    var SNACK_OUT = 160;
    var SNACK_FLOW = 220;
    var BELL_SWING = 18;
    var BELL_TIME = 500;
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
        if (still()) { return; }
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
            if (!flow || !old || !s.animate || still()) { return; }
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
        if (still()) { return; }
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

    function markDirty(node) {
        var el = node.nodeType === 1 ? node : node.parentElement;
        var host = el && el.closest('.mud-popover');
        var info = host && tracked.get(host);
        if (info) { info.dirty = true; }
    }

    function onMutations(records) {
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

    window.nooseFluid = {
        setLevel: setLevel
    };
})();
