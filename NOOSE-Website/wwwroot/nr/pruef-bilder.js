// The pictures of the tests and the radio plan: the way through the questions, a corrected sheet, a sandglass, the dial. A point is [x, y, brightness, size].
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
// phones have a low stage and no short version below the picture
const room = (w, h) => h < 420 ? { l: 24, r: w - 24, t: 24, b: h - 82, low: true } : { l: 56, r: w - 60, t: 70, b: h - 150, low: false };

const disc = (x, y, radius, count, light, size = 1.6) => Array.from({ length: count }, (_, i) => {
    const far = radius * Math.sqrt((i + 0.5) / count);
    return [x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, light, size];
});
const circle = (x, y, radius, count, light, size = 1.5) => Array.from({ length: count }, (_, i) => {
    const angle = TAU * i / count;
    return [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius, light, size];
});
const line = ([ax, ay], [bx, by], count, light, size = 1.4) => Array.from({ length: count }, (_, i) => {
    const f = count < 2 ? 0 : i / (count - 1);
    return [mix(ax, bx, f), mix(ay, by, f), light, size];
});

/* ---------- the way through the questions: it winds down row by row ---------- */
// stand per knot: 1 answered, 2 marked, 3 both
export function fragenweg({ stand, current = -1, fertig, wort = 'beantwortet', ruhe = false }) {
    const n = Math.max(1, stand.length);
    const form = (w, h) => {
        const box = room(w, h);
        const [wide, high] = [box.r - box.l, box.b - box.t];
        const cols = clamp(Math.ceil(Math.sqrt(n * wide / high)), Math.min(n, 3), n);
        const rows = Math.ceil(n / cols);
        const dx = Math.min(wide / cols, 120);
        const dy = Math.min(high / rows, 110);
        return { cols, rows, dx, dy, x: (box.l + box.r) / 2, y: (box.t + box.b) / 2, r: clamp(Math.min(dx, dy) * 0.2, 3.5, 15) };
    };
    const spot = (i, f) => {
        const row = Math.floor(i / f.cols);
        const inRow = i % f.cols;
        const across = row % 2 ? f.cols - 1 - inRow : inRow;
        return [f.x + (across - (f.cols - 1) / 2) * f.dx, f.y + (row - (f.rows - 1) / 2) * f.dy];
    };
    return [{
        // nothing moves beside someone who is thinking
        kind: 'statistik', current, ruhig: ruhe,
        punkte(w, h) {
            const f = form(w, h);
            const out = [];
            const each = clamp(Math.floor(3200 / n), 22, 130);
            for (let i = 0; i < stand.length; i++) {
                const [x, y] = spot(i, f);
                if (i) {
                    const [px, py] = spot(i - 1, f);
                    const long = Math.hypot(x - px, y - py) || 1;
                    const [ux, uy] = [(x - px) / long * (f.r + 4), (y - py) / long * (f.r + 4)];
                    out.push(...line([px + ux, py + uy], [x - ux, y - uy], clamp(Math.floor(900 / n), 5, 22), 0.32, 1.3));
                }
                const [done, marked] = [stand[i] & 1, stand[i] & 2];
                const light = i === current ? 1 : done ? 0.82 : 0.5;
                out.push(...(done ? disc(x, y, f.r, each, light, 1.7) : circle(x, y, f.r, Math.ceil(each * 0.55), light)));
                // a flag above what one wants to see again
                if (marked) out.push(...line([x + f.r * 0.8, y - f.r * 0.8], [x + f.r * 0.8, y - f.r * 2.3], 12, 1, 1.7), ...disc(x + f.r * 1.15, y - f.r * 2.1, f.r * 0.42, 18, 1, 1.7));
                if (i === current) out.push(...circle(x, y, f.r + 7, 70, 1, 1.8), ...circle(x, y, f.r + 12, 60, 0.45));
            }
            return out;
        },
        orte: (w, h) => { const f = form(w, h); return [[w / 2, Math.min(h - (h < 420 ? 74 : 92), f.y + f.rows / 2 * f.dy + (h < 420 ? 0 : 14))]]; },
    }, 'fragenweg', [{ side: 'u wert gross', value: `${fertig} von ${stand.length}`, text: wort }]];
}

/* ---------- a corrected sheet: an arc per question around the reached sum ---------- */
// stand per question: r right, t partly, f wrong, o without points yet, n counts for nothing
export function testbogen({ stand, current = -1, wert, text }) {
    const n = Math.max(1, stand.length);
    const step = TAU / n;
    const gap = Math.min(step * 0.22, 0.07);
    const from = i => -Math.PI / 2 + step * i + gap / 2;
    const long = step - gap;
    const form = (w, h) => {
        const low = h < 420;
        const r = Math.min(w * (low ? 0.4 : 0.38), h * (low ? 0.4 : 0.36));
        return { x: w / 2, y: h * (low ? 0.48 : 0.47), r, thick: r * 0.17 };
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const f = form(w, h);
            const out = [];
            const each = clamp(Math.floor(5600 / n), 40, 620);
            const put = (angle, far, light, size) => out.push([f.x + Math.cos(angle) * far, f.y + Math.sin(angle) * far, light, size]);
            for (let i = 0; i < stand.length; i++) {
                const start = from(i);
                const here = i === current;
                const [inner, outer] = [f.r - f.thick / 2, f.r + f.thick / 2];
                // the filled part of the arc, the rest is its outline
                const full = { r: 1, t: 0.5 }[stand[i]] ?? 0;
                for (let k = 0; k < each * full; k++) put(start + long * full * noise(i * 977 + k), mix(inner, outer, noise(i * 491 + k + 0.5)), 0.45 + 0.5 * noise(k), 1.8);
                if (full < 1 && stand[i] !== 'n') {
                    const line = Math.max(6, Math.floor(each * 0.16));
                    for (let k = 0; k < line; k++) for (const far of [inner, outer]) put(start + long * k / (line - 1), far, 0.55, 1.5);
                    for (let k = 0; k < 7; k++) for (const at of [start, start + long]) put(at, mix(inner, outer, k / 6), 0.55, 1.5);
                }
                if (stand[i] === 'n') for (let k = 0; k < 14; k++) put(start + long * k / 13, f.r, 0.35, 1.5);
                // what waits for points carries a bright knot outside the ring
                if (stand[i] === 'o') out.push(...disc(f.x + Math.cos(start + long / 2) * (outer + f.r * 0.12), f.y + Math.sin(start + long / 2) * (outer + f.r * 0.12), clamp(f.r * long * 0.14, 3, f.r * 0.05), 90, 1, 1.9));
                if (here) for (let k = 0; k < 90; k++) for (const far of [inner - 6, outer + 6]) put(start - gap / 4 + (long + gap / 2) * k / 89, far, 1, 1.9);
            }
            return out;
        },
        orte: (w, h) => { const f = form(w, h); return [[f.x, f.y]]; },
        treffer(x, y, w, h) {
            const f = form(w, h);
            if (Math.abs(Math.hypot(x - f.x, y - f.y) - f.r) > f.thick) return -1;
            return Math.floor(((Math.atan2(y - f.y, x - f.x) + Math.PI / 2 + TAU) % TAU) / step) % stand.length;
        },
    }, 'testbogen', [{ side: 'mittig wert gross summe-wort', value: wert, text }]];
}

/* ---------- a sandglass: the minutes wait above ---------- */
export function sanduhr({ minuten }) {
    const glass = (w, h) => { const box = room(w, h); const high = Math.min(box.b - box.t, 420); return { x: w / 2, y: (box.t + box.b) / 2, high, wide: high * 0.56 }; };
    // half the width at a height from -1 to 1
    const half = (v, g) => g.wide / 2 * (0.06 + 0.94 * Math.pow(Math.abs(v), 0.75));
    return [{
        kind: 'statistik', current: -1,
        punkte(w, h) {
            const g = glass(w, h);
            const out = [];
            for (let i = 0; i < 520; i++) {
                const v = i / 519 * 2 - 1;
                for (const side of [-1, 1]) out.push([g.x + side * half(v, g), g.y + v * g.high / 2, 0.6, 1.5]);
            }
            for (const v of [-1, 1]) out.push(...line([g.x - g.wide * 0.58, g.y + v * g.high / 2], [g.x + g.wide * 0.58, g.y + v * g.high / 2], 150, 0.85, 1.8));
            for (let i = 0; i < 1300; i++) {
                const v = -0.06 - 0.62 * Math.sqrt(noise(i + 0.3));
                out.push([g.x + (noise(i + 0.7) * 2 - 1) * (half(v, g) - 6), g.y + v * g.high / 2, 0.45 + 0.45 * noise(i), 1.6]);
            }
            return out;
        },
        orte: (w, h) => { const g = glass(w, h); return [[g.x, g.y + g.high / 2]]; },
    }, 'sanduhr', [{ side: 'u wert gross', value: String(minuten), text: minuten === 1 ? 'Minute' : 'Minuten' }]];
}

/* ---------- the dial: a mark per frequency, the needle on one, waves around it ---------- */
export function skala({ marken, stelle, wert, name }) {
    const FROM = Math.PI * 0.8;
    const SPAN = Math.PI * 1.4;
    const angle = place => FROM + SPAN * place / 1000;
    const form = (w, h) => {
        const low = h < 420;
        const r = Math.min(w * (low ? 0.36 : 0.4), h * (low ? 0.4 : 0.42));
        return { x: w / 2, y: h * (low ? 0.52 : 0.53), r };
    };
    const at = (f, a, far) => [f.x + Math.cos(a) * far, f.y + Math.sin(a) * far];
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const f = form(w, h);
            const out = [];
            // the ring with its fine steps
            for (let i = 0; i <= 420; i++) out.push([...at(f, angle(i / 420 * 1000), f.r), 0.42, 1.5]);
            for (let i = 0; i <= 50; i++) out.push(...line(at(f, angle(i * 20), f.r - (i % 5 ? 6 : 12)), at(f, angle(i * 20), f.r), i % 5 ? 4 : 8, 0.3, 1.3));
            for (const mark of marken) {
                const here = mark === stelle;
                out.push(...line(at(f, angle(mark), f.r + 5), at(f, angle(mark), f.r + (here ? 26 : 15)), here ? 30 : 12, here ? 1 : 0.7, here ? 2 : 1.6));
            }
            if (stelle < 0) return out;
            const a = angle(stelle);
            out.push(...line(at(f, a, f.r * 0.58), at(f, a, f.r - 4), 150, 1, 1.9), ...disc(...at(f, a, f.r - 4), 7, 90, 1, 1.8));
            // waves leave the needle along the ring
            for (let k = 0; k < 4; k++) {
                const far = (t * 0.22 + k / 4) % 1;
                const wide = 0.12 + far * 0.5;
                const count = 60;
                for (let i = 0; i < count; i++) {
                    const b = a + (i / (count - 1) - 0.5) * 2 * wide * 0.6;
                    out.push([...at(f, b, f.r * (0.62 + 0.36 * far)), (1 - far) * 0.75, 1.5]);
                }
            }
            return out;
        },
        orte: (w, h) => { const f = form(w, h); return [[f.x, f.y]]; },
    }, 'skala', [{ side: 'mittig wert gross', value: wert, text: name }]];
}

export const PRUEFUNG = { fragenweg, testbogen, sanduhr, skala };
