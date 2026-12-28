// The pictures of the leadership pages: a glass that runs out, a bin with its sheets, balls that pile up, an evening without work. A point is [x, y, brightness, size].
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
// the short version stands below the picture, phones have none
const room = (w, h) => h < 420 ? { l: 20, r: w - 20, t: 26, b: h - 26, low: true } : { l: 44, r: w - 48, t: 84, b: h - 150, low: false };
const line = ([ax, ay], [bx, by], count, light, spread = 0, size = 1.5) => Array.from({ length: count }, (_, i) => {
    const f = count < 2 ? 0 : i / (count - 1);
    return [mix(ax, bx, f) + (noise(i + ax) - 0.5) * spread, mix(ay, by, f) + (noise(i + by) - 0.5) * spread, light, size];
});

/* ---------- the time someone waits: sand runs from above to below ---------- */
// anteil: percent of the time an answer may take
export function sanduhr({ anteil }) {
    const gone = clamp(anteil / 100, 0, 1);
    const form = (w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) / 2, box.low ? 116 : 215);
        return { x: w / 2, y: (box.t + box.b) / 2, high, wide: high * 0.62 };
    };
    // half the width of the glass, u from the neck (0) to the end (1)
    const half = (f, u) => f.wide * (0.05 + 0.95 * Math.sin(Math.min(1, u * 1.12) * Math.PI / 2) ** 1.5);
    // filled part of one half: area grows with the height
    const level = share => Math.pow(clamp(share, 0, 1), 0.55);
    return [{
        kind: 'statistik', current: -1, lebendig: gone < 1,
        punkte(w, h, t = 0) {
            const f = form(w, h);
            const out = [];
            for (const side of [-1, 1]) {
                for (let i = 0; i < 420; i++) {
                    const u = i / 419;
                    const far = half(f, u);
                    out.push([f.x - far, f.y + side * u * f.high, 0.62, 1.6], [f.x + far, f.y + side * u * f.high, 0.62, 1.6]);
                }
                const end = f.y + side * f.high;
                out.push(...line([f.x - f.wide * 1.12, end], [f.x + f.wide * 1.12, end], 260, 0.95, 2.5, 1.9),
                    ...line([f.x - f.wide * 1.12, end + side * 7], [f.x + f.wide * 1.12, end + side * 7], 200, 0.5, 2, 1.6));
            }
            const [above, below] = [level(1 - gone) * 0.86, level(gone) * 0.8];
            // what is left, its surface sinks in the middle
            for (let i = 0, count = Math.round(2000 * (1 - gone)); i < count; i++) {
                const u = above * Math.sqrt(noise(i * 3 + 1));
                const across = (noise(i * 3 + 2) - 0.5) * 2;
                const dip = 0.1 * (1 - Math.abs(across)) * (u / Math.max(0.01, above)) ** 6;
                out.push([f.x + across * half(f, u) * 0.93, f.y - (u - dip * above) * f.high, 0.5 + 0.4 * noise(i + 9), 1.6]);
            }
            // what has run, a heap with a point
            for (let i = 0, count = Math.round(2300 * gone); i < count; i++) {
                const across = (noise(i * 5 + 3) - 0.5) * 2;
                const top = below * (1 - 0.42 * Math.abs(across));
                const u = 1 - top * noise(i * 5 + 4);
                out.push([f.x + across * half(f, u) * 0.93, f.y + u * f.high, 0.6 + 0.4 * noise(i + 5), 1.6]);
            }
            if (gone < 1) for (let i = 0; i < 90; i++) {
                const u = (noise(i + 21) + t * 0.55) % 1;
                out.push([f.x + (noise(i + 4) - 0.5) * 3.5, f.y + u * f.high * (1 - below * 0.9), 0.95, 1.6]);
            }
            return out;
        },
        orte: () => [],
    }, 'sanduhr', []];
}

/* ---------- the bin: a sheet per record, the one pointed at flies out ---------- */
export function blattkorb({ blaetter, current = -1 }) {
    const form = (w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) * 0.46, box.low ? 118 : 250);
        return { x: w / 2, t: box.b - high, b: box.b, high, wide: high * 0.46, roof: box.t };
    };
    const across = (f, u) => f.wide * mix(0.78, 1, u);
    // a sheet as a turned rectangle with lines of text
    function sheet(out, x, y, s, turn, light, count) {
        const [cos, sin] = [Math.cos(turn), Math.sin(turn)];
        const put = (px, py, b, size) => out.push([x + (px * cos - py * sin) * s, y + (px * sin + py * cos) * s, b, size]);
        for (let i = 0; i < count; i++) {
            const at = i / count * 4;
            const f = at % 1;
            const [px, py] = at < 1 ? [mix(-0.7, 0.7, f), -1] : at < 2 ? [0.7, mix(-1, 1, f)] : at < 3 ? [mix(0.7, -0.7, f), 1] : [-0.7, mix(1, -1, f)];
            put(px, py, light, 1.6);
        }
        for (let row = 0; row < 4; row++) for (let i = 0; i < count / 9; i++) put(mix(-0.45, row === 3 ? 0.1 : 0.45, i / (count / 9)), -0.55 + row * 0.36, light * 0.6, 1.4);
    }
    return [{
        kind: 'statistik', current: -1, lebendig: current >= 0,
        punkte(w, h, t = 0) {
            const f = form(w, h);
            const out = [];
            // the wire of the basket
            for (let k = 0; k <= 12; k++) for (let i = 0; i < 74; i++) {
                const u = i / 73;
                const far = across(f, 1 - u);
                out.push([f.x + Math.cos(Math.PI * k / 12) * far, f.t + u * f.high + Math.sin(Math.PI * k / 12) * far * 0.13, k % 12 ? 0.34 : 0.8, 1.5]);
            }
            for (const [u, light, count] of [[0, 1, 620], [0.5, 0.4, 260], [1, 0.7, 320]]) for (let i = 0; i < count; i++) {
                const angle = TAU * i / count;
                const far = across(f, 1 - u);
                out.push([f.x + Math.cos(angle) * far, f.t + u * f.high + Math.sin(angle) * far * 0.13, light * (Math.sin(angle) < 0 && u > 0 ? 0.4 : 1), u ? 1.5 : 1.8]);
            }
            const each = clamp(Math.floor(3000 / Math.max(1, blaetter)), 60, 260);
            const s = f.wide * 0.3;
            for (let k = 0; k < blaetter; k++) {
                if (k === current) continue;
                const lift = Math.floor(k / 5);
                sheet(out, f.x + ((k * 2 + lift) % 5 - 2 + (noise(k * 3 + 2) - 0.5) * 0.7) * f.wide * 0.23, f.b - f.high * (0.19 + 0.16 * lift) - noise(k * 7 + 8) * 10, s, (noise(k * 5 + 5) - 0.5) * 2.4,
                    current < 0 ? 0.62 : 0.3, Math.round(each * 0.7));
            }
            if (current >= 0) {
                const rise = f.t - (f.t - f.roof) * 0.5 + Math.sin(t * 1.4) * 5;
                sheet(out, f.x, rise, Math.min(s * 1.55, (f.t - f.roof) * 0.42), 0.12 * Math.sin(t * 0.9), 1, 620);
                for (let i = 0; i < 70; i++) out.push([f.x + (noise(i) - 0.5) * f.wide * 0.9, mix(f.t, rise, (noise(i + 3) + t * 0.2) % 1), 0.3, 1.4]);
            }
            return out;
        },
        orte: () => [],
    }, 'blattkorb', []];
}

/* ---------- what waits: a ball per reminder, piled up by the time it is late ---------- */
// baender: name and number per span, the longest wait last
export function rueckstand({ baender, current = -1 }) {
    const FULL = 72;
    const most = Math.max(1, ...baender.map(b => b[1]));
    const per = Math.max(1, Math.ceil(most / FULL));
    const balls = baender.map(b => Math.ceil(b[1] / per));
    const each = clamp(Math.floor(6200 / Math.max(1, balls.reduce((a, b) => a + b, 0))), 16, 460);
    const plan = (w, h) => {
        const box = room(w, h);
        const wide = (box.r - box.l) / baender.length;
        const ground = box.b - (box.low ? 62 : 20);
        const high = ground - box.t;
        // the largest balls that still fit
        const across = clamp(Math.ceil(Math.sqrt(Math.max(...balls, 1) * wide * 0.84 / high)), 1, 12);
        const r = wide * 0.84 / across / 2;
        return { wide, ground, across, r, x: k => box.l + wide * (k + 0.5) };
    };
    // rows shift by half a ball, each lies in the gap below
    const place = (p, k, i) => {
        const [row, left] = [Math.floor(i / p.across), i % p.across];
        const last = row === Math.floor((balls[k] - 1) / p.across) ? (balls[k] - 1) % p.across + 1 : p.across;
        const shift = p.across < 2 ? 0 : (row % 2 ? 0.25 : -0.25) * p.r;
        return [p.x(k) + (left - (last - 1) / 2) * 2 * p.r + shift, p.ground - p.r - row * p.r * (p.across < 2 ? 1.96 : 1.8)];
    };
    return [{
        kind: 'statistik', current, lebendig: false,
        punkte(w, h) {
            const p = plan(w, h);
            const out = [];
            baender.forEach((_, k) => {
                // the longer it waits, the brighter
                const light = current < 0 ? mix(0.34, 1, k / Math.max(1, baender.length - 1)) : k === current ? 1 : 0.24;
                out.push(...line([p.x(k) - p.wide * 0.42, p.ground + 4], [p.x(k) + p.wide * 0.42, p.ground + 4], Math.round(p.wide * 0.9), light * 0.6, 0, 1.4));
                for (let i = 0; i < balls[k]; i++) {
                    const [x, y] = place(p, k, i);
                    for (let n = 0; n < each; n++) {
                        const angle = TAU * noise(n * 3 + i + k * 17);
                        const far = n % 3 ? 0.93 : 0.9 * Math.sqrt(noise(n * 5 + i));
                        const [dx, dy] = [Math.cos(angle) * far, Math.sin(angle) * far];
                        out.push([x + dx * p.r * 0.92, y + dy * p.r * 0.92, light * clamp(0.6 - 0.24 * dx - 0.42 * dy, 0.16, 1), 1.6]);
                    }
                }
            });
            return out;
        },
        orte(w, h) {
            const p = plan(w, h);
            const below = h < 420 ? 28 : 38;
            return [...baender.map((_, k) => [p.x(k), p.ground + 10]), ...baender.map((_, k) => [p.x(k), p.ground + below]), [(p.x(2) + p.x(baender.length - 1)) / 2, p.ground + 56]];
        },
    }, 'rueckstand', [...baender.map(([, count]) => ({ side: 'u wert', value: String(count), text: '' })), ...baender.map(([text]) => ({ side: 'u grau', text })), { side: 'u', text: 'überfällig' }]];
}

/* ---------- nothing to decide: the sun over the sea, a palm, slow waves ---------- */
export function feierabend() {
    const form = (w, h) => {
        const box = room(w, h);
        const sea = mix(box.t, box.b, 0.66);
        return { box, sea, x: w * 0.56, r: Math.min((box.r - box.l) * 0.24, (sea - box.t) * 0.62) };
    };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { box, sea, x, r } = form(w, h);
            const out = [];
            // half a sun behind the line, cut by thin clouds
            for (let i = 0; i < 2300; i++) {
                const angle = Math.PI * noise(i * 2 + 1);
                const far = r * Math.sqrt(noise(i * 2 + 2));
                const y = Math.sin(angle) * far;
                if (y < r * 0.5 && Math.floor(y / (r * 0.085)) % 2) continue;
                out.push([x - Math.cos(angle) * far, sea - y, 0.6 + 0.4 * y / r, 1.7]);
            }
            for (let k = 0; k < 13; k++) for (let i = 0; i < 26; i++) {
                const angle = Math.PI * (k + 0.5) / 13;
                const far = r * (1.16 + 0.34 * i / 25 + 0.04 * Math.sin(t * 1.2 + k));
                out.push([x - Math.cos(angle) * far, sea - Math.sin(angle) * far, 0.55 * (1 - i / 32), 1.5]);
            }
            const deep = box.b - sea;
            for (let row = 0; row < 9; row++) {
                const u = (row + 0.6) / 9;
                const count = 210;
                for (let i = 0; i < count; i++) {
                    const px = mix(box.l, box.r, i / (count - 1));
                    const near = Math.max(0, 1 - Math.abs(px - x) / (r * (0.35 + u)));
                    out.push([px, sea + u * deep + Math.sin(px * 0.028 * (1.5 - u) + t * (0.7 + 0.5 * u) + row * 1.7) * (1.5 + 5 * u), 0.2 + 0.75 * near, 1.5]);
                }
            }
            // the palm stands on the left and leans to the light
            const [px, py] = [mix(box.l, box.r, 0.16), box.b - deep * 0.12];
            const tall = (py - box.t) * 0.8;
            const top = [px + tall * 0.2, py - tall];
            const stem = u => [px + tall * 0.2 * u * u, py - tall * u];
            for (let i = 0; i < 520; i++) {
                const u = i / 519;
                const [sx, sy] = stem(u);
                out.push([sx + (noise(i) - 0.5) * mix(tall * 0.055, tall * 0.028, u), sy, 0.7 + 0.3 * noise(i + 7), 1.6]);
            }
            const sway = Math.sin(t * 0.8) * 0.04;
            [-2.95, -2.45, -1.9, -1.2, -0.65, -0.12, 0.35].forEach((angle, k) => {
                const reach = tall * (k === 6 ? 0.34 : 0.43);
                for (let i = 0; i < 170; i++) {
                    const u = i / 169;
                    const ax = top[0] + Math.cos(angle + sway) * reach * u;
                    const ay = top[1] + Math.sin(angle + sway) * reach * u + reach * 0.62 * u * u;
                    out.push([ax, ay, 0.95, 1.6]);
                    if (i % 3 === 0) for (let j = 1; j < 5; j++) out.push([ax + (noise(i + j) - 0.5) * 3, ay + j * reach * 0.05 * Math.sin(Math.PI * u), 0.55, 1.4]);
                }
            });
            return out;
        },
        orte: () => [],
    }, 'feierabend', []];
}

export const LEITUNG = { sanduhr, blattkorb, rueckstand, feierabend };
