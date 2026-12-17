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

    var hadOpen = /(^|\s)mud-popover-open(\s|$)/;

    function onMutations(records) {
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
            [].forEach.call(rec.addedNodes, function (n) {
                if (n.nodeType !== 1 || n.classList.contains('noose-nachbild')) { return; }
                eachMatch(n, '.mud-dialog:not(.noose-nachbild)', function (d) { opened(d, false); });
                eachMatch(n, '.mud-popover-open', function (p) { if (p.matches(popoverSelector)) { opened(p, true); } });
            });
            if (!tracked.size) { return; }
            [].forEach.call(rec.removedNodes, function (n) {
                if (n.nodeType !== 1 || n.classList.contains('noose-nachbild')) { return; }
                eachMatch(n, '.mud-dialog, .mud-popover', function (d) { if (tracked.has(d)) { closed(d); } });
            });
        });
    }

    function watchOverlays() {
        new MutationObserver(onMutations).observe(document.body, {
            childList: true, subtree: true, attributes: true, attributeFilter: ['class'], attributeOldValue: true
        });
    }

    if (document.body) { watchOverlays(); } else { document.addEventListener('DOMContentLoaded', watchOverlays); }

    function noop() { }

    window.nooseFluid = {
        setLevel: setLevel,
        level: level,
        spring: spring,
        pageReady: noop,
        attachDrops: noop,
        detachDrops: noop,
        bumpBadge: noop
    };
})();
