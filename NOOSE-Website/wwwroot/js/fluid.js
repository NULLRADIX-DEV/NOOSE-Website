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
