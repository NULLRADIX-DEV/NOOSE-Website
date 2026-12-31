(function () {
    'use strict';

    var box = document.getElementById('release-countdown');
    if (!box) { return; }

    // visitor clocks drift
    var offset = Number(box.dataset.now) - Date.now();
    var from = Number(box.dataset.from);
    var release = Number(box.dataset.release);
    var until = Number(box.dataset.until);
    var title = box.querySelector('[data-countdown-title]');
    var hint = box.querySelector('[data-countdown-hint]');

    function pad(value) { return String(value).padStart(2, '0'); }

    function write(element, text) {
        if (element.textContent !== text) { element.textContent = text; }
    }

    function tick() {
        var now = Date.now() + offset;
        box.hidden = now < from || now >= until;
        if (now >= until) {
            clearInterval(timer);
            return;
        }
        if (box.hidden) { return; }

        if (now >= release) {
            write(title, 'Die neue Version wird gerade eingespielt');
            write(hint, 'Die Seite ist gleich wieder da.');
            return;
        }
        var left = Math.ceil((release - now) / 1000);
        var hours = Math.floor(left / 3600);
        var clock = (hours ? hours + ':' : '') + pad(Math.floor(left / 60) % 60) + ':' + pad(left % 60);
        write(title, 'Die neue Version kommt in ' + clock);
        write(hint, hours ? '' : 'Bitte speichert offene Texte vor 0 Uhr.');
    }

    var timer = setInterval(tick, 1000);
    tick();
})();
