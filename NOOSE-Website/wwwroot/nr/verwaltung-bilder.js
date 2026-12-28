// The pictures of the Administration: pigeonholes with what waits, a scale, the dome of the parliament. A point is [x, y, brightness, size].
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const smooth = v => { const t = clamp(v, 0, 1); return t * t * (3 - 2 * t); };
// phones have no short version below the picture
const room = (w, h) => h < 420 ? { l: 20, r: w - 20, t: 18, b: h - 20, low: true } : { l: 60, r: w - 60, t: 90, b: h - 140, low: false };
const line = (out, [ax, ay], [bx, by], count, light, size = 1.5) => {
    for (let i = 0; i < count; i++) {
        const f = count < 2 ? 0 : i / (count - 1);
        out.push([mix(ax, bx, f), mix(ay, by, f), light, size]);
    }
};
const frame = (out, x, y, wide, high, count, light, size) => {
    const [across, down] = [Math.round(count * wide / (wide + high) / 2), Math.round(count * high / (wide + high) / 2)];
    line(out, [x, y], [x + wide, y], across, light, size);
    line(out, [x, y + high], [x + wide, y + high], across, light, size);
    line(out, [x, y], [x, y + high], down, light, size);
    line(out, [x + wide, y], [x + wide, y + high], down, light, size);
};

/* ---------- a shelf of holes, one per section, a sheet for each open item ---------- */
export function faecher({ zahlen, current = -1 }) {
    const SHEETS = 9;
    const count = Math.max(1, zahlen.length);
    const plan = (w, h) => {
        const box = room(w, h);
        const columns = count < 3 ? count : count < 5 ? 2 : 3;
        const rows = Math.ceil(count / columns);
        const wide = Math.min((box.r - box.l) / columns, (box.b - box.t) / rows / 0.66, 230);
        const high = wide * 0.66;
        return { columns, wide, high, x: w / 2 - wide * columns / 2, y: (box.t + box.b) / 2 - high * rows / 2, rows };
    };
    return [{
        kind: 'statistik', current, lebendig: current >= 0,
        punkte(w, h, t = 0) {
            const p = plan(w, h);
            const out = [];
            const [wood, dense] = [Math.round(3000 / (p.columns * p.rows)), clamp(Math.floor(2600 / Math.max(1, zahlen.reduce((a, b) => a + Math.min(b, SHEETS), 0))), 40, 190)];
            for (let k = 0; k < p.columns * p.rows; k++) {
                const [x, y] = [p.x + (k % p.columns) * p.wide, p.y + Math.floor(k / p.columns) * p.high];
                const on = k === current;
                frame(out, x, y, p.wide, p.high, wood * 0.62, on ? 1 : 0.42, on ? 1.9 : 1.5);
                // the back of the hole
                const inset = p.wide * 0.09;
                frame(out, x + inset, y + inset * 0.6, p.wide - 2 * inset, p.high - 1.5 * inset, wood * 0.3, on ? 0.4 : 0.18, 1.4);
                for (let s = 0; s < Math.min(zahlen[k] ?? 0, SHEETS); s++) {
                    const pull = on ? p.wide * 0.05 * (1 + Math.sin(t * 1.6 + s * 0.7)) : 0;
                    const base = y + p.high * 0.9 - s * p.high * 0.075;
                    const [left, right] = [x + p.wide * (0.12 + 0.05 * noise(k * 11 + s)) - pull, x + p.wide * (0.84 + 0.05 * noise(k * 13 + s + 5)) + pull];
                    const lean = (noise(k * 7 + s) - 0.5) * p.high * 0.035;
                    line(out, [left, base - lean], [right, base + lean], dense, on ? 1 : current < 0 ? 0.82 : 0.4, on ? 1.9 : 1.6);
                    line(out, [left, base - lean + p.high * 0.028], [right, base + lean + p.high * 0.028], Math.round(dense * 0.5), on ? 0.6 : 0.26, 1.4);
                }
            }
            return out;
        },
        orte: () => [],
    }, 'faecher', []];
}

/* ---------- the scale: it swings while a proceeding runs ---------- */
export function waage({ stand }) {
    const lean = { ruht: 0, leicht: -0.24, schwer: 0.24 }[stand];
    return [{
        kind: 'statistik', current: -1, lebendig: lean === undefined,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            const high = Math.min(box.b - box.t, (box.r - box.l) * 0.95, 520);
            const [cx, top, foot] = [w / 2, (box.t + box.b - high) / 2 + high * 0.08, (box.t + box.b + high) / 2];
            const arm = high * 0.42;
            const tilt = lean ?? Math.sin(t * 0.8 + 0.7) * 0.17;
            const out = [];
            // post, foot and knob
            for (const side of [-1, 1]) line(out, [cx + side * high * 0.012, top], [cx + side * high * 0.02, foot - high * 0.06], 320, 0.8, 1.7);
            for (const [y, wide, light] of [[foot - high * 0.06, 0.1, 0.7], [foot - high * 0.03, 0.17, 0.85], [foot, 0.24, 1]])
                line(out, [cx - high * wide, y], [cx + high * wide, y], Math.round(high * wide * 2), light, 1.9);
            for (let i = 0; i < 120; i++) out.push([cx + Math.cos(TAU * i / 120) * high * 0.03, top + Math.sin(TAU * i / 120) * high * 0.03, 1, 1.8]);
            const ends = [-1, 1].map(side => [cx + side * Math.cos(tilt) * arm, top + side * Math.sin(tilt) * arm]);
            line(out, [ends[0][0], ends[0][1] - 2], [ends[1][0], ends[1][1] - 2], 460, 1, 2);
            line(out, [ends[0][0], ends[0][1] + 4], [ends[1][0], ends[1][1] + 4], 320, 0.55);
            ends.forEach(([x, y], side) => {
                const [wide, drop] = [high * 0.17, high * 0.36];
                const sway = lean === undefined ? Math.sin(t * 1.1 + side * 2) * high * 0.012 : 0;
                const [px, py] = [x + sway, y + drop];
                for (const edge of [-1, 0.15, 1]) line(out, [x, y], [px + edge * wide, py], 110, 0.42, 1.4);
                // rim and bowl
                for (let i = 0; i < 260; i++) out.push([px + Math.cos(TAU * i / 260) * wide, py + Math.sin(TAU * i / 260) * wide * 0.14, 0.95, 1.8]);
                for (let i = 0; i < 520; i++) {
                    const [angle, deep] = [Math.PI * noise(i * 3 + side), Math.sqrt(noise(i * 5 + side + 2))];
                    out.push([px + Math.cos(angle) * wide * deep, py + Math.sin(angle) * wide * 0.42 * deep, 0.3 + 0.5 * deep, 1.5]);
                }
            });
            // the weight that decided it, a heavy stone or a feather
            if (stand === 'schwer') {
                const [x, y] = ends[1];
                const r = high * 0.075;
                for (let i = 0; i < 900; i++) {
                    const [a, far] = [TAU * noise(i * 2), Math.sqrt(noise(i * 7 + 1)) * r];
                    out.push([x + Math.cos(a) * far, y + high * 0.36 - r * 0.8 + Math.sin(a) * far, 0.55 + 0.45 * noise(i), 1.8]);
                }
            }
            if (stand === 'leicht') {
                const [x, y] = [ends[1][0], ends[1][1] + high * 0.33];
                for (let i = 0; i < 260; i++) {
                    const u = i / 259;
                    const barb = Math.sin(u * Math.PI) * high * 0.03 * (noise(i) * 2 - 1);
                    out.push([x + (u - 0.5) * high * 0.18 + barb * 0.4, y - Math.sin(u * 2.4) * high * 0.05 + barb, 0.95, 1.5]);
                }
            }
            return out;
        },
        orte: () => [],
    }, 'waage', []];
}

/* ---------- the parliament: its columns fill up while the time for an answer runs out ---------- */
export function kuppel({ anteil, fertig }) {
    const COLUMNS = 8;
    const share = clamp(anteil / 100, 0, 1);
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            const wide = Math.min(box.r - box.l, (box.b - box.t) * 1.14, 640);
            const high = wide * 0.87;
            const [cx, foot] = [w / 2, (box.t + box.b + high) / 2];
            const out = [];
            // steps
            for (let k = 0; k < 4; k++) line(out, [cx - wide * (0.5 - k * 0.025), foot - k * wide * 0.018], [cx + wide * (0.5 - k * 0.025), foot - k * wide * 0.018], 230, 0.5 + k * 0.1, 1.6);
            const [ground, roof] = [foot - wide * 0.075, foot - wide * 0.33];
            for (let k = 0; k < COLUMNS; k++) {
                const x = cx + wide * 0.4 * (k / (COLUMNS - 1) * 2 - 1);
                // one after the other from the left
                const full = smooth(share * COLUMNS - k);
                for (const edge of [-1, -0.35, 0.35, 1]) line(out, [x + edge * wide * 0.016, ground], [x + edge * wide * 0.014, roof], 44, 0.34, 1.4);
                for (let i = 0, count = Math.round(140 * full); i < count; i++)
                    out.push([x + (noise(i + k * 31) - 0.5) * wide * 0.034, mix(ground, roof, full * noise(i * 3 + k)), 0.65 + 0.35 * noise(i), 1.7]);
                line(out, [x - wide * 0.026, roof], [x + wide * 0.026, roof], 26, 0.8, 1.7);
                line(out, [x - wide * 0.026, ground], [x + wide * 0.026, ground], 26, 0.8, 1.7);
            }
            // beam above the columns
            for (const [y, light] of [[roof - wide * 0.012, 0.95], [roof - wide * 0.05, 0.6], [roof - wide * 0.062, 0.95]])
                line(out, [cx - wide * 0.45, y], [cx + wide * 0.45, y], 300, light, 1.7);
            // drum with windows
            const [drum, top] = [roof - wide * 0.062, roof - wide * 0.13];
            for (const side of [-1, 1]) line(out, [cx + side * wide * 0.25, drum], [cx + side * wide * 0.25, top], 60, 0.7, 1.6);
            for (let k = 0; k < 9; k++) line(out, [cx + (k - 4) * wide * 0.052, drum - wide * 0.012], [cx + (k - 4) * wide * 0.052, top + wide * 0.012], 30, 0.7, 2);
            line(out, [cx - wide * 0.27, top], [cx + wide * 0.27, top], 280, 0.95, 1.8);
            // the dome turns slowly
            const [r, rise] = [wide * 0.24, wide * 0.25];
            for (let k = 0; k < 14; k++) {
                const turn = Math.cos(TAU * k / 28 + (t * 0.05) % (TAU / 28));
                for (let i = 0; i < 54; i++) {
                    const angle = i / 53 * Math.PI / 2;
                    out.push([cx + turn * Math.cos(angle) * r, top - Math.sin(angle) * rise, 0.3 + 0.35 * Math.abs(turn), 1.5]);
                }
            }
            for (let i = 0; i < 340; i++) { const a = Math.PI * i / 339; out.push([cx + Math.cos(a) * r, top - Math.sin(a) * rise, 1, 1.8]); }
            // lantern and pole
            const crown = top - rise;
            frame(out, cx - wide * 0.022, crown - wide * 0.04, wide * 0.044, wide * 0.04, 120, 0.9, 1.6);
            line(out, [cx, crown - wide * 0.04], [cx, crown - wide * 0.15], 70, 0.8, 1.6);
            if (fertig) for (let i = 0; i < 420; i++) {
                const [u, v] = [noise(i * 3), noise(i * 5 + 1)];
                out.push([cx + u * wide * 0.13, crown - wide * 0.15 + v * wide * 0.065 + Math.sin(u * 6 - t * 2.6) * wide * 0.008 * u, 0.7 + 0.3 * Math.sin(u * 6 - t * 2.6), 1.6]);
            }
            return out;
        },
        orte: () => [],
    }, 'kuppel', []];
}

export const VERWALTUNG = { faecher, waage, kuppel };
