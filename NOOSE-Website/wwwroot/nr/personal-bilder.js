// The pictures of the personnel pages: the stairs of ranks, the house as a tree, the race for points. A point is [x, y, brightness, size].
import { profile } from './gesicht.js';
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const zahl = n => n.toLocaleString('de-DE');
// brightness of part k while one is chosen
const lit = (current, k, all = 0.8, rest = 0.24) => current < 0 ? all : k === current ? 1 : rest;
// the short version stands below the picture, phones have none
const room = (w, h) => h < 420 ? { l: 20, r: w - 20, t: 40, b: h - 24, low: true } : { l: 44, r: w - 48, t: 84, b: h - 170, low: false };

const disc = (x, y, radius, count, light, size = 1.6) => Array.from({ length: count }, (_, i) => {
    const far = radius * Math.sqrt((i + 0.5) / count);
    return [x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, light, size];
});
const circle = (x, y, radius, count, light, size = 1.5) => Array.from({ length: count }, (_, i) => {
    const angle = TAU * i / count;
    return [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius, light, size];
});
const line = ([ax, ay], [bx, by], count, light, spread = 0, size = 1.4) => Array.from({ length: count }, (_, i) => {
    const f = count < 2 ? 0 : i / (count - 1);
    return [mix(ax, bx, f) + (noise(i + ax) - 0.5) * spread, mix(ay, by, f) + (noise(i + by) - 0.5) * spread, light, size];
});
const block = (l, t, r, b, count, light, size = 1.6) => Array.from({ length: count }, (_, i) =>
    [mix(l, r, noise(i * 2 + l)), mix(t, b, noise(i * 2 + 1 + t)), light * (0.78 + 0.22 * noise(i + 5)), size]);

// a head facing left, one hair style per place so runners can be told apart
const HAIR = ['kurz', 'tolle', 'bob', 'locken', 'zopf', 'stacheln', 'dutt', 'lang'];
const faces = new Map();
function face(k) {
    const hair = HAIR[k % HAIR.length];
    if (!faces.has(hair)) {
        const path = profile({ haar: hair });
        const lengths = [0];
        for (let i = 1; i < path.length; i++) lengths.push(lengths[i - 1] + Math.hypot(path[i][0] - path[i - 1][0], path[i][1] - path[i - 1][1]));
        faces.set(hair, { path, lengths });
    }
    return faces.get(hair);
}
// turn: 1 looks left, -1 looks right; the shoulders end at reach
function head(k, x, y, s, count, light, turn = -1, reach = 0.62) {
    const { path, lengths } = face(k);
    const out = [];
    let j = 1;
    for (let i = 0; i < count; i++) {
        const at = i / count * lengths.at(-1);
        while (j < path.length - 1 && lengths[j] < at) j++;
        const [a, b, f] = [path[j - 1], path[j], (at - lengths[j - 1]) / (lengths[j] - lengths[j - 1] || 1)];
        const across = mix(a[0], b[0], f);
        if (Math.abs(across) < reach) out.push([x + turn * across * s, y + mix(a[1], b[1], f) * s, light, 1.6]);
    }
    return out;
}

/* ---------- the stairs of ranks, a dot climbs from one to the other ---------- */
export function aufstieg({ stufen, von, nach, name }) {
    const step = (k, w, h) => {
        const box = room(w, h);
        const wide = (box.r - box.l) / stufen;
        return { l: box.l + (k - 1) * wide, r: box.l + k * wide, y: mix(box.b, box.t + 60, (k - 1) / (stufen - 1)), b: box.b, wide };
    };
    const from = Math.max(1, von || 1);
    const inside = k => k >= Math.min(from, nach) && k <= Math.max(from, nach);
    const dot = (w, h) => { const s = step(nach, w, h); return [(s.l + s.r) / 2, s.y - 22]; };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            for (let k = 1; k <= stufen; k++) {
                const s = step(k, w, h);
                const light = k === nach ? 1 : inside(k) ? 0.7 : 0.3;
                out.push(...line([s.l, s.y], [s.r, s.y], 60, light, 1.5, 1.8));
                if (k > 1) out.push(...line([s.l, s.y], [s.l, step(k - 1, w, h).y], 26, light * 0.8, 1));
                out.push(...block(s.l + 2, s.y + 4, s.r - 2, s.b + 10, k === nach ? 260 : 90, light * 0.42, 1.4));
            }
            const [x, y] = dot(w, h);
            const a = step(from, w, h);
            // the leap
            if (von && from !== nach) for (let i = 0; i < 90; i++) {
                const f = i / 89;
                const [ax, ay] = [(a.l + a.r) / 2, a.y - 14];
                out.push([mix(ax, x, f), mix(ay, y, f) - Math.sin(Math.PI * f) * 54, 0.25 + 0.6 * f, 1.6]);
            }
            const bob = Math.sin(t * 2) * 2.5;
            return [...out, ...disc(x, y + bob, 12, 220, 1, 1.8)];
        },
        orte: (w, h) => { const [x, y] = dot(w, h); return [[x, y - 8]]; },
    }, 'aufstieg', [{ side: 'o', text: name }]];
}

/* ---------- a wall of modules, finished ones are filled ---------- */
export function bausteine({ fertig, current = -1 }) {
    const n = fertig.length;
    const cell = (i, w, h) => {
        const box = room(w, h);
        if (h < 420) box.b -= 56;
        const cols = Math.max(1, Math.min(n, Math.ceil(Math.sqrt(n * (box.r - box.l) / (box.b - box.t) * 0.55))));
        const rows = Math.ceil(n / cols);
        const cw = Math.min((box.r - box.l) / cols, 170);
        const ch = Math.min((box.b - box.t) / rows, cw * 0.56);
        const row = Math.floor(i / cols);
        const inRow = row === rows - 1 ? n - row * cols : cols;
        const x = w / 2 + (i % cols - (inRow - 1) / 2) * cw;
        // built from the ground up
        const y = (box.t + box.b) / 2 + (rows / 2 - row - 0.5) * ch;
        return { l: x - cw / 2 + 5, r: x + cw / 2 - 5, t: y - ch / 2 + 5, b: y + ch / 2 - 5 };
    };
    const done = fertig.filter(Boolean).length;
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const out = [];
            const each = clamp(Math.floor(4200 / n), 60, 420);
            fertig.forEach((full, i) => {
                const c = cell(i, w, h);
                const light = lit(current, i, full ? 0.85 : 0.5, 0.28);
                const edge = Math.max(24, Math.floor(each * 0.4));
                const corners = [[c.l, c.t], [c.r, c.t], [c.r, c.b], [c.l, c.b], [c.l, c.t]];
                for (let k = 0; k < 4; k++) out.push(...line(corners[k], corners[k + 1], Math.floor(edge / 4), light));
                if (full) out.push(...block(c.l, c.t, c.r, c.b, each - edge, light));
            });
            return out;
        },
        orte: (w, h) => [[w / 2, cell(0, w, h).b + (h < 420 ? 2 : 16)]],
        treffer: (x, y, w, h) => fertig.findIndex((_, i) => { const c = cell(i, w, h); return x > c.l && x < c.r && y > c.t && y < c.b; }),
    }, 'bausteine', [{ side: 'u wert gross', value: `${done} von ${n}`, text: 'geschafft' }]];
}

/* ---------- grades over time, one is on top ---------- */
const WORTE = ['', 'sehr gut', 'gut', 'befriedigend', 'mangelhaft', 'ungenügend'];
export function noten({ noten: werte, current = -1 }) {
    const n = werte.length;
    const spot = (i, w, h) => {
        const box = room(w, h);
        const span = Math.min(box.r - box.l, 130 * Math.max(1, n - 1));
        return [w / 2 + (n === 1 ? 0 : (i / (n - 1) - 0.5) * span), mix(box.t + 40, box.b - 20, (werte[i] - 1) / 4)];
    };
    const shown = current < 0 ? n - 1 : current;
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const box = room(w, h);
            const out = [];
            for (let g = 1; g <= 5; g++) { const y = mix(box.t + 40, box.b - 20, (g - 1) / 4); out.push(...line([box.l, y], [box.r, y], 110, 0.16)); }
            for (let i = 1; i < n; i++) out.push(...line(spot(i - 1, w, h), spot(i, w, h), 90, 0.5, 2));
            werte.forEach((_, i) => { const [x, y] = spot(i, w, h); out.push(...disc(x, y, i === shown ? 15 : 8, i === shown ? 260 : 90, i === shown ? 1 : 0.65, 1.7)); });
            return out;
        },
        orte: (w, h) => [spot(shown, w, h)],
        treffer: (x, y, w, h) => { const i = werte.findIndex((_, k) => { const [sx, sy] = spot(k, w, h); return Math.hypot(sx - x, sy - y) < 24; }); return i < 0 ? -1 : n - 1 - i; },
    }, 'noten', [{ side: 'o', text: WORTE[werte[shown]] ?? '' }]];
}

/* ---------- a vessel with what is left ---------- */
export function vorrat({ rest }) {
    const vessel = (w, h) => { const box = room(w, h); const high = Math.min(box.b - box.t, 420); const wide = high * 0.62; return { x: w / 2, wide, t: (box.t + box.b - high) / 2, b: (box.t + box.b + high) / 2 }; };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { x, wide, t: top, b } = vessel(w, h);
            const half = y => wide / 2 * mix(0.82, 1, (b - y) / (b - top));
            const out = [];
            for (const side of [-1, 1]) for (let i = 0; i < 240; i++) { const y = mix(top, b, i / 239); out.push([x + side * half(y), y, 0.6, 1.6]); }
            out.push(...line([x - half(b), b], [x + half(b), b], 160, 0.6));
            const level = mix(b, top + 14, rest / 100);
            const count = Math.round(30 * rest);
            for (let i = 0; i < count; i++) {
                const y = mix(level, b - 4, Math.sqrt(noise(i + 0.4)));
                const u = noise(i + 0.8) * 2 - 1;
                const wave = Math.sin(u * 4 + t * 1.6) * 5 * (1 - (y - level) / Math.max(1, b - level));
                out.push([x + u * (half(y) - 7), y + wave, 0.45 + 0.4 * noise(i), 1.6]);
            }
            return out;
        },
        orte: (w, h) => { const v = vessel(w, h); return [[v.x, (v.t + v.b) / 2]]; },
    }, 'vorrat', [{ side: 'mittig wert gross', value: `${rest} %`, text: 'übrig' }]];
}

/* ---------- a row of medals on their ribbons ---------- */
export function orden({ zahl: n, current = -1 }) {
    const spot = (i, w, h) => {
        const box = room(w, h);
        const cols = Math.min(n, Math.max(1, Math.ceil(Math.sqrt(n * 1.5))));
        const rows = Math.ceil(n / cols);
        const row = Math.floor(i / cols);
        const inRow = row === rows - 1 ? n - row * cols : cols;
        const cw = Math.min((box.r - box.l) / cols, 130);
        const ch = Math.min((box.b - box.t) / rows, cw * 1.35);
        return { x: w / 2 + (i % cols - (inRow - 1) / 2) * cw, y: (box.t + box.b) / 2 + (row - (rows - 1) / 2) * ch + ch * 0.12, r: Math.min(cw, ch) * 0.27 };
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const each = clamp(Math.floor(4600 / n), 90, 700);
            return Array.from({ length: n }, (_, i) => {
                const { x, y, r } = spot(i, w, h);
                const light = lit(current, i, 0.85, 0.3);
                const swing = Math.sin(t * 1.4 + i) * r * 0.08;
                const top = y - r * 2.3;
                return [...line([x - r * 0.62, top], [x + swing, y - r], Math.floor(each * 0.14), light * 0.7, 3), ...line([x + r * 0.62, top], [x + swing, y - r], Math.floor(each * 0.14), light * 0.7, 3),
                    ...line([x - r * 0.62, top], [x + r * 0.62, top], Math.floor(each * 0.08), light * 0.7), ...circle(x + swing, y, r, Math.floor(each * 0.24), light),
                    ...disc(x + swing, y, r * 0.7, Math.floor(each * 0.4), light * 0.75)];
            }).flat();
        },
        orte: (w, h) => { const s = spot(Math.max(0, current), w, h); return [[s.x, s.y + s.r + 6]]; },
        treffer: (x, y, w, h) => Array.from({ length: n }, (_, i) => spot(i, w, h)).findIndex(s => Math.hypot(s.x - x, s.y - y) < s.r * 1.3),
    }, 'orden', [{ side: 'still u', text: '' }]];
}

/* ---------- own figure beside the team's ---------- */
export function vergleich({ reihen, current = -1 }) {
    const n = reihen.length;
    const plan = (i, w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) / n, 110);
        const y = (box.t + box.b) / 2 + (i - (n - 1) / 2) * high;
        const [own, team] = [reihen[i][0] ?? 0, reihen[i][1]];
        const most = Math.max(own, team ?? 0, 1);
        const x = v => mix(box.l, box.r, v / most * 0.96);
        return { y, high, l: box.l, own: x(own), team: team == null ? null : x(team), none: own === 0 };
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const each = Math.floor(3800 / n);
            return reihen.flatMap((_, i) => {
                const p = plan(i, w, h);
                const light = lit(current, i, 0.8, 0.22);
                const bar = Math.min(26, p.high * 0.34);
                const out = p.none ? disc(p.l + 3, p.y, 4, 24, light * 0.7) : block(p.l, p.y - bar / 2, p.own, p.y + bar / 2, Math.max(40, Math.floor(each * (p.own - p.l) / (w * 0.9))), light);
                // the mark of the team
                if (p.team != null) out.push(...line([p.team, p.y - bar], [p.team, p.y + bar], 46, light, 1, 1.9));
                return out;
            });
        },
        orte: (w, h) => { const p = plan(Math.max(0, current), w, h); return [[p.team ?? p.own, p.y - 14]]; },
        treffer: (x, y, w, h) => reihen.findIndex((_, i) => { const p = plan(i, w, h); return Math.abs(y - p.y) < p.high / 2; }),
    }, 'vergleich', [reihen[Math.max(0, current)]?.[1] == null ? { side: 'still o', text: '' } : { side: 'o', text: 'So viel macht das Team' }]];
}

/* ---------- the house: the Board in the middle, every unit a fan around it ---------- */
const NONE = { teile: [], leute: [] };
export function baum({ current = -1, hell = null }, at) {
    const read = JSON.parse(at.cube || '[]');
    const { teile, leute } = Array.isArray(read) ? NONE : read;
    const children = u => teile.flatMap((t, i) => t[1] === u ? [i] : []);
    const own = u => leute.flatMap((p, i) => p[2] === u ? [i] : []);
    const depth = u => teile[u][1] < 0 ? 0 : depth(teile[u][1]) + 1;
    // a fan needs room for its people and for those below it
    const need = u => Math.max(2.5, own(u).filter(i => !leute[i][3]).length + children(u).reduce((n, c) => n + need(c), 0));
    const seats = leute.map(() => null);
    const names = [];
    const place = (u, from, to) => {
        const people = own(u);
        const [leads, others] = [people.filter(i => leute[i][3]), people.filter(i => !leute[i][3])];
        const ring = depth(u);
        if (ring === 0) {
            leads.forEach((i, k) => { seats[i] = [leads.length === 1 ? 0 : 0.13, TAU * k / leads.length - TAU / 4]; });
        } else {
            leads.forEach((i, k) => {
                // the highest rank sits closest to the middle
                const rank = leads.filter(j => leute[i][4].includes(j)).length;
                seats[i] = [0.3 + (ring - 1) * 0.2 + (rank ? 0.09 : 0), mix(from, to, (k + 1) / (leads.length + 1))];
            });
        }
        const kids = children(u);
        const total = kids.reduce((n, c) => n + need(c), 0) + (ring && others.length ? Math.max(2.5, others.length) : 0);
        let angle = from;
        for (const c of kids) {
            const width = (to - from) * need(c) / Math.max(1, total);
            place(c, angle, angle + width);
            angle += width;
        }
        // people without a lead of their own around the outside, in two rows when it gets tight
        const rows = others.length > 9 ? 2 : 1;
        others.forEach((i, k) => { seats[i] = [0.86 + (rows > 1 ? (k % 2 ? 0.07 : -0.05) : 0), mix(angle, to, (k + 0.5) / others.length)]; });
        // a unit that only leads others is named beside its leads
        if (ring) names.push(kids.length ? [u, mix(from, to, 0.5), 0.2] : [u, mix(angle, to, 0.5), 1.05]);
    };
    if (teile.length) place(0, -TAU / 4, TAU * 3 / 4);
    const form = (w, h) => ({ cx: w / 2, cy: h * (h < 420 ? 0.5 : 0.47), r: Math.min(w * 0.45, h * (h < 420 ? 0.46 : 0.41)) });
    const spot = (i, f) => { const [far, angle] = seats[i] ?? [0, 0]; return [f.cx + Math.cos(angle) * far * f.r, f.cy + Math.sin(angle) * far * f.r]; };
    // everyone on the way up from the chosen one
    const way = new Set();
    for (let next = current >= 0 && leute[current] ? [current] : []; next.length;) {
        next.forEach(i => way.add(i));
        next = [...new Set(next.flatMap(i => leute[i][4]))].filter(i => !way.has(i));
    }
    const glow = new Set(way.size ? way : hell ?? []);
    const size = (i, f) => (leute[i][3] ? 9 : 6) * clamp(f.r / 300, 0.55, 1.15) * (i === current ? 1.5 : 1);
    const light = i => !glow.size ? (leute[i][3] ? 0.95 : 0.7) : glow.has(i) ? 1 : 0.45;
    const near = (x, y, w, h) => {
        const f = form(w, h);
        let [best, hit] = [15, -1];
        leute.forEach((_, i) => { const [px, py] = spot(i, f); const d = Math.hypot(px - x, py - y); if (d < best) [best, hit] = [d, i]; });
        return hit;
    };
    const steps = [...way];
    // a small house names everyone, a large one who is lit
    const named = way.size ? [] : leute.map((_, i) => i).filter(i => glow.has(i) ? glow.size <= 16 : leute.length <= 24);
    // where the lead is named, its unit needs no name beside it
    const units = leute.length <= 24 ? names.filter(([, , far]) => far > 1) : names;
    const labels = way.size ? steps.map(i => ({ side: `neben ${i === current ? 'o aktiv' : 'o'}`, text: leute[i][0] }))
        : [...units.map(([u]) => ({ side: 'mittig', text: teile[u][0] })), ...named.map(i => ({ side: glow.has(i) ? 'neben o' : 'neben o matt', text: leute[i][0] }))];
    return [{
        kind: 'statistik', current: -1,
        punkte(w, h) {
            const f = form(w, h);
            const out = [];
            const lines = leute.reduce((n, p) => n + p[4].length, 0);
            const each = clamp(Math.floor(2400 / Math.max(1, lines)), 6, 110);
            leute.forEach((p, i) => {
                const here = spot(i, f);
                for (const up of p[4]) {
                    const on = way.has(i) && way.has(up);
                    out.push(...line(here, spot(up, f), on ? 90 : each, on ? 1 : glow.size ? 0.32 : 0.45, on ? 1.2 : 0, on ? 1.8 : 1.3));
                }
            });
            const grains = clamp(Math.floor(2600 / Math.max(1, leute.length)), 14, 90);
            leute.forEach((p, i) => out.push(...disc(...spot(i, f), size(i, f), i === current ? 160 : p[3] ? Math.floor(grains * 1.4) : grains, light(i), 1.6)));
            return out.length ? out : circle(f.cx, f.cy, f.r * 0.5, 300, 0.3);
        },
        orte(w, h) {
            const f = form(w, h);
            if (way.size) return steps.map(i => { const [x, y] = spot(i, f); return [x, y]; });
            return [...units.map(([, angle, far]) => [f.cx + Math.cos(angle) * f.r * far, f.cy + Math.sin(angle) * f.r * far]), ...named.map(i => spot(i, f))];
        },
        treffer: near,
        zeiger(x, y, w, h) {
            const i = near(x, y, w, h);
            if (i < 0) return null;
            const [px, py] = spot(i, form(w, h));
            return [px, py - 6, leute[i][0], leute[i][1]];
        },
    }, 'baum', labels];
}

/* ---------- the podium: the first three on their steps ---------- */
export function podest({ plaetze }) {
    // second on the left, third on the right
    const order = [1, 0, 2].filter(k => plaetze[k]);
    const step = (k, w, h) => {
        const box = room(w, h);
        const wide = Math.min((box.r - box.l) / 3, 190);
        const high = Math.min(box.b - box.t, 480);
        const at = order.indexOf(k);
        const x = w / 2 + (at - (order.length - 1) / 2) * wide;
        const tall = high * [0.42, 0.29, 0.19][k];
        return { x, l: x - wide / 2 + 4, r: x + wide / 2 - 4, t: box.b - tall, b: box.b, s: Math.min(wide * 0.62, high * 0.27) };
    };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            for (const k of order) {
                const p = step(k, w, h);
                const light = [0.95, 0.7, 0.55][k];
                out.push(...block(p.l, p.t, p.r, p.b, 620, light * 0.5), ...line([p.l, p.t], [p.r, p.t], 120, light, 1, 1.9));
                const jump = k === 0 ? Math.abs(Math.sin(t * 2.2)) * 7 : 0;
                out.push(...head(k, p.x, p.t - p.s * 0.72 - jump, p.s, 620, light, k === 2 ? 1 : -1));
            }
            // a little confetti over the first
            const top = step(0, w, h);
            for (let i = 0; i < 150; i++) {
                const fall = (noise(i) + t * 0.05 * (0.6 + noise(i + 3))) % 1;
                out.push([top.x + (noise(i + 1) - 0.5) * (w * 0.7), mix(20, top.t, fall), 0.75 * (1 - fall), 2]);
            }
            return out;
        },
        orte: (w, h) => order.map(k => { const p = step(k, w, h); return [p.x, p.t + 12]; }),
    }, 'podest', order.map(k => ({ side: 'u wert', value: `${k + 1}.`, text: `${plaetze[k][0]}, ${zahl(plaetze[k][1])}` }))];
}

/* ---------- the race: how far each runner is on the way to the first ---------- */
export function rennen({ laeufer, ziel, current = -1 }) {
    const n = laeufer.length;
    const lane = (i, w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) / Math.max(1, n), 104);
        const s = Math.min(high * 0.6, 62);
        const y = (box.t + box.b) / 2 + (i - (n - 1) / 2) * high;
        // the names stand before the start
        const [from, to] = [box.l + (box.low ? 96 : 138), box.r - s * 0.9];
        return { y, high, s, from, to, x: mix(from, to, clamp(laeufer[i][1] / ziel, 0, 1)) };
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            if (!n) return out;
            const [first, last] = [lane(0, w, h), lane(n - 1, w, h)];
            const [top, bottom] = [first.y - first.high / 2, last.y + last.high / 2];
            // the finish in squares
            const cell = 9;
            for (let y = top, row = 0; y < bottom; y += cell, row++) for (const col of [0, 1]) if ((row + col) % 2 === 0) out.push(...block(first.to + first.s * 0.55 + col * cell, y, first.to + first.s * 0.55 + (col + 1) * cell, y + cell, 9, 0.75));
            laeufer.forEach((_, i) => {
                const p = lane(i, w, h);
                const light = lit(current, i, 0.8, 0.26);
                out.push(...line([p.from, p.y + p.s * 0.5], [p.to, p.y + p.s * 0.5], 90, 0.16));
                const pace = Math.sin(t * 7 + i * 1.7) * (current === i ? 3 : 1.4);
                out.push(...head(i, p.x, p.y + pace, p.s, 300, light));
                // dust behind the runner
                const dust = Math.floor(90 * (p.x - p.from) / Math.max(1, p.to - p.from));
                for (let k = 0; k < dust; k++) {
                    const back = noise(k + i * 31);
                    out.push([mix(p.x - p.s * 0.45, p.from, back), p.y + p.s * 0.45 - noise(k + 7) * p.s * 0.4 * back, light * 0.6 * (1 - back), 1.5]);
                }
            });
            return out;
        },
        orte: (w, h) => laeufer.map((_, i) => { const p = lane(i, w, h); return [p.from - (h < 420 ? 96 : 138), p.y + 8]; }),
        treffer: (x, y, w, h) => laeufer.findIndex((_, i) => { const p = lane(i, w, h); return Math.abs(y - p.y) < p.high / 2; }),
    }, 'rennen', laeufer.map(([name, points]) => ({ side: 'schwelle rang', text: `${name} ${zahl(points)}` }))];
}

export const PERSONAL = { aufstieg, bausteine, noten, vorrat, orden, vergleich, baum, podest, rennen };
