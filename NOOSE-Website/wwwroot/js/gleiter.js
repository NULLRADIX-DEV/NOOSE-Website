(function () {
    'use strict';

    var SELECTORS = {
        'rail': '.record-rail-aktiv',
        'nav': '.mud-nav-link.active',
        'klassik-rail': '.noose-nav-rail-active'
    };
    var FALLBACK_MS = 1000;
    var registry = new Map();

    function offsetIn(container, rect, box) {
        return {
            x: rect.left - box.left - container.clientLeft + container.scrollLeft,
            y: rect.top - box.top - container.clientTop + container.scrollTop,
            w: rect.width,
            h: rect.height
        };
    }

    function same(a, b) {
        return Math.abs(a.x - b.x) < 0.5 && Math.abs(a.y - b.y) < 0.5
            && Math.abs(a.w - b.w) < 0.5 && Math.abs(a.h - b.h) < 0.5;
    }

    function release(id) {
        var state = registry.get(id);
        if (!state) { return; }
        registry.delete(id);
        state.mutations.disconnect();
        state.resizes.disconnect();
        state.pill.removeEventListener('transitionend', state.onEnd);
        window.clearTimeout(state.timer);
        state.cancelStart();
        state.container.classList.remove('gleitet', 'gleiter-ende');
    }

    function attach(containerId, kind) {
        var selector = SELECTORS[kind];
        var container = document.getElementById(containerId);
        if (!selector || !container) { return false; }
        var existing = registry.get(containerId);
        if (existing && existing.container === container && existing.kind === kind) { return true; }
        release(containerId);

        var pill = container.querySelector(':scope > .noose-gleiter');
        if (!pill) { return false; }
        pill.setAttribute('data-art', kind);

        var state = {
            container: container, kind: kind, pill: pill,
            last: null, gliding: false, timer: 0, frame: 0, mutations: null, resizes: null, onEnd: null, end: '',
            cancelStart: function () { window.cancelAnimationFrame(state.frame); state.frame = 0; }
        };

        function find() { return container.querySelector(selector); }

        function measure(element) {
            var rect = element.getBoundingClientRect();
            if (rect.width === 0 || rect.height === 0) { return null; }
            return offsetIn(container, rect, container.getBoundingClientRect());
        }

        function finish() {
            if (!state.gliding) { return; }
            state.gliding = false;
            window.clearTimeout(state.timer);
            if (state.frame) { state.cancelStart(); pill.style.transition = ''; pill.style.transform = state.end; }
            container.classList.remove('gleitet');
            container.classList.add('gleiter-ende');
            requestAnimationFrame(function () {
                requestAnimationFrame(function () { container.classList.remove('gleiter-ende'); });
            });
            var current = find();
            var position = current ? measure(current) : null;
            if (current && position) { state.last = { el: current, pos: position }; }
        }

        function glide(from, to) {
            window.clearTimeout(state.timer);
            state.cancelStart();
            state.gliding = true;
            container.classList.remove('gleiter-ende');
            container.classList.add('gleitet');
            pill.style.transition = 'none';
            pill.style.width = to.w + 'px';
            pill.style.height = to.h + 'px';
            pill.style.transform = 'translate(' + from.x + 'px, ' + from.y + 'px)';
            state.end = 'translate(' + to.x + 'px, ' + to.y + 'px)';
            state.frame = requestAnimationFrame(function () {
                state.frame = requestAnimationFrame(function () {
                    state.frame = 0;
                    pill.style.transition = '';
                    pill.style.transform = state.end;
                });
            });
            state.timer = window.setTimeout(finish, FALLBACK_MS);
        }

        function sync() {
            if (!container.isConnected) {
                release(containerId);
                return;
            }
            var current = find();
            if (!current) { return; }
            var position = measure(current);
            if (!position) { return; }
            var last = state.last;
            if (last && last.el === current) {
                if (!state.gliding) { state.last = { el: current, pos: position }; }
                return;
            }
            var from = null;
            if (state.gliding) {
                from = offsetIn(container, pill.getBoundingClientRect(), container.getBoundingClientRect());
            } else if (last) {
                from = last.el.isConnected ? measure(last.el) : last.pos;
            }
            state.last = { el: current, pos: position };
            if (from && !same(from, position)) {
                glide(from, position);
            }
        }

        function relevant(records) {
            for (var i = 0; i < records.length; i++) {
                var target = records[i].target;
                if (target !== container && target !== pill) { return true; }
                if (records[i].type === 'childList') { return true; }
            }
            return false;
        }

        state.mutations = new MutationObserver(function (records) {
            if (relevant(records)) { sync(); }
        });
        state.mutations.observe(container, {
            attributes: true,
            attributeFilter: ['class', 'aria-current'],
            childList: true,
            subtree: true
        });

        state.resizes = new ResizeObserver(function () {
            if (!container.isConnected) {
                release(containerId);
                return;
            }
            if (state.gliding) { return; }
            var current = find();
            var position = current ? measure(current) : null;
            if (current && position) { state.last = { el: current, pos: position }; }
        });
        state.resizes.observe(container);

        state.onEnd = function (e) {
            if (e.propertyName === 'transform') { finish(); }
        };
        pill.addEventListener('transitionend', state.onEnd);

        registry.set(containerId, state);
        var first = find();
        var firstPosition = first ? measure(first) : null;
        state.last = first && firstPosition ? { el: first, pos: firstPosition } : null;
        return true;
    }

    // fade plays once
    function settleFade(e) {
        if (e.animationName === 'noose-einblenden') { e.target.classList.remove('noose-einblenden'); }
    }
    document.addEventListener('animationend', settleFade, true);
    document.addEventListener('animationcancel', settleFade, true);

    window.nooseGleiter = { attach: attach };
})();
