// tooltips, rail height
(function () {
    'use strict';

    var BUTTON = '.mud-button-root.mud-button';
    var pending = new Set();
    var queued = false;
    var ICON_ONLY = 'body:has(.noose-intern) .mud-button:has(> .mud-button-label > .mud-button-icon-start):not(:has(.mud-button-icon-end)):not(.mud-width-full):not(.mud-button-size-large):not(.mud-button-filled:not([data-noose-icon])):not(.noose-mit-text):not([data-noose-text]):not(:is(.noose-mit-text, .record-rail, .record-rail-leiste, .mud-drawer, .mud-snackbar) *)';
    var ICON_BASE = ICON_ONLY.replace(':not(.mud-button-filled:not([data-noose-icon]))', '').replace(':not([data-noose-text])', '');
    var HAS_SUPPORT = !!(window.CSS && CSS.supports && CSS.supports('selector(:has(a))'));
    var OBVIOUS = /^(bearbeiten|abbrechen|schlie\u00dfen|l\u00f6schen|hinzuf\u00fcgen|senden|suchen|filtern|teilen|verwerfen|drucken|druck \/ pdf|zur\u00fcck)$/i;

    function labelText(label) {
        var text = '';
        label.childNodes.forEach(function (node) {
            if (node.nodeType === 1 && node.matches('.mud-button-icon-start, .mud-button-icon-end')) { return; }
            text += node.textContent || '';
        });
        return text.replace(/\s+/g, ' ').trim();
    }

    // no other button in its row
    function alone(button) {
        var el = button;
        while (el.parentElement && el.parentElement !== document.body && el.parentElement.childElementCount === 1) {
            el = el.parentElement;
        }
        var row = el.parentElement;
        return !!row && row !== document.body && row.querySelectorAll('button, .mud-button-root, [role="button"]').length === 1;
    }

    function read(button) {
        if (!button.isConnected) { return null; }
        var label = button.querySelector(':scope > .mud-button-label');
        var raw = label ? labelText(label) : '';
        var keep = /\d|speicher/i.test(raw) || alone(button);
        var obvious = OBVIOUS.test(raw);
        // read phase only
        var filled = button.classList.contains('mud-button-filled');
        var iconOnly = !!label && !keep && HAS_SUPPORT && button.matches(ICON_BASE) && (!filled || obvious);
        return {
            button: button,
            keep: keep,
            obvious: obvious,
            text: iconOnly ? raw : '',
            inTooltip: !!button.closest('.mud-tooltip-root')
        };
    }

    function write(state) {
        if (!state) { return; }
        var button = state.button;
        // counts, save, lone stay
        if (state.keep) {
            if (!button.hasAttribute('data-noose-text')) { button.setAttribute('data-noose-text', ''); }
        } else if (button.hasAttribute('data-noose-text')) {
            button.removeAttribute('data-noose-text');
        }
        // obvious despite filled
        if (state.obvious) {
            if (!button.hasAttribute('data-noose-icon')) { button.setAttribute('data-noose-icon', ''); }
        } else if (button.hasAttribute('data-noose-icon')) {
            button.removeAttribute('data-noose-icon');
        }
        var text = state.text;
        if (text) {
            // MudTooltip explains
            if (state.inTooltip) {
                button.removeAttribute('data-noose-tip');
            } else if (button.getAttribute('data-noose-tip') !== text) {
                button.setAttribute('data-noose-tip', text);
            }
            if (!button.hasAttribute('aria-label') || button.hasAttribute('data-noose-aria')) {
                if (button.getAttribute('aria-label') !== text) { button.setAttribute('aria-label', text); }
                button.setAttribute('data-noose-aria', '');
            }
        } else {
            button.removeAttribute('data-noose-tip');
            if (button.hasAttribute('data-noose-aria')) {
                button.removeAttribute('aria-label');
                button.removeAttribute('data-noose-aria');
            }
        }
    }

    function flush() {
        queued = false;
        var buttons = Array.from(pending);
        pending.clear();
        buttons.map(read).forEach(write);
    }

    function collect(node, deep) {
        if (node && node.nodeType === 3) { node = node.parentElement; }
        if (!node || node.nodeType !== 1) { return; }
        var own = node.closest(BUTTON);
        if (own) { pending.add(own); }
        if (deep) { node.querySelectorAll(BUTTON).forEach(function (b) { pending.add(b); }); }
        if (!queued) {
            queued = true;
            requestAnimationFrame(flush);
        }
    }

    // fluid clones, tip
    function overlayOnly(node) {
        return node.nodeType === 1 && (node.classList.contains('noose-nachbild') || node.classList.contains('noose-tip'));
    }

    new MutationObserver(function (records) {
        // stale tip
        if (over && !over.isConnected) { hide(); }
        records.forEach(function (record) {
            // text outside labels
            if (record.type === 'characterData' && !record.target.parentElement?.closest('.mud-button-label')) { return; }
            // no rescan
            if (record.type === 'childList' && [].every.call(record.addedNodes, overlayOnly) && [].every.call(record.removedNodes, overlayOnly)) { return; }
            // siblings decide lone
            collect(record.target, record.type === 'childList');
            record.addedNodes.forEach(function (node) { if (!overlayOnly(node)) { collect(node, true); } });
        });
    }).observe(document.body, { childList: true, subtree: true, characterData: true });
    collect(document.body, true);

    var tip = null;
    var over = null;
    var timer = 0;

    function show(button) {
        var text = button.getAttribute('data-noose-tip');
        if (!text || !button.isConnected) { return; }
        // enhanced nav drops
        if (!tip || !tip.isConnected) {
            tip = document.createElement('div');
            tip.className = 'noose-tip';
            tip.setAttribute('role', 'tooltip');
            document.body.appendChild(tip);
        }
        tip.textContent = text;
        tip.style.left = '0px';
        tip.style.top = '0px';
        var rect = button.getBoundingClientRect();
        var width = tip.offsetWidth;
        var height = tip.offsetHeight;
        var left = Math.min(Math.max(4, rect.left + rect.width / 2 - width / 2), window.innerWidth - width - 4);
        var top = rect.bottom + 6;
        if (top + height > window.innerHeight - 4) { top = rect.top - height - 6; }
        tip.style.left = left + 'px';
        tip.style.top = top + 'px';
        tip.classList.add('sichtbar');
    }

    function hide() {
        clearTimeout(timer);
        over = null;
        if (tip) { tip.classList.remove('sichtbar'); }
    }

    function tipTarget(target) {
        return target && target.closest ? target.closest('[data-noose-tip]') : null;
    }

    document.addEventListener('pointerover', function (e) {
        if (e.pointerType === 'touch') { return; }
        var button = tipTarget(e.target);
        if (button === over) { return; }
        hide();
        if (button) {
            over = button;
            timer = setTimeout(function () { show(button); }, 350);
        }
    });
    document.addEventListener('pointerout', function (e) {
        var button = tipTarget(e.target);
        if (button && button === over && !button.contains(e.relatedTarget)) { hide(); }
    });
    document.addEventListener('focusin', function (e) {
        var button = tipTarget(e.target);
        if (button && button.matches(':focus-visible')) {
            hide();
            over = button;
            show(button);
        }
    });
    document.addEventListener('focusout', hide);
    document.addEventListener('pointerdown', hide, true);
    document.addEventListener('scroll', hide, true);
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape') { hide(); } });

    // true when found
    window.nooseRailFit = function (id) {
        var shell = document.getElementById(id);
        if (!shell) { return false; }
        if (shell.hasAttribute('data-noose-fit')) { return true; }
        shell.setAttribute('data-noose-fit', '');
        // pane scrolls
        if (shell.parentElement.closest('.record-rail-content, .mud-dialog')) {
            shell.style.setProperty('--record-rail-hoehe', 'auto');
            return true;
        }
        var observer;
        var fit = function () {
            if (!shell.isConnected) {
                observer.disconnect();
                window.removeEventListener('resize', fit);
                return;
            }
            var container = shell.closest('.mud-container') || document.body;
            var gap = parseFloat(getComputedStyle(container).paddingBottom) || 0;
            var top = shell.getBoundingClientRect().top + window.scrollY;
            var height = Math.max(Math.floor(window.innerHeight - top - gap), 360);
            shell.style.setProperty('--record-rail-hoehe', height + 'px');
        };
        // header may grow
        observer = new ResizeObserver(fit);
        observer.observe(shell.parentElement);
        window.addEventListener('resize', fit);
        fit();
        return true;
    };
})();

// import map lookup
(function () {
    'use strict';

    var imports = null;

    window.nooseAsset = function (path) {
        if (imports === null) {
            imports = {};
            try {
                var map = document.querySelector('script[type="importmap"]');
                imports = (map && JSON.parse(map.textContent).imports) || {};
            } catch (e) { /* ignore */ }
        }
        return imports['./' + path] || path;
    };
})();
