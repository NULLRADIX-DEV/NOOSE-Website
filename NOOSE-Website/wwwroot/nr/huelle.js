// shell behaviour that needs no circuit
(function () {
    'use strict';

    var head = null;
    var queued = false;
    var sizes = new ResizeObserver(measure);

    function measure() {
        if (head && head.offsetHeight) {
            document.documentElement.style.setProperty('--head', head.offsetHeight + 'px');
        }
    }

    // shared with the particle clock
    var seconds = false;
    try { seconds = localStorage.getItem('uhr-sekunden') === 'ja'; } catch (e) { /* ignore */ }

    // plain digits while the particle clock is off
    function tick() {
        var clock = document.getElementById('uhr');
        if (!clock || document.hidden || clock.hasAttribute('data-partikel')) { return; }
        try { seconds = localStorage.getItem('uhr-sekunden') === 'ja'; } catch (e) { /* ignore */ }
        var now = new Date();
        var format = { hour: '2-digit', minute: '2-digit' };
        if (seconds) { format.second = '2-digit'; }
        var text = now.toLocaleTimeString('de-DE', format);
        if (clock.textContent !== text) { clock.textContent = text; }
        clock.setAttribute('aria-pressed', String(seconds));
        clock.setAttribute('aria-label', now.getHours() + ':' + String(now.getMinutes()).padStart(2, '0')
            + ' Uhr, Sekunden ' + (seconds ? 'ausblenden' : 'einblenden'));
    }

    // the circuit swaps the prerendered nodes
    function adopt() {
        queued = false;
        var next = document.getElementById('kopf');
        if (next !== head) {
            sizes.disconnect();
            head = next;
            if (head) {
                sizes.observe(head);
            } else {
                document.documentElement.style.removeProperty('--head');
            }
        }
        tick();
    }

    function side(open) {
        var list = document.getElementById('register');
        var button = document.getElementById('bereiche');
        if (list) { list.classList.toggle('auf', open); }
        if (button) { button.setAttribute('aria-expanded', String(open)); }
    }

    new MutationObserver(function () {
        if (!queued) {
            queued = true;
            requestAnimationFrame(adopt);
        }
    }).observe(document.body, { childList: true, subtree: true });
    window.setInterval(tick, 1000);
    adopt();

    document.addEventListener('click', function (event) {
        var target = event.target;
        if (!(target instanceof Element)) { return; }

        var clock = target.closest('#uhr');
        if (clock && !clock.hasAttribute('data-partikel')) {
            seconds = !seconds;
            try { localStorage.setItem('uhr-sekunden', seconds ? 'ja' : ''); } catch (e) { /* until reload */ }
            tick();
        }

        // a choice or a click elsewhere closes
        var menu = target.closest('.nr details.menu');
        var chosen = target.closest('.menu div a, .menu div button');
        // before the menu closes: a dialog remembers this and returns here
        if (menu && chosen && !chosen.hasAttribute('data-bleibt') && (chosen.tagName === 'BUTTON' || chosen.target === '_blank')) {
            menu.querySelector('summary').focus();
        }
        // a list one takes entries out of stays open
        var stays = chosen && chosen.hasAttribute('data-bleibt');
        document.querySelectorAll('.nr details.menu[open]').forEach(function (open) {
            if (open !== menu || (chosen && !stays)) { open.open = false; }
        });

        if (target.closest('#bereiche')) {
            var list = document.getElementById('register');
            side(!!list && !list.classList.contains('auf'));
        } else if (target.closest('#register a, #register .wahl button:not([data-bleibt])')) {
            side(false);
        }

        // the opened row too
        var nav = document.getElementById('nav');
        if (nav && nav.hasAttribute('data-offen') && !nav.contains(target)) {
            nav.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
        }
    });

    document.addEventListener('keydown', function (event) {
        var target = event.target;
        if (!(target instanceof Element) || !target.closest('.nr')) { return; }

        if (event.key === 'Escape') {
            document.querySelectorAll('.nr details.menu[open]').forEach(function (open) {
                open.open = false;
                open.querySelector('summary').focus();
            });
            var list = document.getElementById('register');
            if (list && list.classList.contains('auf')) {
                side(false);
                document.getElementById('bereiche').focus();
            }
            return;
        }

        // arrows walk the header rows
        var line = target.closest('.navzeile');
        if (!line) { return; }
        var across = { ArrowRight: 1, ArrowLeft: -1 }[event.key];
        var down = { ArrowDown: 1, ArrowUp: -1 }[event.key];
        if (!across && !down) { return; }
        event.preventDefault();
        if (across) {
            var all = Array.from(line.children);
            all[(all.indexOf(target) + across + all.length) % all.length].focus();
            return;
        }
        var lines = Array.from(document.querySelectorAll('.navzeile'));
        var next = lines[lines.indexOf(line) + down];
        var entry = next && (next.querySelector('.an') || next.firstElementChild);
        if (entry) { entry.focus(); }
    });
})();
