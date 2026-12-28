// the controls of the design that need no circuit: menus, number fields and sliders
(function () {
    'use strict';

    var EDGE = 8;
    var GAP = 6;
    var clamp = function (value, low, high) { return Math.max(low, Math.min(high, value)); };
    var tell = function (element, type) { element.dispatchEvent(new Event(type, { bubbles: true })); };

    /* ---------- menus ---------- */
    var MENU = '.nr details.menu';
    var panelOf = function (menu) { return menu.querySelector(':scope > div'); };
    var headOf = function (menu) { return menu.querySelector(':scope > summary'); };
    var opened = function () { return Array.from(document.querySelectorAll(MENU + '[open]')); };

    // inside the window at every size; it scrolls inside itself only when the window is too low
    function place(menu) {
        var panel = panelOf(menu);
        var at = headOf(menu).getBoundingClientRect();
        var wide = document.documentElement.clientWidth;
        panel.style.maxHeight = innerHeight - 2 * EDGE + 'px';
        var width = panel.offsetWidth;
        var height = panel.offsetHeight;
        var below = innerHeight - EDGE - GAP - at.bottom;
        var above = at.top - GAP - EDGE;
        var wantsDown = menu.classList.contains('runter');
        var down = wantsDown ? height <= below || below >= above : height > above && below > above;
        var top = down ? at.bottom + GAP : at.top - GAP - height;
        panel.style.left = clamp(wantsDown ? at.right - width : at.left, EDGE, Math.max(EDGE, wide - EDGE - width)) + 'px';
        panel.style.top = clamp(top, EDGE, Math.max(EDGE, innerHeight - EDGE - height)) + 'px';
    }

    // late content changes its size
    var grown = new ResizeObserver(function () { opened().forEach(place); });

    function closeMenus(but) {
        opened().forEach(function (menu) { if (menu !== but) { menu.open = false; } });
    }

    document.addEventListener('toggle', function (event) {
        var menu = event.target;
        if (!(menu instanceof Element) || !menu.matches(MENU)) { return; }
        var panel = panelOf(menu);
        if (!menu.open) {
            grown.unobserve(panel);
            if (panel.matches(':popover-open')) { panel.hidePopover(); }
            return;
        }
        closeMenus(menu);
        if (!panel.matches(':popover-open')) { panel.showPopover(); }
        place(menu);
        grown.observe(panel);
        var wish = menu.getAttribute('data-wunsch');
        if (wish) {
            menu.removeAttribute('data-wunsch');
            step(menu, null, wish);
        }
    }, true);

    // the panel stands in the window, the page moves below it
    window.addEventListener('scroll', function (event) {
        opened().forEach(function (menu) {
            if (event.target instanceof Element && panelOf(menu).contains(event.target)) { return; }
            var at = headOf(menu).getBoundingClientRect();
            if (at.bottom < 0 || at.top > innerHeight) { menu.open = false; } else { place(menu); }
        });
    }, { capture: true, passive: true });
    window.addEventListener('resize', function () { opened().forEach(place); });

    document.addEventListener('click', function (event) {
        var target = event.target;
        if (!(target instanceof Element)) { return; }
        var menu = target.closest(MENU);
        var chosen = target.closest('.menu > div :is(a, button)');
        // before the menu closes: a dialog remembers this and returns here
        if (menu && menu.open && chosen && !chosen.hasAttribute('data-bleibt') && (chosen.tagName === 'BUTTON' || chosen.target === '_blank')) {
            headOf(menu).focus();
        }
        // a list one takes entries out of stays open
        closeMenus(chosen && !chosen.hasAttribute('data-bleibt') ? null : menu);
    });

    // from one entry to the next, round at the ends
    function step(menu, from, key) {
        var entries = Array.from(panelOf(menu).querySelectorAll('a, button:not(:disabled)')).filter(function (e) { return e.getClientRects().length > 0; });
        if (!entries.length) { return; }
        var at = entries.indexOf(from);
        var to = { ArrowDown: at + 1, ArrowUp: at < 0 ? entries.length - 1 : at - 1, Home: 0, End: entries.length - 1 }[key];
        entries[(to + entries.length) % entries.length].focus();
    }

    window.addEventListener('keydown', function (event) {
        var target = event.target;
        if (event.key === 'Escape') {
            var open = opened();
            if (!open.length) { return; }
            // the sheet or list around it stays
            event.preventDefault();
            event.stopPropagation();
            open.forEach(function (menu) {
                menu.open = false;
                headOf(menu).focus();
            });
            return;
        }
        if (!(target instanceof Element) || !['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) { return; }
        var menu = target.closest(MENU);
        if (!menu || target.matches('input, select, textarea')) { return; }
        if (menu.open) {
            event.preventDefault();
            event.stopPropagation();
            step(menu, target, event.key);
        } else if (target === headOf(menu) && event.key.indexOf('Arrow') === 0) {
            event.preventDefault();
            event.stopPropagation();
            menu.setAttribute('data-wunsch', event.key);
            menu.open = true;
        }
    }, true);

    /* ---------- number fields ---------- */
    // the own field, and MudBlazor's on pages not rebuilt yet
    var NUMBER = '.nr .zahl, .mud-input-number-control';
    var before = new WeakMap();

    // same reading as NumberText
    function parse(text) {
        text = text.replace(/[\s\u00a0\u202f']/g, '').replace('\u2212', '-');
        if (text.includes(',') || /^[+-]?\d{1,3}(\.\d{3})+$/.test(text)) { text = text.replace(/\./g, '').replace(',', '.'); }
        return /^[+-]?(\d+\.?\d*|\.\d+)$/.test(text) ? Number(text) : NaN;
    }
    function limit(input, name, none) {
        var value = parseFloat(input.getAttribute(name));
        return isNaN(value) ? none : value;
    }
    function write(input, value) {
        var places = limit(input, 'data-stellen', 0);
        value = clamp(value, limit(input, 'aria-valuemin', -Infinity), limit(input, 'aria-valuemax', Infinity));
        return String(Number(value.toFixed(places))).replace('.', ',');
    }

    // leaving it: back to the last number, into its limits
    function settle(input) {
        var empty = input.value.trim() === '';
        if (empty && input.hasAttribute('data-leer')) { return; }
        var value = empty ? NaN : parse(input.value);
        var text = isNaN(value) ? before.get(input) || '' : write(input, value);
        if (text !== input.value) { input.value = text; }
        before.set(input, text);
    }
    var ownInput = function (element) { return element instanceof Element && element.matches('.nr .zahl > input') ? element : null; };
    document.addEventListener('focusin', function (event) {
        var input = ownInput(event.target);
        if (input) { before.set(input, input.value); }
    });
    // before the circuit reads it
    window.addEventListener('change', function (event) {
        var input = ownInput(event.target);
        if (input) { settle(input); }
    }, true);

    // one step; false when it cannot move
    function nudge(field, by) {
        var input = field.querySelector('input');
        if (!input || input.disabled || input.readOnly) { return false; }
        if (field.matches('.mud-input-number-control')) {
            var spin = field.querySelectorAll('.mud-input-numeric-spin button')[by > 0 ? 0 : 1];
            for (var i = Math.abs(by); spin && i > 0; i--) { spin.click(); }
            return !!spin;
        }
        var now = parse(input.value);
        var text = write(input, (isNaN(now) ? 0 : now) + by * limit(input, 'data-schritt', 1));
        if (text === input.value) { return false; }
        input.value = text;
        tell(input, 'input');
        return true;
    }
    // several steps are one change
    var pending = 0;
    function soon(field) {
        clearTimeout(pending);
        pending = setTimeout(function () { finish(field); }, 250);
    }
    function finish(field) {
        clearTimeout(pending);
        if (field.matches('.zahl')) { tell(field.querySelector('input'), 'change'); }
    }

    var hold = null;
    function release() {
        if (!hold) { return; }
        clearTimeout(hold.timer);
        if (hold.moved) { finish(hold.field); }
        hold = null;
    }
    var spinner = function (target) { return target instanceof Element ? target.closest('.nr .zahl > button, .mud-input-numeric-spin button') : null; };
    document.addEventListener('pointerdown', function (event) {
        var button = spinner(event.target);
        if (!button || button.disabled || event.button !== 0) { return; }
        var field = button.closest(NUMBER);
        // the keyboard of a phone stays shut
        event.preventDefault();
        if (event.pointerType === 'mouse') { field.querySelector('input').focus(); }
        release();
        var by = button.matches('[data-um="-1"], .mud-input-numeric-spin button:last-child') ? -1 : 1;
        hold = { field: field, moved: false, timer: 0 };
        (function again(wait) {
            hold.moved = nudge(field, by) || hold.moved;
            hold.timer = setTimeout(function () { again(70); }, wait);
        })(420);
    });
    ['pointerup', 'pointercancel', 'blur'].forEach(function (type) { window.addEventListener(type, release); });
    // pressed already; without a pointer the click counts
    window.addEventListener('click', function (event) {
        var button = spinner(event.target);
        if (!button || !event.isTrusted) { return; }
        if (event.detail > 0) {
            event.preventDefault();
            event.stopPropagation();
        } else if (button.matches('.zahl > button')) {
            var field = button.closest('.zahl');
            if (nudge(field, Number(button.getAttribute('data-um')))) { finish(field); }
        }
    }, true);
    document.addEventListener('contextmenu', function (event) { if (spinner(event.target)) { event.preventDefault(); } });

    document.addEventListener('keydown', function (event) {
        var input = ownInput(event.target);
        var by = { ArrowUp: 1, ArrowDown: -1, PageUp: 10, PageDown: -10 }[event.key];
        if (!input || !by || event.altKey || event.ctrlKey || event.metaKey) { return; }
        event.preventDefault();
        if (nudge(input.parentElement, by)) { soon(input.parentElement); }
    });

    /* ---------- wheel ---------- */
    // only with the focus, and then never the page as well
    var turned = 0;
    document.addEventListener('wheel', function (event) {
        var active = document.activeElement;
        if (!active || active === document.body || !(event.target instanceof Element) || event.ctrlKey) { return; }
        var field = event.target.closest(NUMBER);
        var slider = event.target === active && active.matches('.nr input.regler') ? active : null;
        if (!slider && !(field && field.contains(active) && active.matches('input'))) { return; }
        event.preventDefault();
        turned += (event.deltaY || event.deltaX) * (event.deltaMode === 1 ? 33 : 1);
        if (Math.abs(turned) < 50) { return; }
        // a quick turn arrives as one event
        var by = -Math.sign(turned) * Math.max(1, Math.round(Math.abs(turned) / 100));
        turned = 0;
        if (slider) { move(slider, Number(slider.value) + by); soonDone(slider); } else if (nudge(field, by)) { soon(field); }
    }, { passive: false });

    /* ---------- sliders ---------- */
    // half the grip, so it ends inside the line
    var RIM = 14;
    var value = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
    var drag = null;
    var span = function (slider) { return { low: Number(slider.min || 0), high: Number(slider.max || 100) }; };

    function show(slider, at) { slider.style.setProperty('--ort', at.toFixed(4)); }
    function look(slider) {
        var ends = span(slider);
        show(slider, ends.high > ends.low ? (value.get.call(slider) - ends.low) / (ends.high - ends.low) : 0);
    }
    // whoever sets the value moves the grip too
    function adopt(slider) {
        Object.defineProperty(slider, 'value', {
            configurable: true,
            get: function () { return value.get.call(this); },
            set: function (next) {
                value.set.call(this, next);
                if (!drag || drag.slider !== this) { look(this); }
            },
        });
        slider.setAttribute('data-fein', '');
        look(slider);
    }
    // whole steps for the page, the grip in between
    function move(slider, to) {
        var ends = span(slider);
        var next = String(clamp(Math.round(to), ends.low, ends.high));
        if (next === slider.value) { return; }
        slider.value = next;
        tell(slider, 'input');
    }
    var done = 0;
    function soonDone(slider) {
        clearTimeout(done);
        done = setTimeout(function () { tell(slider, 'change'); }, 250);
    }
    function follow(event) {
        var box = drag.slider.getBoundingClientRect();
        var ends = span(drag.slider);
        drag.at = clamp((event.clientX - box.left - RIM) / Math.max(1, box.width - 2 * RIM), 0, 1);
        show(drag.slider, drag.at);
        move(drag.slider, ends.low + drag.at * (ends.high - ends.low));
    }
    // it glides onto its step
    function rest(slider, from) {
        var ends = span(slider);
        var to = ends.high > ends.low ? (slider.value - ends.low) / (ends.high - ends.low) : 0;
        if (slider.closest('.calm') || matchMedia('(prefers-reduced-motion: reduce)').matches) { return show(slider, to); }
        var begin = performance.now();
        (function glide(now) {
            if (drag && drag.slider === slider) { return; }
            var t = clamp((now - begin) / 220, 0, 1);
            show(slider, from + (to - from) * (1 - Math.pow(1 - t, 3)));
            if (t < 1) { requestAnimationFrame(glide); }
        })(begin);
    }
    document.addEventListener('pointerdown', function (event) {
        var slider = event.target instanceof Element ? event.target.closest('.nr input.regler') : null;
        if (!slider || slider.disabled || event.button !== 0) { return; }
        if (!slider.hasAttribute('data-fein')) { adopt(slider); }
        drag = { slider: slider, at: 0, from: slider.value };
        slider.setPointerCapture(event.pointerId);
        slider.setAttribute('data-zieht', '');
        slider.focus({ preventScroll: true, focusVisible: false });
        follow(event);
    });
    // the browser's own dragging jumps from step to step
    ['mousedown', 'touchstart'].forEach(function (type) {
        document.addEventListener(type, function (event) {
            if (event.target instanceof Element && event.target.matches('.nr input.regler') && event.cancelable) { event.preventDefault(); }
        }, { passive: false });
    });
    document.addEventListener('pointermove', function (event) { if (drag) { follow(event); } });
    ['pointerup', 'pointercancel'].forEach(function (type) {
        document.addEventListener(type, function () {
            if (!drag) { return; }
            var ended = drag;
            drag = null;
            ended.slider.removeAttribute('data-zieht');
            rest(ended.slider, ended.at);
            if (ended.slider.value !== ended.from) { tell(ended.slider, 'change'); }
        });
    });
    // keys move the browser's own value
    document.addEventListener('input', function (event) {
        var slider = event.target;
        if (!(slider instanceof Element) || !slider.matches('.nr input.regler')) { return; }
        if (!drag) { look(slider); }
        // what the page shows of it, without a round trip
        var name = slider.getAttribute('data-als');
        if (name) { (slider.closest('form') || slider.parentElement).style.setProperty(name, slider.value); }
        var said = slider.id && document.querySelector('output[for="' + slider.id + '"]');
        // the circuit's own text node stays
        if (said && said.firstChild) { said.firstChild.data = slider.value; }
    }, true);

    /* ---------- numbers to jump by ---------- */
    var spots = function (list) { return Array.from(list.querySelectorAll('[data-sprung]')); };
    var goal = function (button) { return document.getElementById(button.getAttribute('data-sprung')); };
    function current(list, chosen) {
        spots(list).forEach(function (button) {
            if (button === chosen) { button.setAttribute('aria-current', 'true'); } else { button.removeAttribute('aria-current'); }
        });
    }
    document.addEventListener('click', function (event) {
        var button = event.target instanceof Element && event.target.closest('[data-sprung]');
        var at = button && goal(button);
        if (!at) { return; }
        var list = button.closest('.spruenge');
        at.style.scrollMarginTop = list.offsetHeight + 12 + 'px';
        at.scrollIntoView({ block: 'start', behavior: 'instant' });
        // the keyboard goes on from there
        if (event.detail === 0) { at.focus({ preventScroll: true }); }
        current(list, button);
    });
    document.addEventListener('keydown', function (event) {
        var way = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
        var button = event.target instanceof Element && event.target.closest('[data-sprung]');
        if (!way || !button) { return; }
        var next = spots(button.closest('.spruenge'))[spots(button.closest('.spruenge')).indexOf(button) + way];
        if (!next) { return; }
        event.preventDefault();
        next.focus();
        next.dispatchEvent(new MouseEvent('click', { bubbles: true, detail: 1 }));
    });
    // the number being read
    var reading = 0;
    document.addEventListener('scroll', function () {
        reading = reading || requestAnimationFrame(function () {
            reading = 0;
            document.querySelectorAll('.nr .spruenge').forEach(function (list) {
                var line = list.getBoundingClientRect().bottom + 24;
                var passed = spots(list).filter(function (button) { var at = goal(button); return at && at.getBoundingClientRect().top <= line; });
                current(list, passed[passed.length - 1]);
            });
        });
    }, { capture: true, passive: true });

    var queued = false;
    new MutationObserver(function () {
        if (queued) { return; }
        queued = true;
        requestAnimationFrame(function () {
            queued = false;
            document.querySelectorAll('.nr input.regler:not([data-fein])').forEach(adopt);
        });
    }).observe(document.body, { childList: true, subtree: true });
    document.querySelectorAll('.nr input.regler').forEach(adopt);
})();
