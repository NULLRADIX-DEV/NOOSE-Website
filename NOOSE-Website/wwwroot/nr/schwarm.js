// The particle swarm of the brand. It takes the shapes of the records: face, map, ring, object.
// Springs and pointer pressure come from swarm-sim.js of nullradix.de.
import { sceneFor } from './faden.js';

const N = 7200;
const TAU = Math.PI * 2;
const [SPRING, DAMP, PUSH] = [38, 7.5, 5200];
const AWAKE = 4.6;
const EDGE = 360;
// dots fade out over this way towards a name
const CLEAR = 9;
const LEVELS = [0.12, 0.22, 0.36, 0.55, 0.8, 1];
// every second particle once frames run slow, for the whole visit
let stride = 1;

// same scatter every time, else it flickers
function seeded(a) {
    return () => {
        a = a + 0x6D2B79F5 | 0;
        let t = Math.imul(a ^ a >>> 15, 1 | a);
        t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
        return ((t ^ t >>> 14) >>> 0) / 4294967296;
    };
}

// overlay: draws over a picture, handed in by the pages that have something to draw there
export function schwarm(canvas, stage, isCalm, overlay = null) {
    const g = canvas.getContext('2d');
    const make = () => new Float32Array(N);
    const [x, y, b, s, tx, ty, tb, ts, ox, oy, vx, vy, pace, lit] = Array.from({ length: 14 }, make);
    // an arc: angle from its start and distance to its centre, now and wanted; NaN off the arc
    const [turn, far, toTurn, toFar, base] = Array.from({ length: 5 }, make);
    let [orbit, riding] = [null, false];
    let names = [];
    const R = seeded(7);
    for (let i = 0; i < N; i++) pace[i] = 3 + 6.5 * R();
    const pointer = { x: 0, y: 0, on: false };
    let shape = null;
    // preview edge: sprung like the line, so both stay together
    const [ex, ey, eox, eoy, evx, evy] = Array.from({ length: 6 }, () => new Float32Array(EDGE));
    let [picture, fading, tilt] = [null, null, 0];
    let [request, last, clock, awakeUntil, split, born] = [0, 0, 0, 0, 0, false];
    let slow = 0;
    const end = new AbortController();

    // where each particle belongs; a living statistic is placed anew while it moves
    function place(moving = false, fresh = false) {
        const box = stage.getBoundingClientRect();
        if (!shape || !box.width) return null;
        const [w, h] = [box.width, box.height];
        const chart = shape.kind === 'statistik';
        const scene = chart ? {} : sceneFor(shape, w, h);
        base.fill(NaN);
        const r = seeded(11);
        const gauss = () => (r() + r() + r() - 1.5) * 1.15;
        let i = 0;
        const put = (px, py, light, size = 1.5) => {
            if (i >= N) return;
            const [nx, ny] = [box.left + px, box.top + py];
            // a grain at the end of its way starts anew instead of flying back
            if (moving && !shape.net && Math.abs(nx - tx[i]) + Math.abs(ny - ty[i]) > 40) [x[i], y[i], b[i]] = [nx, ny, 0];
            [tx[i], ty[i], tb[i], ts[i]] = [nx, ny, light, size];
            i++;
        };
        const along = (line, count, spread, low, high) => {
            for (let k = 0; k < count; k++) {
                const at = r() * (line.length - 1);
                const j = Math.floor(at);
                const [a, c] = [line[j], line[Math.min(j + 1, line.length - 1)]];
                const t = at - j;
                if (scene.bahn && line === scene.line && i < N) base[i] = scene.bahn[2] * at / (line.length - 1);
                put(a[0] + (c[0] - a[0]) * t + gauss() * spread, a[1] + (c[1] - a[1]) * t + gauss() * spread, low + (high - low) * r());
            }
        };
        const spot = ([px, py], radius, count, hollow) => {
            for (let k = 0; k < count; k++) {
                const [angle, far] = [r() * TAU, hollow ? radius + gauss() : radius * Math.sqrt(r())];
                put(px + Math.cos(angle) * far, py + Math.sin(angle) * far, hollow ? 0.9 : 1);
            }
        };
        // statistics place their own points
        if (chart) for (const point of shape.punkte(w, h, shape.lebendig && !isCalm() ? clock : 0)) put(...point);
        else figure();
        function figure() {
        if (scene.rand) return along(scene.line, 4600, 1.15, 0.6, 1);
        spot(scene.dot, 7, 170);
        if (scene.bahn) base.fill(scene.bahn[2], 0, i);
        for (const pin of [...(scene.pins ?? []), ...(scene.eyes ?? []), ...(scene.marks ?? [])]) spot(pin, 6.5, 70, true);
        scene.nodes?.forEach((at, k) => k !== scene.current && spot(scene.line[Math.round(at * (scene.line.length - 1))], 6.5, 70, !(k < scene.done)));
        if (scene.ring) for (let k = 0; k < 420; k++) {
            const angle = r() * TAU;
            put(scene.ring[0] + Math.cos(angle) * scene.ring[2], scene.ring[1] + Math.sin(angle) * scene.ring[2], 0.2);
        }
        if (scene.bright) for (let k = 0; k < 700; k++) {
            const [cx, cy, radius, from, to] = scene.bright;
            const angle = from + (to - from) * r();
            put(cx + Math.cos(angle) * (radius + gauss() * 6), cy + Math.sin(angle) * (radius + gauss() * 6), 1);
        }
        if (scene.coast) along(scene.coast, 900, 0.9, 0.2, 0.4);
        // thin lines need fewer than a face
        along(scene.line, 3600, 1.15, 0.5, 1);
        // strands, beard, glasses as second layer
        for (const part of scene.zusatz ?? []) along(part.line, part.count, part.spread, part.low, part.high);
        const [fx, fy, far] = scene.field;
        for (let k = 0; k < 900; k++) {
            const [angle, reach] = [r() * TAU, far * Math.sqrt(r())];
            put(fx + Math.cos(angle) * reach, fy + Math.sin(angle) * reach, 0.1 + 0.28 * r() * (1 - reach / far));
        }
        }
        // the rest as a jittered grid behind
        const rest = N - i;
        const step = Math.sqrt(w * h / Math.max(1, rest));
        for (let gy = step / 2; gy < h && i < N; gy += step) for (let gx = step / 2; gx < w && i < N; gx += step) if (!scene.innen?.(gx, gy)) put(gx + gauss() * step * 0.18, gy + gauss() * step * 0.18, 0.1);
        while (i < N) { const [px, py] = [r() * w, r() * h]; put(px, py, scene.innen?.(px, py) ? 0 : 0.06); }
        ride(scene.bahn && [box.left + scene.bahn[0], box.top + scene.bahn[1]], fresh);
        frameFor(scene, box);
        return { scene, box };
    }

    // from one share of the same circle to another the grains travel round it, never across
    function ride(centre, fresh) {
        const same = !!centre && !!orbit && Math.hypot(centre[0] - orbit[0], centre[1] - orbit[1]) < 1;
        const starts = same && fresh && !riding;
        for (let i = 0; centre && i < N; i++) {
            if (Number.isNaN(base[i])) continue;
            const around = (px, py, near) => {
                const angle = Math.atan2(py - centre[1], px - centre[0]) + Math.PI / 2;
                return angle + TAU * Math.round((near - angle) / TAU);
            };
            if (starts) [turn[i], far[i]] = [around(x[i], y[i], toTurn[i]), Math.hypot(x[i] - centre[0], y[i] - centre[1])];
            [toTurn[i], toFar[i]] = [around(tx[i], ty[i], base[i]), Math.hypot(tx[i] - centre[0], ty[i] - centre[1])];
        }
        riding = same && (riding || starts);
        orbit = centre ?? null;
    }

    function frameFor(scene, box) {
        const same = picture && scene.bild === picture.bild;
        if (picture && !same) fading = { ...picture, edge: edge() };
        if (!scene.rand) return void (picture = null);
        scene.rand.forEach(([px, py], i) => { [ex[i], ey[i]] = [box.left + px, box.top + py]; });
        tilt = scene.tilt;
        if (!same) picture = { bild: scene.bild, tilt, light: 0 };
        picture.marken = scene.marken;
    }
    const edge = () => Array.from({ length: EDGE }, (_, i) => [ex[i] + eox[i], ey[i] + eoy[i]]);

    // the picture always fills exactly the area inside the line: it grows when the line gives way and is cut when pressed in
    function paint({ bild, light, tilt: turn, marken }, points) {
        if (light < 0.01) return;
        const [cos, sin] = [Math.cos(-turn), Math.sin(-turn)];
        let [l, t, r, d] = [Infinity, Infinity, -Infinity, -Infinity];
        g.save();
        g.beginPath();
        points.forEach(([px, py], i) => {
            if (i) g.lineTo(px, py);
            else g.moveTo(px, py);
            const [rx, ry] = [px * cos - py * sin, px * sin + py * cos];
            [l, t, r, d] = [Math.min(l, rx), Math.min(t, ry), Math.max(r, rx), Math.max(d, ry)];
        });
        g.closePath();
        g.clip();
        g.rotate(turn);
        const zoom = Math.max((r - l) / bild.width, (d - t) / bild.height);
        const [w, h] = [bild.width * zoom, bild.height * zoom];
        g.globalAlpha = light;
        g.imageSmoothingQuality = 'high';
        g.drawImage(bild, (l + r - w) / 2, (t + d - h) / 2, w, h);
        overlay?.(g, marken, (l + r - w) / 2, (t + d - h) / 2, w, h, light, [l, t, r, d]);
        g.restore();
    }

    function push(px, py, vx, vy, ox, oy, i, dt, damp) {
        let [ax, ay] = [-SPRING * ox[i], -SPRING * oy[i]];
        if (pointer.on) {
            const [dx, dy] = [px[i] + ox[i] - pointer.x, py[i] + oy[i] - pointer.y];
            const far = Math.hypot(dx, dy) || 1;
            // a picture that is read under the pointer gives way only a little
            const reach = shape?.reichweite ?? (shape?.zeiger ? 34 : 95);
            if (far < reach) {
                const force = PUSH * (reach / 95) * (1 - far / reach) ** 2 / far;
                ax += dx * force;
                ay += dy * force;
            }
        }
        vx[i] = (vx[i] + ax * dt) * damp;
        vy[i] = (vy[i] + ay * dt) * damp;
        ox[i] += vx[i] * dt;
        oy[i] += vy[i] * dt;
    }

    // no dot under a name, so it needs no box behind it
    function dim() {
        lit.set(b);
        for (const [l, t, r, d] of names) for (let i = 0; i < N; i += stride) {
            const [px, py] = [x[i] + ox[i], y[i] + oy[i]];
            const far = Math.max(l - px, px - r, t - py, py - d);
            if (far < CLEAR) lit[i] *= Math.max(0, far / CLEAR);
        }
    }

    function draw(dx, dy) {
        for (let level = 0; level < LEVELS.length; level++) {
            const [low, high] = [level ? LEVELS[level - 1] : 0, LEVELS[level]];
            g.globalAlpha = high * (dx ? 0.55 : 1);
            g.beginPath();
            for (let i = 0; i < N; i += stride) {
                if (lit[i] <= low || lit[i] > high) continue;
                const [px, py] = [x[i] + ox[i] + dx, y[i] + oy[i] + dy];
                if (s[i] < 2.3) g.rect(px - s[i] / 2, py - s[i] / 2, s[i], s[i]);
                else {
                    g.moveTo(px + s[i] / 2, py);
                    g.arc(px, py, s[i] / 2, 0, TAU);
                }
            }
            g.fill();
        }
        g.globalAlpha = 1;
    }

    function frame(now) {
        request = 0;
        // 60 slow frames in a row
        slow = last && now - last > 24 ? slow + 1 : 0;
        if (slow >= 60) stride = 2;
        const [w, h] = [canvas.clientWidth, canvas.clientHeight];
        const density = Math.min(2, devicePixelRatio || 1);
        if (canvas.width !== Math.round(w * density) || canvas.height !== Math.round(h * density)) {
            canvas.width = Math.round(w * density);
            canvas.height = Math.round(h * density);
        }
        const calm = isCalm() || !!shape?.ruhig;
        if (calm) riding = false;
        const passed = Math.min(1, last ? (now - last) / 1000 : 1 / 60);
        last = now;
        shape?.schritt?.(passed);
        if (shape?.lebendig && (!calm || shape.net)) place(true);
        const haste = shape?.eile ?? 1;
        const steps = Math.max(1, Math.ceil(passed * 60));
        for (let k = 0; k < steps; k++) {
            const dt = passed / steps;
            clock += dt;
            split = Math.max(0, split - dt * 5);
            const damp = Math.exp(-DAMP * dt);
            for (let i = 0; i < N; i += stride) {
                if (calm) {
                    [x[i], y[i], b[i], s[i], ox[i], oy[i], vx[i], vy[i]] = [tx[i], ty[i], tb[i], ts[i], 0, 0, 0, 0];
                    continue;
                }
                const ease = 1 - Math.exp(-pace[i] * haste * dt);
                if (riding && !Number.isNaN(base[i])) {
                    turn[i] += (toTurn[i] - turn[i]) * ease;
                    far[i] += (toFar[i] - far[i]) * ease;
                    [x[i], y[i]] = [orbit[0] + Math.sin(turn[i]) * far[i], orbit[1] - Math.cos(turn[i]) * far[i]];
                } else {
                    x[i] += (tx[i] - x[i]) * ease;
                    y[i] += (ty[i] - y[i]) * ease;
                }
                b[i] += (tb[i] - b[i]) * ease;
                s[i] += (ts[i] - s[i]) * ease;
                push(x, y, vx, vy, ox, oy, i, dt, damp);
            }
            if (picture) {
                for (let i = 0; i < EDGE; i++) push(ex, ey, evx, evy, eox, eoy, i, dt, damp);
                picture.light = calm ? 1 : Math.min(1, picture.light + dt * 1.8);
            }
            if (fading && (calm || (fading.light -= dt * 4) <= 0)) fading = null;
        }
        g.setTransform(density, 0, 0, density, 0, 0);
        g.clearRect(0, 0, w, h);
        // resting: nothing to draw
        if (!shape) return void (last = 0);
        if (fading) paint(fading, fading.edge);
        if (picture) paint(picture, edge());
        if (shape.malen) {
            const { left, top } = stage.getBoundingClientRect();
            shape.malen(g, left, top);
        }
        dim();
        // lens split only at impact
        if (split > 0.02 && !calm) {
            g.fillStyle = 'rgb(255,60,60)';
            draw(-2.4 * split, 0);
            g.fillStyle = 'rgb(60,220,255)';
            draw(2.4 * split, 0);
        }
        g.fillStyle = '#fafafb';
        draw(0, 0);
        // a step may have asked already
        if (!calm && clock < awakeUntil) request ||= requestAnimationFrame(frame);
        else last = 0;
    }
    function wake() {
        awakeUntil = clock + AWAKE;
        request ||= requestAnimationFrame(frame);
    }

    addEventListener('pointermove', event => {
        const box = stage.getBoundingClientRect();
        const inside = event.pointerType !== 'touch' && event.clientX > box.left && event.clientY > box.top && event.clientY < box.bottom;
        if (!inside && !pointer.on) return;
        Object.assign(pointer, { x: event.clientX, y: event.clientY, on: inside });
        wake();
    }, { passive: true, signal: end.signal });
    document.documentElement.addEventListener('pointerleave', () => { pointer.on = false; wake(); }, { signal: end.signal });
    const resized = new ResizeObserver(() => { place(); wake(); });
    resized.observe(stage);

    return {
        wake,
        // boxes of the names on the stage, in window coordinates
        frei(boxes) {
            names = boxes;
            wake();
        },
        // no stage: clear and stop
        rest() {
            shape = picture = fading = null;
            pointer.on = false;
            wake();
        },
        end() {
            end.abort();
            resized.disconnect();
            cancelAnimationFrame(request);
            g.setTransform(1, 0, 0, 1, 0, 0);
            g.clearRect(0, 0, canvas.width, canvas.height);
        },
        // bright particles of the picture, for the clock
        orte(count) {
            if (!born || !shape) return [];
            const out = [];
            for (let k = 0; k < count * 40 && out.length < count; k++) {
                const i = Math.floor(R() * N);
                if (tb[i] > 0.5) out.push([tx[i], ty[i]]);
            }
            while (out.length < count) out.push([tx[0], ty[0]]);
            return out;
        },
        // a click into the void stirs
        stoss(px, py) {
            for (let i = 0; i < N; i++) {
                const [dx, dy] = [x[i] - px, y[i] - py];
                const far = Math.hypot(dx, dy) || 1;
                if (far > 190) continue;
                const push = 1500 * (1 - far / 190) / far;
                vx[i] += dx * push;
                vy[i] += dy * push;
            }
            split = 0.6;
            wake();
        },
        show(next, snap = false) {
            shape = next;
            const placed = place(false, born && !snap);
            if (!placed) return null;
            if (snap) riding = false;
            // a moved picture follows the hand
            if (snap && born) for (let i = 0; i < N; i++) [x[i], y[i], b[i], s[i], ox[i], oy[i], vx[i], vy[i]] = [tx[i], ty[i], tb[i], ts[i], 0, 0, 0, 0];
            if (!born) {
                // the first time all comes from one point
                born = true;
                const { left, top, width, height } = placed.box;
                for (let i = 0; i < N; i++) {
                    [x[i], y[i]] = [left + width / 2, top + height / 2];
                    const [angle, speed] = [R() * TAU, R() * width * 2.4];
                    [vx[i], vy[i]] = [Math.cos(angle) * speed, Math.sin(angle) * speed];
                }
            }
            wake();
            return placed.scene;
        },
        // impact on page change
        hit(force = 1) {
            split = force;
            for (let i = 0; i < N; i++) {
                const angle = R() * TAU;
                vx[i] += Math.cos(angle) * 420 * force * R();
                vy[i] += Math.sin(angle) * 420 * force * R();
            }
            wake();
        },
    };
}
