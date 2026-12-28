// The pictures of the settings: a mixing desk set like the page beside it, and a wall of slips. A point is [x, y, brightness, size].
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const room = (w, h) => h < 420 ? { l: 24, r: w - 24, t: 26, b: h - 26, low: true } : { l: 52, r: w - 52, t: 96, b: h - 150, low: false };
const line = ([ax, ay], [bx, by], count, light, spread = 0, size = 1.5) => Array.from({ length: count }, (_, i) => {
    const f = count < 2 ? 0 : i / (count - 1);
    return [mix(ax, bx, f) + (noise(i + ax) - 0.5) * spread, mix(ay, by, f) + (noise(i + by) - 0.5) * spread, light, size];
});
const disc = (x, y, radius, count, light, size = 1.6) => Array.from({ length: count }, (_, i) => {
    const far = radius * Math.sqrt((i + 0.5) / count);
    return [x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, light, size];
});
const ring = (x, y, radius, count, light, size = 1.5) => Array.from({ length: count }, (_, i) =>
    [x + Math.cos(i / count * TAU) * radius, y + Math.sin(i / count * TAU) * radius, light, size]);

/* ---------- the desk: a fader per number, a lamp per switch ---------- */
// regler: 0 to 100 each, schalter: on or off each
export function pult({ regler, schalter = [], current = -1 }) {
    const both = regler.length > 0 && schalter.length > 0;
    const form = (w, h) => {
        const box = room(w, h);
        const gap = Math.min((box.r - box.l) / Math.max(1, regler.length), box.low ? 60 : 96);
        const lamps = Math.min((box.r - box.l) / Math.max(1, schalter.length), box.low ? 60 : 96);
        const split = both ? mix(box.t, box.b, box.low ? 0.66 : 0.74) : regler.length > 0 ? box.b : box.t;
        return { x: w / 2, t: box.t, b: split - (both ? (box.low ? 14 : 34) : 0), gap, lamps, row: both ? (split + box.b) / 2 : (box.t + box.b) / 2, low: box.low };
    };
    const across = (f, i, count, gap) => f.x + (i - (count - 1) / 2) * gap;
    const grip = (f, i) => {
        const lift = i === current ? 12 : 0;
        return mix(f.b - 10, f.t + 10, clamp(regler[i], 0, 100) / 100) - lift;
    };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const f = form(w, h);
            const out = [];
            regler.forEach((_, i) => {
                const x = across(f, i, regler.length, f.gap);
                const y = grip(f, i);
                const here = i === current;
                const dim = current >= 0 && !here ? 0.55 : 1;
                // the track, brighter below the grip
                out.push(...line([x, f.t], [x, y], Math.round((y - f.t) / 5), 0.24 * dim, 0.6, 1.3), ...line([x, y], [x, f.b], Math.round((f.b - y) / 2.4), 0.72 * dim, 1.6, 1.6));
                for (let k = 0; k <= 10; k++) out.push(...line([x - (k % 5 ? 9 : 14), mix(f.b, f.t, k / 10)], [x - 6, mix(f.b, f.t, k / 10)], k % 5 ? 2 : 4, 0.3 * dim, 0, 1.2));
                const wide = f.low ? 13 : here ? 25 : 20;
                const high = f.low ? 5 : here ? 9 : 7;
                const count = here ? 460 : 320;
                for (let k = 0; k < count; k++) out.push([x + (noise(k * 3 + i) - 0.5) * 2 * wide, y + (noise(k * 5 + i) - 0.5) * 2 * high, (0.75 + 0.25 * noise(k)) * (here ? 1 : 0.9 * dim), 1.7]);
                // a spark climbs to the grip
                const up = (t * 0.35 + noise(i + 3)) % 1;
                out.push([x, mix(f.b, y, up), 1 - up * 0.4, 2.1]);
            });
            schalter.forEach((on, i) => {
                const x = across(f, i, schalter.length, f.lamps);
                const s = Math.min(both ? (f.low ? 0.6 : 1) : (f.low ? 1.1 : schalter.length < 4 ? 2 : 1.4), f.lamps / 64);
                const [half, r] = [15 * s, 11 * s];
                for (let k = 0; k < 90 * s; k++) {
                    const at = k / (90 * s) * TAU;
                    const side = Math.cos(at) >= 0 ? 1 : -1;
                    out.push([x + side * half + Math.cos(at) * r, f.row + Math.sin(at) * r, on ? 0.9 : 0.42, 1.5]);
                }
                out.push(...line([x - half, f.row - r], [x + half, f.row - r], Math.round(16 * s), on ? 0.9 : 0.42), ...line([x - half, f.row + r], [x + half, f.row + r], Math.round(16 * s), on ? 0.9 : 0.42));
                const knob = x + (on ? half : -half);
                out.push(...(on ? disc(knob, f.row, r * 0.72, Math.round(130 * s), 1, 1.8) : ring(knob, f.row, r * 0.6, Math.round(34 * s), 0.55)));
                if (on) for (let k = 0; k < 2; k++) {
                    const far = (t * 0.3 + k / 2 + noise(i + 8)) % 1;
                    out.push(...ring(knob, f.row, r * (0.9 + far * 1.1), 26, (1 - far) * 0.5, 1.3));
                }
            });
            return out;
        },
        orte: (w, h) => { const f = form(w, h); return regler.map((_, i) => [across(f, i, regler.length, f.gap), grip(f, i)]); },
    }, 'pult', []];
}

/* ---------- the wall: a slip per entry, the one pointed at comes forward ---------- */
export function zettelwand({ zettel, current = -1 }) {
    const form = (w, h) => {
        const box = room(w, h);
        const count = Math.max(1, zettel);
        const columns = Math.max(1, Math.min(count, Math.ceil(Math.sqrt(count * (box.r - box.l) / (box.b - box.t) * 1.25))));
        const rows = Math.ceil(count / columns);
        const cell = Math.min((box.r - box.l) / columns, (box.b - box.t) / rows / 1.25, box.low ? 74 : 150);
        return { x: w / 2, y: (box.t + box.b) / 2, columns, rows, cell };
    };
    const spot = (f, i) => {
        const inRow = Math.floor(i / f.columns) === f.rows - 1 ? Math.max(1, zettel) - (f.rows - 1) * f.columns : f.columns;
        return [f.x + (i % f.columns - (inRow - 1) / 2) * f.cell, f.y + (Math.floor(i / f.columns) - (f.rows - 1) / 2) * f.cell * 1.25];
    };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const f = form(w, h);
            const out = [];
            const dense = clamp(26 / Math.max(1, zettel), 0.35, 2.2);
            for (let i = 0; i < Math.max(1, zettel); i++) {
                const here = i === current;
                const [x, y] = spot(f, i);
                const s = f.cell * (here ? 0.5 : 0.39);
                // hangs from its pin and sways a little
                const turn = (noise(i + 2) - 0.5) * 0.16 + Math.sin(t * 0.9 + i * 1.7) * (here ? 0.05 : 0.018);
                const [cos, sin] = [Math.cos(turn), Math.sin(turn)];
                const light = here ? 1 : current >= 0 ? 0.36 : zettel === 0 ? 0.3 : 0.6;
                const put = (px, py, b, size = 1.5) => out.push([x + (px * cos - (py + 1) * sin) * s, y - s + (px * sin + (py + 1) * cos) * s, b, size]);
                const edge = Math.round(190 * dense * (here ? 1.5 : 1));
                for (let k = 0; k < edge; k++) {
                    const at = k / edge * 4;
                    const u = at % 1;
                    const [px, py] = at < 1 ? [mix(-0.78, 0.78, u), -1] : at < 2 ? [0.78, mix(-1, 1, u)] : at < 3 ? [mix(0.78, -0.78, u), 1] : [-0.78, mix(1, -1, u)];
                    put(px, py, light);
                }
                if (zettel > 0) for (let row = 0; row < 4; row++) {
                    const long = row === 0 ? 0.35 : 0.2 + 0.36 * noise(i * 7 + row);
                    const count = Math.round(34 * dense * (here ? 1.4 : 1));
                    for (let k = 0; k < count; k++) put(mix(-0.52, long, k / count), -0.5 + row * 0.38, light * (row === 0 ? 1 : 0.6), row === 0 ? 1.8 : 1.4);
                }
                out.push(...disc(x, y - s, f.cell * 0.028 + 1.5, Math.round(22 * dense) + 8, here ? 1 : 0.85 * light + 0.1));
            }
            return out;
        },
        orte: (w, h) => { const f = form(w, h); return Array.from({ length: zettel }, (_, i) => spot(f, i)); },
    }, 'zettelwand', []];
}

export const EINSTELLUNG = { pult, zettelwand };
