(function () {
    'use strict';

    var EDGE = 8;
    var GAP = 6;
    var clamp = function (value, low, high) { return Math.max(low, Math.min(high, value)); };
    var tell = function (element, type) { element.dispatchEvent(new Event(type, { bubbles: true })); };

    /* ---------- the list of a field ---------- */
    var LIST = '.nr select.feld';
    var CLOCK = '.nr input[data-uhrzeit]';
    var sheet = null;
    var serial = 0;
    var make = function (tag, look, text) {
        var element = document.createElement(tag);
        if (look) { element.className = look; }
        if (text) { element.textContent = text; }
        return element;
    };
    var two = function (number) { return String(number).padStart(2, '0'); };

    function lay() {
        var at = sheet.field.getBoundingClientRect();
        var panel = sheet.panel;
        var below = innerHeight - EDGE - GAP - at.bottom;
        var above = at.top - GAP - EDGE;
        if (sheet.options) {
            panel.style.minWidth = at.width + 'px';
            panel.style.maxWidth = Math.max(at.width, Math.min(480, document.documentElement.clientWidth - 2 * EDGE)) + 'px';
        }
        panel.style.maxHeight = '';
        var wish = Math.min(panel.scrollHeight + 2, sheet.options ? 336 : 480);
        var down = wish <= below || below >= above;
        var height = Math.min(wish, down ? below : above);
        panel.style.maxHeight = height + 'px';
        panel.style.left = clamp(at.left, EDGE, Math.max(EDGE, document.documentElement.clientWidth - EDGE - panel.offsetWidth)) + 'px';
        panel.style.top = (down ? at.bottom + GAP : at.top - GAP - height) + 'px';
    }

    function closeSheet() {
        if (!sheet) { return; }
        var gone = sheet;
        sheet = null;
        gone.panel.remove();
        gone.field.removeAttribute('aria-activedescendant');
        gone.field.setAttribute('aria-expanded', 'false');
    }

    function openSheet(field) {
        closeSheet();
        closeMenus(field.closest(MENU));
        var panel = make('div', 'auswahlliste');
        panel.id = 'auswahl-' + (++serial);
        panel.setAttribute('popover', 'manual');
        // keep focus
        panel.addEventListener('mousedown', function (event) { event.preventDefault(); });
        sheet = { field: field, panel: panel };
        if (field.matches(CLOCK)) { dial(); } else { rows(); }
        // a modal sheet leaves the rest of the page dead
        (field.closest('dialog') || document.body).append(panel);
        panel.showPopover();
        field.setAttribute('aria-expanded', 'true');
        field.setAttribute('aria-controls', panel.id);
        lay();
        if (sheet.options) { point(field.selectedIndex, true); }
    }

    function rows() {
        sheet.panel.setAttribute('role', 'listbox');
        sheet.options = [];
        var group = null;
        Array.from(sheet.field.options).forEach(function (option, i) {
            var over = option.parentElement.tagName === 'OPTGROUP' ? option.parentElement : null;
            if (over && over !== group) { sheet.panel.append(make('div', 'rubrik', over.label)); }
            group = over;
            var row = make('div', '', option.label || option.text);
            row.id = sheet.panel.id + '-' + i;
            row.setAttribute('role', 'option');
            row.setAttribute('aria-selected', String(option.selected));
            if (option.disabled) { row.setAttribute('aria-disabled', 'true'); }
            row.hidden = option.hidden;
            row.addEventListener('pointermove', function () { point(i); });
            row.addEventListener('click', function () { pick(i); });
            sheet.panel.append(row);
            sheet.options.push(row);
        });
    }

    function point(i, middle) {
        var row = sheet.options[i];
        if (!row || row === sheet.here) { return; }
        if (sheet.here) { sheet.here.removeAttribute('data-hier'); }
        sheet.here = row;
        row.setAttribute('data-hier', '');
        sheet.field.setAttribute('aria-activedescendant', row.id);
        if (middle) { sheet.panel.scrollTop = row.offsetTop - (sheet.panel.clientHeight - row.offsetHeight) / 2; }
    }

    function pick(i) {
        var field = sheet.field;
        if (!field.options[i] || field.options[i].disabled) { return; }
        closeSheet();
        if (field.selectedIndex === i) { return; }
        field.selectedIndex = i;
        tell(field, 'input');
        tell(field, 'change');
    }

    function walk(by) {
        var usable = sheet.options.filter(function (row) { return !row.hidden && !row.hasAttribute('aria-disabled'); });
        var at = usable.indexOf(sheet.here);
        var to = usable[by === 'Home' ? 0 : by === 'End' ? usable.length - 1 : clamp(at + by, 0, usable.length - 1)];
        if (!to) { return; }
        point(sheet.options.indexOf(to));
        to.scrollIntoView({ block: 'nearest' });
    }

    var typed = { text: '', at: 0 };
    function seek(letter) {
        var now = performance.now();
        typed = { text: (now - typed.at < 700 ? typed.text : '') + letter.toLowerCase(), at: now };
        var hit = sheet.options.findIndex(function (row) { return !row.hidden && !row.hasAttribute('aria-disabled') && row.textContent.trim().toLowerCase().indexOf(typed.text) === 0; });
        if (hit >= 0) { point(hit); sheet.here.scrollIntoView({ block: 'nearest' }); }
    }

    /* ---------- the hours of a field ---------- */
    function hands() {
        var found = /^\s*(\d{1,2})(?:[:.,](\d{1,2}))?/.exec(sheet.field.value);
        return found ? [Number(found[1]), found[2] === undefined ? null : Number(found[2])] : [null, null];
    }
    function dial() {
        sheet.panel.classList.add('uhrwahl');
        [['Stunde', 24, 1], ['Minute', 12, 5]].forEach(function (part, which) {
            sheet.panel.append(make('div', 'rubrik', part[0]));
            var round = make('div', 'runden');
            for (var i = 0; i < part[1]; i++) {
                var button = make('button', '', two(i * part[2]));
                button.type = 'button';
                button.tabIndex = -1;
                button.dataset.teil = which;
                button.dataset.wert = i * part[2];
                button.setAttribute('aria-label', part[0] + ' ' + i * part[2]);
                round.append(button);
            }
            sheet.panel.append(round);
        });
        sheet.panel.addEventListener('click', function (event) {
            var button = event.target.closest('button');
            if (!button) { return; }
            var now = hands();
            now[button.dataset.teil] = Number(button.dataset.wert);
            var field = sheet.field;
            field.value = two(now[0] === null ? new Date().getHours() : now[0]) + ':' + two(now[1] || 0);
            tell(field, 'change');
            if (button.dataset.teil === '1') { closeSheet(); } else { mark(); }
        });
        mark();
    }
    function mark() {
        var now = hands();
        sheet.panel.querySelectorAll('button').forEach(function (button) {
            button.setAttribute('aria-pressed', String(now[button.dataset.teil] === Number(button.dataset.wert)));
        });
    }
    document.addEventListener('input', function (event) { if (sheet && !sheet.options && event.target === sheet.field) { mark(); } });

    var fine = matchMedia('(hover: hover) and (pointer: fine)');
    var ownField = function (event) {
        var field = event.target instanceof Element ? event.target.closest(LIST + ', ' + CLOCK) : null;
        return field && !field.disabled && !field.multiple && (fine.matches || field.matches(CLOCK)) ? field : null;
    };
    document.addEventListener('mousedown', function (event) {
        var field = ownField(event);
        if (!field) { return; }
        var again = sheet && sheet.field === field;
        if (field.matches(CLOCK)) {
            if (!again) { openSheet(field); }
            return;
        }
        // instead of the browser's list
        event.preventDefault();
        field.focus({ preventScroll: true });
        if (again) { closeSheet(); } else if (event.button === 0) { openSheet(field); }
    });
    document.addEventListener('pointerdown', function (event) {
        if (sheet && !sheet.panel.contains(event.target) && event.target !== sheet.field) { closeSheet(); }
    }, true);
    document.addEventListener('focusout', function (event) { if (sheet && event.target === sheet.field) { closeSheet(); } });
    window.addEventListener('blur', closeSheet);
    window.addEventListener('resize', closeSheet);
    window.addEventListener('scroll', function (event) {
        if (!sheet || event.target instanceof Element && sheet.panel.contains(event.target)) { return; }
        var at = sheet.field.getBoundingClientRect();
        if (at.bottom < 0 || at.top > innerHeight) { closeSheet(); } else { lay(); }
    }, { capture: true, passive: true });
    window.addEventListener('keydown', function (event) {
        var field = ownField(event);
        if (!field || event.ctrlKey || event.metaKey) { return; }
        var open = sheet && sheet.field === field;
        var list = field.matches(LIST);
        var done = true;
        if (!open) {
            if (event.key === 'F4' || (event.altKey && event.key.indexOf('Arrow') === 0) || (list ? event.key === ' ' || event.key === 'Enter' : event.key === 'ArrowDown')) { openSheet(field); } else { done = false; }
        } else if (event.key === 'Escape' || (event.altKey && event.key === 'ArrowUp')) {
            closeSheet();
        } else if (event.key === 'Tab') {
            if (list && sheet.here) { pick(sheet.options.indexOf(sheet.here)); }
            closeSheet();
            done = false;
        } else if (!list) {
            done = false;
        } else if (event.key === 'Enter' || (event.key === ' ' && performance.now() - typed.at > 700)) {
            pick(sheet.options.indexOf(sheet.here));
        } else if (event.key in { ArrowDown: 1, ArrowUp: 1, Home: 1, End: 1, PageDown: 1, PageUp: 1 }) {
            walk({ ArrowDown: 1, ArrowUp: -1, PageDown: 7, PageUp: -7 }[event.key] || event.key);
        } else if (event.key.length === 1) {
            seek(event.key);
        } else {
            done = false;
        }
        if (done) {
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }, true);

    /* ---------- switches ---------- */
    function flip(knob) {
        if (!knob) { return; }
        knob.removeAttribute('data-kippt');
        void knob.offsetWidth;
        knob.setAttribute('data-kippt', '');
        clearTimeout(knob.ruht);
        knob.ruht = setTimeout(function () { knob.removeAttribute('data-kippt'); }, 800);
    }
    document.addEventListener('change', function (event) {
        if (event.target instanceof Element && event.target.matches('.nr input.schalter')) { flip(event.target); }
    }, true);
    document.addEventListener('click', function (event) {
        var button = event.target instanceof Element && event.target.closest('.nr button[role="switch"]');
        if (button) { flip(button.querySelector('.schalter')); }
    }, true);

    /* ---------- menus ---------- */
    var MENU = '.nr details.menu';
    var panelOf = function (menu) { return menu.querySelector(':scope > div'); };
    var headOf = function (menu) { return menu.querySelector(':scope > summary'); };
    var opened = function () { return Array.from(document.querySelectorAll(MENU + '[open]')); };

    function place(menu) {
        var panel = panelOf(menu);
        var at = headOf(menu).getBoundingClientRect();
        var wide = document.documentElement.clientWidth;
        var field = menu.hasAttribute('data-feld');
        panel.style.maxHeight = (field ? Math.min(336, Math.max(innerHeight - at.bottom, at.top) - GAP - EDGE) : innerHeight - 2 * EDGE) + 'px';
        if (field) { panel.style.width = at.width + 'px'; panel.style.maxWidth = 'none'; }
        var width = panel.offsetWidth;
        var height = panel.offsetHeight;
        var below = innerHeight - EDGE - GAP - at.bottom;
        var above = at.top - GAP - EDGE;
        var wantsDown = field || menu.classList.contains('runter');
        var down = wantsDown ? height <= below || below >= above : height > above && below > above;
        var top = down ? at.bottom + GAP : at.top - GAP - height;
        panel.style.left = clamp(wantsDown && !field ? at.right - width : at.left, EDGE, Math.max(EDGE, wide - EDGE - width)) + 'px';
        panel.style.top = clamp(top, EDGE, Math.max(EDGE, innerHeight - EDGE - height)) + 'px';
    }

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
        if (!(target instanceof Element) || target.closest('.auswahlliste')) { return; }
        var menu = target.closest(MENU);
        var chosen = target.closest('.menu > div :is(a, button)');
        // before menu closes
        if (menu && menu.open && chosen && !chosen.hasAttribute('data-bleibt') && (chosen.tagName === 'BUTTON' || chosen.target === '_blank')) {
            headOf(menu).focus();
        }
        closeMenus(chosen && !chosen.hasAttribute('data-bleibt') ? null : menu);
    });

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
            // keep outer sheet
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

    /* ---------- the first field of a sheet ---------- */
    var ASKED = 'textarea, input.feld:is([type=text], [type=search], :not([type])), .mud-input-control input[type=text]';
    var sheets = new WeakMap();
    document.addEventListener('focusin', function (event) {
        var box = event.target.closest('.mud-dialog-container');
        var form = box && box.querySelector('.nr form');
        if (!form || !matchMedia('(pointer: fine)').matches) { return; }
        if (!sheets.has(form)) { sheets.set(form, performance.now()); }
        // dialog focuses itself first
        if (form.contains(event.target) || performance.now() - sheets.get(form) > 1000) { return; }
        sheets.set(form, -1000);
        var left = event.relatedTarget;
        var field = left && form.contains(left) && left.matches(ASKED) ? left : Array.from(form.querySelectorAll(ASKED)).find(function (one) {
            return !one.disabled && !one.readOnly && one.offsetParent && !one.closest('.mud-picker');
        });
        if (field) { field.focus(); }
    });

    /* ---------- number fields ---------- */
    var NUMBER = '.nr .zahl, .mud-input-number-control';
    var before = new WeakMap();

    // mirrors NumberText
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
    // before circuit reads
    window.addEventListener('change', function (event) {
        var input = ownInput(event.target);
        if (input) { settle(input); }
    }, true);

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
        // no phone keyboard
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
    // pointers handled already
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
    // focused slider only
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
        var by = -Math.sign(turned) * Math.max(1, Math.round(Math.abs(turned) / 100));
        turned = 0;
        if (slider) { move(slider, Number(slider.value) + by); soonDone(slider); } else if (nudge(field, by)) { soon(field); }
    }, { passive: false });

    /* ---------- sliders ---------- */
    var RIM = 14;
    var value = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
    var drag = null;
    var span = function (slider) { return { low: Number(slider.min || 0), high: Number(slider.max || 100) }; };

    function show(slider, at) { slider.style.setProperty('--ort', at.toFixed(4)); }
    function look(slider) {
        var ends = span(slider);
        show(slider, ends.high > ends.low ? (value.get.call(slider) - ends.low) / (ends.high - ends.low) : 0);
    }
    // syncs external sets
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
    // block native drag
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
    document.addEventListener('input', function (event) {
        var slider = event.target;
        if (!(slider instanceof Element) || !slider.matches('.nr input.regler')) { return; }
        if (!drag) { look(slider); }
        var name = slider.getAttribute('data-als');
        if (name) { (slider.closest('form') || slider.parentElement).style.setProperty(name, slider.value); }
        var said = slider.id && document.querySelector('output[for="' + slider.id + '"]');
        // keep circuit's node
        if (said && said.firstChild) { said.firstChild.data = slider.value; }
    }, true);

    /* ---------- jump numbers ---------- */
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
            if (sheet && !sheet.field.isConnected) { closeSheet(); }
        });
    }).observe(document.body, { childList: true, subtree: true });
    document.querySelectorAll('.nr input.regler').forEach(adopt);
})();
