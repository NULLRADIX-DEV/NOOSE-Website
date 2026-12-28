// The pictures of statistics, evidence log and leads as swarm shapes. A point is [x, y, brightness, size].
// Each entry of BILDER takes the scene's data and gives [shape, name, labels]; the figures come from the page.
import { profile } from './gesicht.js';
import { zahl } from './lage-bilder.js';
import { arc, clamp, curve, mix } from './linien.js';

const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const sum = list => list.reduce((a, b) => a + b, 0);
const ease = t => t * t * (3 - 2 * t);
// brightness of part k while one is chosen
const lit = (current, k, all = 0.8, rest = 0.2) => current < 0 ? all : k === current ? 1 : rest;

// the short version stands below the picture and takes more lines where it is narrow, phones have none
const room = (w, h) => h < 420 ? { l: 18, r: w - 18, t: 44, b: h - 26, foot: 12, low: true } : { l: 26, r: w - 30, t: 70, b: h - (w < 540 ? 200 : 165), foot: 22, low: false };

function disc(out, cx, cy, r, count, light, size = 1.6) {
    for (let i = 0; i < count; i++) {
        const far = r * Math.sqrt((i + 0.5) / count);
        const [dx, dy] = [Math.cos(i * GOLD) * far, Math.sin(i * GOLD) * far];
        // lit from top left
        out.push([cx + dx, cy + dy, clamp(light * (0.8 - (dx + dy) / r * 0.22), 0.05, 1), size]);
    }
}

// the figures a page shares; rows may still stand while the next ones load
const stock = (at, none) => {
    const read = JSON.parse(at.cube || '[]');
    return !Array.isArray(read) || (read.length && Array.isArray(none)) ? read : none;
};

// evenly along the line, whatever its corners
function thread(out, line, count, spread, light, size = 1.5, seed = 0) {
    const lengths = [0];
    for (let i = 1; i < line.length; i++) lengths.push(lengths[i - 1] + Math.hypot(line[i][0] - line[i - 1][0], line[i][1] - line[i - 1][1]));
    let j = 1;
    for (let i = 0; i < count; i++) {
        const at = i / Math.max(1, count - 1) * lengths.at(-1);
        while (j < line.length - 1 && lengths[j] < at) j++;
        const [a, b, f] = [line[j - 1], line[j], (at - lengths[j - 1]) / (lengths[j] - lengths[j - 1] || 1)];
        out.push([mix(a[0], b[0], f) + (noise(seed + i) - 0.5) * 2 * spread, mix(a[1], b[1], f) + (noise(seed + i + 0.5) - 0.5) * 2 * spread, light, size]);
    }
}

// places side by side, the last row in the middle
function fields(n, box, columns) {
    const wide = box.r - box.l;
    const cols = Math.min(n, columns ?? (box.low || wide > 620 ? Math.min(n, 7) : n <= 2 ? n : n <= 4 ? 2 : 3));
    const rows = Math.ceil(n / cols);
    const [cw, ch] = [wide / cols, (box.b - box.t) / rows];
    return Array.from({ length: n }, (_, i) => {
        const row = Math.floor(i / cols);
        const inRow = row === rows - 1 ? n - row * cols : cols;
        const x = box.l + wide / 2 + (i % cols - (inRow - 1) / 2) * cw;
        return { x, w: cw, h: ch, t: box.t + row * ch, b: box.t + (row + 1) * ch - (rows > 1 ? 14 : 0) };
    });
}
const within = (cells, x, y) => cells.findIndex(c => Math.abs(x - c.x) < c.w / 2 && y > c.t - 30 && y < c.b + 14);
// the figure that shines brightest; one day far off does not darken all others
const peak = list => {
    const some = list.filter(n => n > 0).sort((a, b) => a - b);
    const [top, usual] = [some.at(-1) ?? 1, some[Math.floor((some.length - 1) * 0.95)] ?? 1];
    return Math.max(1, top > usual * 4 ? usual : top);
};
const named = (list, side = 'o wert') => list.map(([text, n]) => ({ side, value: zahl(n), text }));

/* ---------- heaps: every record is a grain, a chosen heap keeps growing ---------- */
// grains in layer j of a heap k wide
const layer = (k, slope, j) => Math.max(1, Math.floor(k - slope * j));
const holds = (k, slope) => { let n = 0; for (let j = 0; k - slope * j > 0; j++) n += layer(k, slope, j); return n; };
// width and slope that end in a tip
function heap(n) {
    let k = 1;
    while (holds(k, 1.75) < n) k++;
    let slope = 1.75;
    while (slope < 3 && holds(k, slope + 0.03) >= n) slope += 0.03;
    return { k, slope, high: Math.ceil(k / slope) };
}

function haufen({ gruppen, current = -1 }) {
    const counts = gruppen.map(g => sum(g.slice(1)));
    const per = Math.max(1, Math.ceil(sum(counts) / 4600));
    const grains = counts.map(n => n && Math.max(1, Math.round(n / per)));
    const heaps = grains.map(heap);
    // few grains are large ones
    const large = clamp(90 / Math.sqrt(Math.max(1, sum(grains))), 10, 26);
    const dots = clamp(Math.floor(4800 / Math.max(1, sum(grains))), 1, Math.round(7 * large));
    const plan = (w, h) => {
        const cells = fields(gruppen.length, room(w, h));
        const space = h < 420 ? 26 : 62;
        const r = Math.min(large, ...cells.flatMap((c, g) => [c.w * 0.92 / 2.04 / heaps[g].k, (c.h - space) / 1.74 / heaps[g].high]));
        return cells.map((c, g) => ({ ...c, r, top: c.b - (grains[g] ? heaps[g].high * 1.74 * r : 0) }));
    };
    return [{
        kind: 'statistik', current, lebendig: current >= 0 && counts[current] > 0,
        punkte(w, h, t = 0) {
            const out = [];
            plan(w, h).forEach((c, g) => {
                for (let i = 0; i < 70; i++) out.push([c.x + (i / 69 - 0.5) * c.w * 0.86, c.b + 4, g === current ? 0.7 : 0.25, 1.5]);
                const light = lit(current, g);
                const { k: base, slope } = heaps[g];
                let [j, k] = [0, 0];
                for (let i = 0; i < grains[g]; i++) {
                    if (k >= layer(base, slope, j)) [j, k] = [j + 1, 0];
                    const x = c.x + (k++ - (layer(base, slope, j) - 1) / 2) * 2.04 * c.r + (noise(g * 991 + i) - 0.5) * c.r * 0.5;
                    const y = c.b - c.r - j * 1.74 * c.r;
                    // the second series lies on top and shines
                    const own = gruppen[g].length > 2 && i * per < gruppen[g][1] ? light * 0.5 : light;
                    if (dots > 3) disc(out, x, y, c.r * 0.92, dots, own, clamp(c.r * 0.13, 1.4, 2.2));
                    else out.push([x, y, own * (0.7 + 0.3 * noise(i)), Math.max(1.5, c.r * 1.7)]);
                }
                // sand still falling
                if (g === current && counts[g]) for (let i = 0; i < 90; i++) {
                    const fall = (noise(i) + t * 0.55) % 1;
                    out.push([c.x + (noise(i + 40) - 0.5) * 7, mix(c.t - 30, c.top, fall * fall), 0.35 + 0.6 * fall, 2]);
                }
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(c => [c.x, c.top]),
        treffer: (x, y, w, h) => within(plan(w, h), x, y),
    }, 'haufen', named(gruppen.map((g, i) => [g[0], counts[i]]))];
}

/* ---------- recency: what nobody touches turns to dust below its block ---------- */
function staub({ arten, current = -1 }) {
    const per = Math.max(1, Math.ceil(sum(arten.map(a => a[2])) / 4200));
    const grain = n => n && Math.max(1, Math.round(n / per));
    const cols = arten.map(a => Math.ceil(Math.sqrt(grain(a[2]) * 1.2)));
    const plan = (w, h) => {
        const cells = fields(arten.length, room(w, h));
        const s = Math.min(18, ...cells.flatMap((c, k) => [c.w * 0.72 / cols[k], (c.h - (h < 420 ? 40 : 84)) / Math.ceil(grain(arten[k][2]) / cols[k])]));
        return cells.map((c, k) => ({ ...c, s, top: c.b - 24 - Math.ceil(grain(arten[k][1]) / cols[k]) * s }));
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            plan(w, h).forEach((c, k) => {
                const light = lit(current, k, 0.85);
                const [solid, old] = [grain(arten[k][1]), grain(arten[k][2] - arten[k][1])];
                const side = clamp(Math.floor(c.s / 3), 1, 4);
                const piece = (x, y, seed, bright, loose) => {
                    if (side === 1) return void out.push([x, y, bright, Math.max(1.5, c.s * 0.72)]);
                    // a loose piece falls apart, a kept one stays square
                    for (let i = 0; i < side * side; i++) out.push([x + (i % side - (side - 1) / 2) * c.s * 0.8 / side + (loose ? (noise(seed + i * 7) - 0.5) * c.s : 0),
                        y + (Math.floor(i / side) - (side - 1) / 2) * c.s * 0.8 / side + (loose ? (noise(seed + i * 11 + 3) - 0.5) * c.s * 0.7 : 0), bright, Math.min(2.2, c.s * 0.6 / side)]);
                };
                for (let i = 0; i < solid; i++) piece(c.x + (i % cols[k] - (cols[k] - 1) / 2) * c.s, c.b - 24 - (Math.floor(i / cols[k]) + 0.5) * c.s, k * 977 + i, light);
                const wide = Math.max(cols[k] * c.s * 0.75, 24);
                for (let i = 0; i < old; i++) {
                    const u = (noise(k * 311 + i) + noise(k * 613 + i)) - 1;
                    const falls = i % 6 === 0;
                    const y = falls ? mix(c.b - 26, c.b, (noise(i) + t * 0.4) % 1) : c.b - noise(i + 9) * (1 - Math.abs(u)) * Math.min(22, 4 + old * c.s * 0.12);
                    piece(c.x + u * wide, y, k * 1777 + i, light * (falls ? 0.5 : 0.7), true);
                }
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(c => [c.x, c.top]),
        treffer: (x, y, w, h) => within(plan(w, h), x, y),
    }, 'staub', arten.map(([text, fresh, all]) => ({ side: 'o wert', value: `${Math.round(100 * fresh / Math.max(1, all))} %`, text }))];
}

/* ---------- growth: the inventory grows a ring per span, like a tree ---------- */
function ringe({ stufen, reihen, current = -1 }) {
    const totals = stufen.map((_, i) => sum(reihen.map(r => r[1][i])));
    const max = Math.max(1, ...totals);
    const best = totals.indexOf(Math.max(...totals));
    const wave = a => 1 + 0.028 * Math.sin(2 * a + 0.6) + 0.016 * Math.sin(5 * a + 2);
    const plan = (w, h) => {
        const box = room(w, h);
        const [cx, cy] = [(box.l + box.r) / 2, (box.t + box.b) / 2 + (box.low ? 4 : 0)];
        const far = Math.min(box.r - box.l, box.b - box.t) / 2 * 0.95;
        const raw = totals.map(n => 0.22 + n / max);
        const unit = (far - far * 0.05) / sum(raw);
        let r = far * 0.05;
        return { cx, cy, far, rings: raw.map(v => { const from = r; r += v * unit; return [from, r]; }) };
    };
    return [{
        kind: 'statistik', current: 0,
        punkte(w, h) {
            const { cx, cy, far, rings } = plan(w, h);
            const out = [];
            disc(out, cx, cy, far * 0.035, 40, 1);
            rings.forEach(([from, to], i) => {
                const [a, b] = [from + (to - from) * 0.16, to - (to - from) * 0.24];
                const count = totals[i] ? Math.round(5400 * (b * b - a * a) / far / far) : 0;
                const shares = reihen.map(r => r[1][i] / (totals[i] || 1));
                for (let k = 0; k < count; k++) {
                    const angle = TAU * noise(i * 7919 + k);
                    const r = Math.sqrt(mix(a * a, b * b, noise(i * 4231 + k + 0.3)));
                    let [pick, kind] = [noise(i * 97 + k * 3 + 0.7), 0];
                    while (kind < shares.length - 1 && pick > shares[kind]) pick -= shares[kind++];
                    const light = current < 0 ? 0.2 + 0.4 * noise(k + 0.1) : kind === current ? 1 : 0.12;
                    const f = wave(angle);
                    out.push([cx + Math.cos(angle) * r * f, cy + Math.sin(angle) * r * f, light, current >= 0 && kind === current ? 2.2 : 1.6]);
                }
                // the late wood closes every ring
                for (let k = 0, all = Math.round(2600 * to / sum(rings.map(x => x[1]))); k < all; k++) {
                    const angle = TAU * (k + noise(k)) / all;
                    const r = (to - (to - from) * 0.08) * wave(angle);
                    out.push([cx + Math.cos(angle) * r, cy + Math.sin(angle) * r, current < 0 ? 0.55 + 0.45 * i / rings.length : 0.3, 1.6]);
                }
            });
            return out;
        },
        orte(w, h) {
            const { cx, cy, far, rings } = plan(w, h);
            const at = -0.32 * Math.PI;
            const [from, to] = rings[best];
            return [[cx + Math.cos(at) * (from + to) / 2, cy + Math.sin(at) * (from + to) / 2], [cx, cy + far * 1.02], [cx, cy]];
        },
        zeiger(x, y, w, h) {
            const { cx, cy, rings } = plan(w, h);
            const r = Math.hypot(x - cx, y - cy) / wave(Math.atan2(y - cy, x - cx));
            const i = rings.findIndex(([from, to]) => r >= from && r < to);
            return i < 0 ? null : [x, y, zahl(current < 0 ? totals[i] : reihen[current][1][i]), stufen[i]];
        },
    }, 'ringe', [{ side: 'mittig wert gross', value: zahl(current < 0 ? totals[best] : reihen[current][1][best]), text: stufen[best] },
        { side: 'u still', text: stufen.at(-1) }, { side: 'u still', text: stufen[0] }]];
}

/* ---------- time: a river, wide where much happened ---------- */
function fluss({ stufen, reihen, current = -1, einheit = '' }) {
    const last = stufen.length - 1;
    const totals = stufen.map((_, i) => sum(reihen.map(r => r[1][i])));
    const max = Math.max(1, ...totals);
    const shown = current < 0 ? totals : reihen[current][1];
    const best = shown.indexOf(Math.max(...shown));
    const [least, dry] = [Math.min(...shown), shown.indexOf(Math.min(...shown))];
    const named = last > 2 && shown[best] > least;
    const at = (values, u) => {
        const p = clamp(u, 0, 1) * last;
        const i = Math.min(Math.floor(p), Math.max(0, last - 1));
        return last ? mix(values[i], values[i + 1], ease(p - i)) : values[0];
    };
    const plan = (w, h) => {
        const box = room(w, h);
        const [high, middle] = [(box.b - box.t) * 0.72, (box.t + box.b) / 2 + (box.low ? 8 : 0)];
        const bend = u => Math.sin(u * 5.2 + 0.7) * (box.b - box.t) * 0.09;
        const half = u => (at(totals, u) / max * (high - 3) + 3) / 2;
        return { box, middle, bend, half, x: u => mix(box.l, box.r, u) };
    };
    const shades = [0.95, 0.36, 0.65, 0.24, 0.8, 0.3, 0.5];
    return [{
        kind: 'statistik', current: 0, lebendig: true,
        punkte(w, h, t = 0) {
            const { middle, bend, half, x } = plan(w, h);
            const out = [];
            for (let i = 0; i < 5900; i++) {
                const u = (noise(i) + t * 0.016 * (0.6 + 0.8 * noise(i + 77))) % 1;
                const size = half(u);
                const v = noise(i + 5000);
                const total = at(totals, u);
                let [below, kind, share] = [0, 0, 1];
                if (total > 0) for (kind = 0; kind < reihen.length; kind++) {
                    share = at(reihen[kind][1], u) / total;
                    if (v <= below + share || kind === reihen.length - 1) break;
                    below += share;
                }
                // a dark seam between the layers
                const seam = Math.min(v - below, below + share - v) * 2 * size < 1.1 && share < 1;
                const bright = current < 0 ? shades[kind % shades.length] : kind === current ? 1 : 0.14;
                // narrow parts carry fewer grains
                const there = noise(i + 9000) < 0.04 + 0.96 * size / half(best / Math.max(1, last)) * (current < 0 ? 1 : 1.2);
                out.push([x(u), middle + bend(u) + (v - 0.5) * 2 * size, there && !seam && total > 0 ? bright * (0.65 + 0.35 * noise(i + 3)) : 0.03, kind === current ? 2 : 1.7]);
            }
            for (let i = 0; i < 520; i++) {
                const u = i % 260 / 259;
                out.push([x(u), middle + bend(u) + (i < 260 ? -1 : 1) * (half(u) + 4), 0.3, 1.5]);
            }
            return out;
        },
        orte(w, h) {
            const { box, middle, bend, half, x } = plan(w, h);
            const u = best / Math.max(1, last);
            const foot = Math.min(box.b, middle + (box.b - box.t) * 0.46);
            const low = dry / Math.max(1, last);
            // clear of the banks beside it
            const bank = Math.max(...[-2, -1, 0, 1, 2].map(k => clamp(low + k * 22 / (box.r - box.l), 0, 1)).map(v => middle + bend(v) + half(v)));
            return [[clamp(x(u), box.l + 44, box.r - 44), middle + bend(u) - half(u)], [box.l, foot], [box.r, foot],
                [clamp(x(low), box.l + 44, box.r - 44), Math.min(bank, foot - 40)]];
        },
        zeiger(x, y, w, h) {
            const { box, middle, bend, half } = plan(w, h);
            const u = (x - box.l) / (box.r - box.l);
            if (u < 0 || u > 1 || Math.abs(y - middle - bend(u)) > half(u) + 26) return null;
            const i = Math.round(u * last);
            return [x, middle + bend(u) - half(u), `${zahl(shown[i])}${einheit}`, stufen[i]];
        },
        treffer(x, y, w, h) {
            const { box, middle, bend, half } = plan(w, h);
            const u = (x - box.l) / (box.r - box.l);
            let v = (y - middle - bend(u)) / 2 / half(u) + 0.5;
            const total = at(totals, u);
            if (u < 0 || u > 1 || v < 0 || v > 1 || !total) return -1;
            return reihen.findIndex(r => (v -= at(r[1], u) / total) <= 0);
        },
    }, 'fluss', [{ side: 'o wert gross', value: `${zahl(shown[best])}${einheit}`, text: stufen[best] },
        { side: 'anfang', text: stufen[0] }, { side: 'schluss', text: stufen[last] },
        named ? { side: 'u wert', value: `${zahl(least)}${einheit}`, text: stufen[dry] } : { side: 'still', text: '' }]];
}

/* ---------- hours: a pillar per day, wide and bright where much happens ---------- */
// what "much" and "little" look like, the figures behind it come from the page
const little = (out, x, y) => { for (let i = 0; i < 4; i++) out.push([x + 14, y + (i - 1.5) * 4, 0.34, 2]); };
const much = (out, x, y) => { for (let i = 0; i < 32; i++) out.push([x + (i % 8) * 4, y + (Math.floor(i / 8) - 1.5) * 4, 1, 2.2]); };
// below each other where one line is too short
const signs = (w, low) => low ? [[18, 12], [18, 32]] : w < 640 ? [[66, 20], [66, 42]] : [[66, 30], [306, 30]];
const extremes = (hoch, tief) => [{ side: 'anfang', text: tief ?? 'wenig' }, { side: 'anfang', text: hoch ?? 'viel' }];

// spalten: days or agents; werte: 24 figures each; hoch, tief: the strongest and the weakest in words
// at.cube holds columns and figures when every row of a long list shares them
function lichter({ vorrat = false, current = -1, stunde = -1, namen = false, einzeln = false, einheit = '', hoch, tief, ...own }, at) {
    const { spalten, werte } = vorrat ? stock(at, { spalten: [''], werte: [Array(24).fill(0)] }) : own;
    const max = peak(werte.flat());
    const totals = werte.map(sum);
    const counted = !einzeln && spalten.length < 9;
    const [most, least] = [totals.indexOf(Math.max(...totals)), totals.indexOf(Math.min(...totals))];
    const top = werte.flatMap((day, c) => day.map((n, hour) => [n, c, hour])).reduce((a, b) => b[0] > a[0] ? b : a);
    const plan = (w, h) => {
        const box = room(w, h);
        const flat = box.low;
        const [l, t] = [box.l + (flat ? 26 : 40), box.t + (flat ? 0 : 34)];
        const r = box.r - (flat && counted ? 40 : 0);
        const [cw, ch] = flat ? [(r - l) / 24, (box.b - t) / spalten.length] : [(r - l) / spalten.length, (box.b - t) / 24];
        // full length of a bar, from zero
        const [wide, high] = flat ? [cw * 0.8, ch * 0.86] : [Math.min(cw * 0.9, 150), ch * 0.78];
        return { flat, l, r, t, cw, ch, wide, high, spot: (c, hour) => flat ? [l + (hour + 0.5) * cw, t + (c + 0.5) * ch] : [l + (c + 0.5) * cw, t + (hour + 0.5) * ch] };
    };
    const cell = (x, y, w, h) => {
        const { flat, l, t, cw, ch } = plan(w, h);
        const [a, b] = [Math.floor((x - l) / cw), Math.floor((y - t) / ch)];
        const [c, hour] = flat ? [b, a] : [a, b];
        return c >= 0 && c < spalten.length && hour >= 0 && hour < 24 ? [c, hour] : null;
    };
    const share = n => Math.min(1, n / max);
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const { flat, wide, high, spot } = plan(w, h);
            const out = [];
            const gap = Math.max(3, Math.sqrt(sum(werte.flat().map(share)) * wide * high / 5200));
            const size = Math.min(2.6, gap * 0.62);
            werte.forEach((day, c) => day.forEach((n, hour) => {
                const [x, y] = spot(c, hour);
                const light = lit(current, c, 1, 0.24) * (stunde >= 0 && c === current && hour !== stunde ? 0.45 : 1);
                if (!n) return void out.push([x, flat ? y + high / 2 : y, current === c ? 0.3 : 0.14, 1.8]);
                const v = share(n);
                // length and light grow alike
                const [cols, rows] = flat ? [Math.max(1, Math.round(wide / gap)), Math.max(1, Math.round(high * v / gap))]
                    : [Math.max(1, Math.round(wide * v / gap)), Math.max(1, Math.round(high / gap))];
                for (let i = 0; i < cols * rows; i++) {
                    const [a, b] = [(i % cols - (cols - 1) / 2) * gap, Math.floor(i / cols)];
                    out.push([x + a, flat ? y + high / 2 - b * gap : y + (b - (rows - 1) / 2) * gap, light * (0.24 + 0.76 * v), size]);
                }
                const marked = stunde >= 0 ? c === current && hour === stunde : current < 0 && top[0] === n && top[1] === c && top[2] === hour;
                if (marked) for (let i = 0; i < 90; i++) {
                    const [a, b] = flat ? [cols * gap / 2 + 4, high / 2 + 4] : [wide * v / 2 + 7, high / 2 + 5];
                    const [cos, sin] = [Math.cos(i / 90 * TAU), Math.sin(i / 90 * TAU)];
                    out.push([x + clamp(cos * 1.5, -1, 1) * a, y + clamp(sin * 1.5, -1, 1) * b, 1, 1.5]);
                }
            }));
            const [low, top2] = signs(w, flat);
            little(out, ...low);
            much(out, ...top2);
            return out;
        },
        orte(w, h) {
            const { flat, l, r, t, spot } = plan(w, h);
            const names = spalten.map((_, c) => flat ? [l - 14, spot(c, 0)[1]] : [spot(c, 0)[0], t - (counted ? 36 : 14)]);
            const sums = counted ? spalten.map((_, c) => flat ? [r + 20, spot(c, 0)[1]] : [spot(c, 0)[0], t - 14]) : [];
            const ends = signs(w, flat).map(([x, y]) => [x + 40, y]);
            return [...names, ...[0, 6, 12, 18].map(hour => flat ? [spot(0, hour)[0], h - 8] : [l - 22, spot(0, hour)[1]]), ...ends, ...sums];
        },
        treffer: (x, y, w, h) => cell(x, y, w, h)?.[0] ?? -1,
        zeiger(x, y, w, h) {
            const lamp = cell(x, y, w, h);
            if (!lamp) return null;
            const { high, spot } = plan(w, h);
            const [px, py] = spot(...lamp);
            return [px, py - high / 2, `${zahl(werte[lamp[0]][lamp[1]])}${einheit}`, `${spalten[lamp[0]]}, ${lamp[1]} Uhr`];
        },
    }, 'lichter', [...spalten.map(text => ({ side: namen ? 'mittig still' : 'mittig', text })), ...[0, 6, 12, 18].map(n => ({ side: 'mittig grau', text: `${n}` })),
        ...extremes(hoch, tief), ...(counted ? totals.map((n, c) => ({ side: `mittig ${c === most ? 'viel' : c === least ? 'wenig' : 'grau'}`, text: zahl(n) })) : [])]];
}

/* ---------- days: every month a sheet of the calendar, every day a lamp ---------- */
// monate: [name, first weekday 0 to 6, figure per day]; stark: the days of the rows as [month, day]; hoch, tief in words
function tage({ monate, stark = [], current = -1, hoch, tief }) {
    const max = peak(monate.flatMap(m => m[2]));
    const chosen = stark[current];
    const plan = (w, h) => {
        const box = room(w, h);
        box.t += box.low ? 14 : 10;
        const n = monate.length;
        const cells = fields(n, box, box.low ? Math.ceil(n / (n > 6 ? 2 : 1)) : n <= 2 ? 1 : n <= 6 ? 2 : n <= 14 ? 3 : 5);
        const step = Math.min(cells[0].w * 0.86 / 7, (cells[0].h - (box.low ? 14 : 34)) / 6, 38);
        return cells.map(c => ({ ...c, step, spot: k => [c.x + (k % 7 - 3) * step, c.t + 8 + (Math.floor(k / 7) + 0.5) * step] }));
    };
    const day = (x, y, w, h) => {
        const cells = plan(w, h);
        for (let m = 0; m < cells.length; m++) {
            const c = cells[m];
            const [a, b] = [Math.round((x - c.x) / c.step) + 3, Math.floor((y - c.t - 8) / c.step)];
            const d = b * 7 + a - monate[m][1];
            if (a >= 0 && a < 7 && b >= 0 && d >= 0 && d < monate[m][2].length) return [m, d];
        }
        return null;
    };
    return [{
        kind: 'statistik', current: chosen ? chosen[0] : -1,
        punkte(w, h) {
            const out = [];
            plan(w, h).forEach((c, m) => monate[m][2].forEach((n, d) => {
                const [x, y] = c.spot(d + monate[m][1]);
                // unasked the strongest day wears the ring
                const [a, b] = chosen ?? stark[0] ?? [];
                const on = a === m && b === d;
                const light = !chosen ? 1 : on ? 1 : 0.28;
                if (!n) return void out.push([x, y, 0.16, 1.7]);
                // the area counts, so twice as much is twice as large
                const v = Math.min(1, n / max);
                const r = Math.max(1.2, c.step * 0.47 * Math.sqrt(v));
                out.push([x, y, light * (0.24 + 0.76 * v), r * 2]);
                if (on) for (let i = 0; i < 90; i++) out.push([x + Math.cos(i / 90 * TAU) * (c.step * 0.62), y + Math.sin(i / 90 * TAU) * (c.step * 0.62), 1, 1.7]);
            }));
            const [low, high] = signs(w, room(w, h).low);
            out.push([low[0] + 14, low[1], 0.4, 4], [high[0] + 14, high[1], 1, 15]);
            return out;
        },
        orte(w, h) {
            return [...plan(w, h).map(c => [c.x - 3.4 * c.step, c.t + 8]), ...signs(w, room(w, h).low).map(([x, y]) => [x + 32, y])];
        },
        treffer(x, y, w, h) {
            const at = day(x, y, w, h);
            return at ? stark.findIndex(([m, d]) => m === at[0] && d === at[1]) : -1;
        },
        zeiger(x, y, w, h) {
            const at = day(x, y, w, h);
            if (!at) return null;
            const c = plan(w, h)[at[0]];
            const [px, py] = c.spot(at[1] + monate[at[0]][1]);
            return [px, py - c.step * 0.5, zahl(monate[at[0]][2][at[1]]), `${at[1] + (monate[at[0]][3] ?? 1)}. ${monate[at[0]][0]}`];
        },
    }, 'tage', [...monate.map(m => ({ side: 'schwelle', text: m[0], value: zahl(sum(m[2])) })), ...extremes(hoch, tief)]];
}

/* ---------- threat: the higher, the denser and the more restless ---------- */
// baender: figures per span from no danger to critical
const BAENDER = ['Keine', 'Niedrig', 'Mittel', 'Hoch', 'Kritisch'];
function woge({ stufen, baender, current = -1 }) {
    const spans = stufen.length;
    const totals = stufen.map((_, i) => sum(baender.map(b => b[i])));
    const max = Math.max(1, ...totals);
    const mean = stufen.map((_, i) => totals[i] ? sum(baender.map((b, k) => b[i] * k)) / totals[i] : null);
    const known = mean.map((v, i) => [i, v]).filter(([, v]) => v !== null);
    const plan = (w, h) => {
        const box = room(w, h);
        return { box, x: i => mix(box.l + 10, box.r - (box.low ? 64 : 78), spans > 1 ? i / (spans - 1) : 0.5), y: k => mix(box.b - 14, box.t + 40, k / 4) };
    };
    // rows run from critical down
    const level = current < 0 ? -1 : 4 - current;
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { box, x, y } = plan(w, h);
            const out = [];
            const wide = (box.r - box.l) / spans;
            const each = 4300 / (max * spans);
            baender.forEach((band, k) => band.forEach((n, i) => {
                // restless towards the top
                const wild = [0.07, 0.08, 0.1, 0.13, 0.16][k];
                const speed = [0.3, 0.6, 1.1, 2.2, 3.6][k];
                for (let p = 0, all = Math.round(n * each * (0.7 + k * 0.22)); p < all; p++) {
                    const seed = k * 5003 + i * 379 + p;
                    const shake = Math.sin(t * speed + seed) * (2 + k * 2.2);
                    out.push([x(i) + (noise(seed) - 0.5) * wide + shake, y(k) + (noise(seed + 0.4) + noise(seed + 0.8) - 1) * (box.b - box.t) * wild + Math.cos(t * speed * 1.3 + seed) * k,
                        lit(level, k, 0.2 + k * 0.17, 0.07), level === k ? 2.1 : 1.5 + k * 0.12]);
                }
            }));
            if (known.length > 1) thread(out, curve(known.map(([i, v]) => [x(i), y(v)])), 900, 1.6, 1, 2.1);
            if (known.length) disc(out, x(known.at(-1)[0]), y(known.at(-1)[1]), 7, 60, 1, 1.9);
            for (let i = 0; i < 130; i++) out.push([mix(box.l, box.r, i / 129), y(2.5), 0.55, 1.5]);
            return out;
        },
        orte(w, h) {
            const { box, y } = plan(w, h);
            return [[box.l, y(2.5)], [box.l, box.b + box.foot], [box.r, box.b + box.foot], ...BAENDER.map((_, k) => [box.r + 4, y(k)])];
        },
        treffer(x, y, w, h) {
            const { box, y: at } = plan(w, h);
            const k = Math.round((at(0) - y) / (at(0) - at(4)) * 4);
            return x > box.l && x < box.r && k >= 0 && k <= 4 ? 4 - k : -1;
        },
        zeiger(x, y, w, h) {
            const { box, x: px, y: at } = plan(w, h);
            const k = Math.round((at(0) - y) / (at(0) - at(4)) * 4);
            const i = Math.round((x - px(0)) / Math.max(1, px(spans - 1) - px(0)) * (spans - 1));
            return x > box.l && x < box.r && k >= 0 && k <= 4 && i >= 0 && i < spans ? [x, y, zahl(baender[k][i]), stufen[i]] : null;
        },
    }, 'woge', [{ side: 'schwelle', text: 'Hoch ab 50' }, { side: 'anfang', text: stufen[0] }, { side: 'schluss', text: stufen.at(-1) }, ...BAENDER.map(text => ({ side: 'schluss', text }))]];
}

/* ---------- score spread: a mountain over the scale ---------- */
// werte: series of ten figures, one per ten points; rows cover twenty points, highest first
function gebirge({ werte, namen, current = -1 }) {
    const totals = werte[0].map((_, i) => sum(werte.map(s => s[i])));
    const max = Math.max(1, ...totals);
    const best = totals.indexOf(Math.max(...totals));
    const plan = (w, h) => {
        const box = room(w, h);
        return { box, floor: box.b - 6, high: (box.b - box.t) * 0.82, x: v => mix(box.l, box.r, v / 100) };
    };
    const height = (values, u) => {
        const p = u * 10 - 0.5;
        const i = Math.floor(p);
        return mix(values[i] ?? 0, values[i + 1] ?? 0, ease(p - i)) / max;
    };
    return [{
        kind: 'statistik', current: 0,
        punkte(w, h) {
            const { box, floor, high, x } = plan(w, h);
            const out = [];
            const area = sum(totals) / 10 / max || 1;
            const count = 4700;
            // both series stand on each other
            for (let i = 0, tries = 0; i < count && tries < count * 12; tries++) {
                const [u, v] = [noise(tries), noise(tries + 0.37)];
                const all = height(totals, u);
                if (v > all) continue;
                i++;
                const second = werte.length > 1 && v > height(werte[0], u);
                const on = current < 0 || Math.floor(u * 5) === 4 - current;
                out.push([x(u * 100) + (noise(tries + 5) - 0.5) * 3, floor - v * high, on ? (second ? 1 : 0.38) + (current < 0 ? 0 : 0.2) : 0.12, second ? 2 : 1.6]);
            }
            if (area) thread(out, Array.from({ length: 121 }, (_, i) => [x(i / 1.2), floor - height(totals, i / 120) * high]), 620, 0.8, 0.75);
            for (let i = 0; i < 160; i++) out.push([mix(box.l, box.r, i / 159), floor + 4, 0.4, 1.5]);
            for (const limit of [50, 75]) for (let i = 0; i < 80; i++) out.push([x(limit), mix(floor, box.t, i / 79), 0.45, 1.5]);
            return out;
        },
        orte(w, h) {
            const { box, floor, high, x } = plan(w, h);
            const at = current < 0 ? best * 10 + 5 : (4 - current) * 20 + 10;
            const top = Math.max(height(totals, at / 100), height(totals, Math.max(0, at - 5) / 100), height(totals, Math.min(100, at + 5) / 100));
            return [[clamp(x(at), box.l + 40, box.r - 40), floor - top * high], [x(50) + 5, box.t + 4], [x(75) + 5, box.t + 4], [box.l, floor + box.foot], [box.r, floor + box.foot]];
        },
        treffer(x, y, w, h) {
            const { box, floor } = plan(w, h);
            const u = (x - box.l) / (box.r - box.l);
            return u >= 0 && u < 1 && y < floor + 12 && y > box.t ? 4 - Math.floor(u * 5) : -1;
        },
        zeiger(x, y, w, h) {
            const { box, floor, high } = plan(w, h);
            const u = (x - box.l) / (box.r - box.l);
            if (u < 0 || u >= 1 || y > floor + 12 || y < box.t) return null;
            const i = Math.floor(u * 10);
            return [x, floor - height(totals, u) * high, zahl(totals[i]), `${i * 10} bis ${i === 9 ? 100 : i * 10 + 9} Punkte${werte.length > 1 && werte[1][i] ? `, ${zahl(werte[1][i])} ${namen[1]}` : ''}`];
        },
    }, 'gebirge', [{ side: 'o wert gross', value: zahl(current < 0 ? totals[best] : totals[(4 - current) * 2] + totals[(4 - current) * 2 + 1]), text: current < 0 ? `${best * 10} bis ${best === 9 ? 100 : best * 10 + 9} Punkte` : '' },
        { side: 'schwelle', text: 'Hoch' }, { side: 'schwelle', text: 'Kritisch' }, { side: 'anfang', text: '0' }, { side: 'schluss', text: '100' }]];
}

/* ---------- movers: comets from the old score to the new one ---------- */
function spruenge({ akten, current = -1 }) {
    const plan = (w, h) => {
        const box = room(w, h);
        const from = box.l + (box.low ? 0 : 56);
        const wide = (box.r - from) / akten.length;
        return { box, wide, from, x: i => from + (i + 0.5) * wide, y: v => mix(box.b - 6, box.t + 26, v / 100) };
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const { box, x, y } = plan(w, h);
            const out = [];
            for (const limit of [50, 75]) for (let i = 0; i < 100; i++) out.push([mix(box.l, box.r, i / 99), y(limit), 0.3, 1.5]);
            const many = Math.floor(4600 / akten.length);
            akten.forEach(([, from, to], k) => {
                const light = lit(current, k, 0.9);
                const size = k === current ? 15 : 11;
                for (let i = 0; i < many * 0.72; i++) {
                    // thin at the old state, full at the new one
                    const f = Math.sqrt(noise(k * 3001 + i));
                    const wide = size * f;
                    out.push([x(k) + (noise(k * 1009 + i + 0.5) - 0.5) * 2 * wide, y(mix(from, to, f)), light * (0.08 + 0.75 * f * f), 1.7]);
                }
                disc(out, x(k), y(to), size, Math.floor(many * 0.28), light, 1.9);
                for (let i = 0; i < 40; i++) out.push([x(k) + (i / 39 - 0.5) * size * 2.2, y(from), light * 0.7, 1.5]);
            });
            return out;
        },
        orte(w, h) {
            const { box, x, y } = plan(w, h);
            return [...akten.map(([, from, to], i) => [x(i), to >= from ? y(to) - 8 : y(from) - 2]), [box.l, y(50)], [box.l, y(75)]];
        },
        treffer(x, y, w, h) {
            const { box, wide, from } = plan(w, h);
            const i = Math.floor((x - from) / wide);
            return i >= 0 && i < akten.length && y > box.t && y < box.b + 10 ? i : -1;
        },
    }, 'spruenge', [...akten.map(([text, from, to], i) => ({ side: 'o wert', value: `${to > from ? '+' : ''}${to - from}`.replace('-', '\u2212'), text: i === current ? text : '' })), { side: 'schwelle', text: 'Hoch' }, { side: 'schwelle', text: 'Kritisch' }]];
}

/* ---------- what drives a score: one ray per part ---------- */
function strahlen({ teile, max }) {
    const n = teile.length;
    const plan = (w, h) => {
        const box = room(w, h);
        const [cx, cy] = [(box.l + box.r) / 2, (box.t + box.b) / 2];
        return { cx, cy, far: Math.min((box.r - box.l) * 0.36, (box.b - box.t) * 0.42), angle: i => -Math.PI / 2 + TAU * i / n };
    };
    return [{
        kind: 'statistik', current: -1,
        punkte(w, h) {
            const { cx, cy, far, angle } = plan(w, h);
            const out = [];
            disc(out, cx, cy, far * 0.09, 160, 1, 1.9);
            for (const r of [0.5, 1]) for (let i = 0; i < 240; i++) out.push([cx + Math.cos(i / 240 * TAU) * far * r, cy + Math.sin(i / 240 * TAU) * far * r, 0.2, 1.4]);
            teile.forEach(([, value], k) => {
                const long = Math.max(0.1, value / max);
                const a = angle(k);
                for (let i = 0; i < 950 * long + 60; i++) {
                    const f = Math.sqrt(noise(k * 811 + i));
                    const side = (noise(k * 1511 + i + 0.5) - 0.5) * TAU / n * 0.5 * (0.35 + 0.65 * f);
                    const r = far * mix(0.12, 1, long * f);
                    out.push([cx + Math.cos(a + side) * r, cy + Math.sin(a + side) * r, 0.25 + 0.7 * f, 1.8]);
                }
            });
            return out;
        },
        orte(w, h) {
            const { cx, cy, far, angle } = plan(w, h);
            return teile.map((_, i) => [cx + Math.cos(angle(i)) * far * 1.16, cy + Math.sin(angle(i)) * far * 1.16]);
        },
    }, 'strahlen', teile.map(([text, value]) => ({ side: 'mittig wert', value: zahl(value), text }))];
}

/* ---------- score against knowledge: a cloud, thin knowledge on the left ---------- */
// at.cube: [confidence, score, name] of every record; zeilen: which of them the rows are
function wolke({ zeilen, current = -1 }, at) {
    const punkte = stock(at, [[0, 0, '']]);
    const many = clamp(Math.floor(4300 / Math.max(1, punkte.length)), 3, 60);
    const plan = (w, h) => {
        const box = room(w, h);
        const r = clamp(Math.sqrt((box.r - box.l) * (box.b - box.t) / Math.max(1, punkte.length)) * 0.16, 2.2, 9);
        return { box, r, spot: ([sure, score]) => [mix(box.l + 12, box.r - 12, sure / 100), mix(box.b - 22, box.t + 14, score / 100)] };
    };
    const near = (x, y, w, h) => {
        const { r, spot } = plan(w, h);
        let [best, far] = [-1, r + 9];
        punkte.forEach((p, i) => { const [px, py] = spot(p); const d = Math.hypot(px - x, py - y); if (d < far) [best, far] = [i, d]; });
        return best;
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const { box, r, spot } = plan(w, h);
            const out = [];
            const [, line] = spot([0, 50]);
            for (let i = 0; i < 130; i++) out.push([mix(box.l, box.r, i / 129), line, 0.4, 1.5]);
            punkte.forEach((p, i) => {
                const [x, y] = spot(p);
                const row = zeilen.indexOf(i);
                const on = current >= 0 && row === current;
                disc(out, x, y, on ? r * 1.7 : r, on ? 120 : many, current >= 0 ? on ? 1 : 0.17 : row >= 0 ? 1 : 0.42, many < 6 ? 2.2 : 1.7);
                if (on) for (let k = 0; k < 90; k++) out.push([x + Math.cos(k / 90 * TAU) * (r * 1.7 + 8), y + Math.sin(k / 90 * TAU) * (r * 1.7 + 8), 1, 1.6]);
            });
            return out;
        },
        orte(w, h) {
            const { box, spot } = plan(w, h);
            return [...(current >= 0 ? [spot(punkte[zeilen[current]])] : [[0, 0]]).map(([x, y]) => [clamp(x, box.l + 60, box.r - 60), y - 18]), [box.l, spot([0, 50])[1]], [box.l, box.b + box.foot - 4], [box.r, box.b + box.foot - 4]];
        },
        treffer: (x, y, w, h) => zeilen.indexOf(near(x, y, w, h)),
        zeiger(x, y, w, h) {
            const i = near(x, y, w, h);
            if (i < 0 || zeilen.indexOf(i) >= 0) return null;
            const [px, py] = plan(w, h).spot(punkte[i]);
            return [px, py - 8, zahl(punkte[i][1]), punkte[i][2]];
        },
    }, 'wolke', [current >= 0 ? { side: 'o wert gross', value: zahl(punkte[zeilen[current]][1]), text: punkte[zeilen[current]][2] } : { side: 'still', text: '' },
        { side: 'schwelle', text: 'Hoch ab 50' }, { side: 'anfang', text: 'Wenig belegt' }, { side: 'schluss', text: 'Gut belegt' }]];
}

/* ---------- abductions: a figure each, standing in the time it happened ---------- */
// stufen: the spans; arten: [name, 0 came back, 1 still held, 2 killed]; werte: per span a figure per kind
const ENDS = ['kam zurück', 'noch gefangen', 'getötet'];
function person(out, x, foot, size, end, light, gap) {
    const inside = (px, py) => Math.hypot(px, py - 0.74) < 0.21 || (px / 0.37) ** 2 + (py / 0.46) ** 2 < 1;
    const step = gap / size;
    const rim = [[0, step], [step, 0], [0, -step], [-step, 0]];
    for (let py = step / 2; py < 0.96; py += step) for (let px = -0.38 - (-0.38 % step); px < 0.4; px += step) {
        if (!inside(px, py)) continue;
        // who was killed is only an outline
        if (end === 2 && py > step && rim.every(([a, b]) => inside(px + a, py + b))) continue;
        out.push([x + px * size, foot - py * size, light * [1, 0.34, 0.42][end], Math.min(2.4, gap * 0.66)]);
    }
    const line = (ax, ay, bx, by) => {
        const count = Math.max(4, Math.round(Math.hypot(bx - ax, by - ay) * size / Math.min(gap, 3)));
        for (let i = 0; i <= count; i++) out.push([x + mix(ax, bx, i / count) * size, foot - mix(ay, by, i / count) * size, light, 1.7]);
    };
    if (end === 1) for (const bar of [-0.42, -0.14, 0.14, 0.42]) line(bar, 0, bar, 1);
    if (end === 2) line(-0.4, 0.04, 0.4, 0.94);
}
function entfuehrt({ stufen, arten, werte, current = -1 }) {
    // those who came back stand below
    const order = arten.map((_, a) => a).sort((a, b) => arten[a][1] - arten[b][1] || a - b);
    const crowd = werte.map(span => order.flatMap(a => Array(span[a]).fill(a)));
    const most = Math.max(1, ...crowd.map(c => c.length));
    const ends = ENDS.map((text, end) => ({ text, end })).filter(({ end }) => arten.some((art, a) => art[1] === end && werte.some(span => span[a] > 0)));
    const plan = (w, h) => {
        const box = room(w, h);
        const [t, foot, head] = [box.t + (box.low ? 2 : 10), 26, box.low ? 18 : 24];
        // as many lanes and mates side by side as make the figures largest
        let best = { size: 0 };
        for (let lanes = 1; lanes < 4; lanes++) for (let per = 1; per < 7; per++) {
            const cols = Math.ceil(stufen.length / lanes);
            const [cw, ch] = [(box.r - box.l) / cols, (box.b - t) / lanes];
            const size = Math.min(cw * 0.94 / per, (ch - foot - head) / Math.ceil(most / per) * 0.92, 96);
            if (size > best.size * 1.04) best = { size, per, cols, cw, ch };
        }
        const { size, per, cols, cw, ch } = best;
        const step = size / 0.92;
        const spare = Math.max(0, ch - foot - head - Math.ceil(most / per) * step) / 2;
        const x = i => box.l + (i % cols + 0.5) * cw;
        const ground = i => t + (Math.floor(i / cols) + 1) * ch - foot - spare;
        return { box, t, cols, cw, ch, size, x, ground, spot: (i, k) => {
            const row = Math.floor(k / per);
            const mates = Math.min(per, crowd[i].length - row * per);
            return [x(i) + (k % per - (mates - 1) / 2) * size, ground(i) - row * step];
        } };
    };
    const legend = (w, h) => room(w, h).low || w < 440 ? { y: 26, size: 20, x: [18, 132, 262] } : { y: 44, size: 30, x: [26, 150, 306] };
    const found = (x, y, w, h) => {
        const { box, t, cols, cw, ch, size, spot } = plan(w, h);
        const [column, lane] = [Math.floor((x - box.l) / cw), Math.floor((y - t) / ch)];
        const i = lane * cols + column;
        if (column < 0 || column >= cols || !crowd[i]) return null;
        return [i, crowd[i].findIndex((_, k) => { const [px, py] = spot(i, k); return Math.abs(x - px) < size / 2 && y < py && y > py - size; })];
    };
    return [{
        // the first labels are the legend, none of them is the chosen row
        kind: 'statistik', current: -1,
        punkte(w, h) {
            const { cw, size, x, ground, spot } = plan(w, h);
            const out = [];
            const people = sum(crowd.map(c => c.length));
            const gap = Math.max(size / 26, 1.8, Math.sqrt(people * size * size * 0.4 / 5200));
            stufen.forEach((_, i) => { for (let k = 0; k < 9; k++) out.push([x(i) + (k / 8 - 0.5) * cw * 0.8, ground(i) + 5, crowd[i].length ? 0.5 : 0.18, 1.5]); });
            crowd.forEach((span, i) => span.forEach((a, k) => {
                const [px, py] = spot(i, k);
                person(out, px, py, size * 0.92, arten[a][1], lit(current, a, 1, 0.22), gap);
            }));
            const at = legend(w, h);
            ends.forEach(({ end }, k) => person(out, at.x[k] + at.size / 2, at.y, at.size, end, 1, 2.2));
            return out;
        },
        orte(w, h) {
            const { cw, cols, size, x, ground, spot } = plan(w, h);
            const every = Math.ceil(54 / cw);
            const at = legend(w, h);
            // what has no room leaves the stage upwards
            return [...ends.map((_, k) => [at.x[k] + at.size + 6, at.y - at.size / 2]),
                ...stufen.map((_, i) => [x(i), i % cols % every ? -999 : ground(i) + 18]),
                ...crowd.map((c, i) => [x(i), c.length && cw > 20 ? spot(i, c.length - 1)[1] - size - 8 : -999])];
        },
        treffer(x, y, w, h) {
            const at = found(x, y, w, h);
            return at && at[1] >= 0 ? crowd[at[0]][at[1]] : -1;
        },
        zeiger(x, y, w, h) {
            const at = found(x, y, w, h);
            if (!at || !crowd[at[0]].length) return null;
            const { size, x: middle, spot } = plan(w, h);
            const parts = arten.map((art, a) => [art[0], werte[at[0]][a]]).filter(p => p[1] > 0).map(([name, n]) => `${name} ${zahl(n)}`);
            return [middle(at[0]), spot(at[0], crowd[at[0]].length - 1)[1] - size, zahl(crowd[at[0]].length), `${stufen[at[0]]}: ${parts.join(', ')}`];
        },
    }, 'entfuehrt', [...ends.map(({ text }) => ({ side: 'anfang', text })), ...stufen.map(text => ({ side: 'mittig grau', text })),
        ...crowd.map(c => ({ side: 'mittig', text: zahl(c.length) }))]];
}

/* ---------- network of kinds: heavy where many ties run ---------- */
function bund({ arten, kanten, current = -1 }) {
    const own = arten.map((_, k) => sum(kanten.filter(e => e[0] === k || e[1] === k).map(e => e[2])));
    const [most, heavy] = [Math.max(1, ...own), Math.max(1, ...kanten.map(e => e[2]))];
    const plan = (w, h) => {
        const box = room(w, h);
        const [cx, cy] = [(box.l + box.r) / 2, (box.t + box.b) / 2 + 4];
        const [rx, ry] = [(box.r - box.l) * 0.38, (box.b - box.t) * 0.41];
        return { cx, spots: arten.map((_, i) => { const a = -Math.PI / 2 + TAU * i / arten.length; return [cx + Math.cos(a) * rx, cy + Math.sin(a) * ry, 6 + 17 * Math.sqrt(own[i] / most)]; }) };
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const { cx, spots } = plan(w, h);
            const cy = sum(spots.map(p => p[1])) / spots.length;
            const out = [];
            const share = 4100 / Math.max(1, sum(kanten.map(e => Math.sqrt(e[2] / heavy))));
            kanten.forEach(([a, b, n], k) => {
                const v = Math.sqrt(n / heavy);
                const on = current < 0 || a === current || b === current;
                const [p, q] = [spots[a], spots[b]];
                for (let i = 0, count = Math.min(520, share * v); i < count; i++) {
                    const u = (noise(k * 401 + i) + t * 0.05) % 1;
                    let [x, y] = a === b
                        // ties within one kind loop beside it
                        ? [p[0] + (p[0] < cx - 1 ? -1 : 1) * (p[2] + 12) + Math.cos(u * TAU) * 15, p[1] + Math.sin(u * TAU) * 15]
                        : [mix(p[0], q[0], u) + (cx - (p[0] + q[0]) / 2) * 0.5 * Math.sin(Math.PI * u), mix(p[1], q[1], u) + (cy - (p[1] + q[1]) / 2) * 0.5 * Math.sin(Math.PI * u)];
                    const wide = 1 + 5.5 * v;
                    out.push([x + (noise(k + i * 3) - 0.5) * wide, y + (noise(k + i * 5 + 0.5) - 0.5) * wide, on ? current < 0 ? 0.25 + 0.5 * v : 0.95 : 0.08, 1.6]);
                }
            });
            spots.forEach(([x, y, r], i) => disc(out, x, y, r, Math.round(40 + r * 7), lit(current, i, 1, 0.45), 1.8));
            return out;
        },
        orte: (w, h) => plan(w, h).spots.map(([x, y, r]) => [x, y - r + 4]),
        treffer: (x, y, w, h) => plan(w, h).spots.findIndex(([px, py, r]) => Math.hypot(px - x, py - y) < r + 16),
    }, 'bund', arten.map((text, i) => ({ side: 'o wert', value: zahl(current < 0 || i === current ? own[i] : sum(kanten.filter(e => (e[0] === current && e[1] === i) || (e[1] === current && e[0] === i)).map(e => e[2]))), text }))];
}

/* ---------- stars: as many rays as ties ---------- */
function sterne({ sterne: list, current = -1 }) {
    const total = Math.max(1, sum(list.map(s => s[1])));
    const per = Math.max(1, Math.ceil(total / 420));
    const most = Math.max(1, ...list.map(s => s[1]));
    const grains = clamp(Math.floor(5000 / (total / per)), 8, 60);
    const plan = (w, h) => fields(list.length, room(w, h)).map((c, i) => ({ ...c, y: (c.t + c.b) / 2 + (h < 420 ? 8 : 16), r: Math.min(c.w * 0.46, (c.h - (h < 420 ? 24 : 56)) / 2, 120) * (0.3 + 0.7 * Math.sqrt(list[i][1] / most)) }));
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const out = [];
            plan(w, h).forEach((c, k) => {
                const light = lit(current, k, 0.75);
                const rays = list[k][1] && Math.max(1, Math.round(list[k][1] / per));
                for (let i = 0; i < rays; i++) {
                    const angle = -Math.PI / 2 + TAU * i / rays;
                    const long = c.r * (0.72 + 0.28 * noise(k * 53 + i));
                    for (let p = 0; p < grains; p++) {
                        const f = (p + 1) / grains;
                        out.push([c.x + Math.cos(angle) * long * f, c.y + Math.sin(angle) * long * f, light * (1 - 0.6 * f), 1.6]);
                    }
                    disc(out, c.x + Math.cos(angle) * long, c.y + Math.sin(angle) * long, k === current ? 3.4 : 2.6, 7, light, 1.9);
                }
                disc(out, c.x, c.y, 7, 46, light, 1.9);
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(c => [c.x, c.y - c.r + 2]),
        treffer: (x, y, w, h) => within(plan(w, h), x, y),
    }, 'sterne', named(list)];
}

/* ---------- moves between the levels: grains jump from step to step ---------- */
function wechsel({ stufen, wege, current = -1 }) {
    const most = Math.max(1, ...wege.map(m => m[2]));
    const plan = (w, h) => {
        const box = room(w, h);
        const wide = (box.r - box.l) / stufen.length;
        return { box, wide, spots: stufen.map((_, i) => [box.l + (i + 0.5) * wide, mix(box.b - 60, box.t + (box.b - box.t) * 0.42, stufen.length > 1 ? i / (stufen.length - 1) : 0)]) };
    };
    const way = (spots, [a, b], u, w) => {
        const [p, q] = [spots[a], spots[b]];
        const up = b > a;
        const lift = (up ? 1 : -1) * (48 + 34 * Math.abs(b - a)) * Math.min(1, w / 460);
        return [mix(p[0], q[0], u) + (up ? -6 : 6), mix(p[1], q[1], u) - (up ? 10 : -14) - Math.sin(Math.PI * u) * lift];
    };
    return [{
        kind: 'statistik', current: wege.length ? 0 : -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { wide, spots } = plan(w, h);
            const out = [];
            spots.forEach(([x, y], i) => {
                for (let p = 0; p < 420; p++) out.push([x + (p % 60 / 59 - 0.5) * wide * 0.8, y + Math.floor(p / 60) * 1.9, 0.7, 1.7]);
            });
            const share = 4300 / Math.max(1, sum(wege.map(m => m[2])));
            wege.forEach((move, k) => {
                const count = Math.max(60, Math.min(1500, share * move[2]));
                const v = Math.sqrt(move[2] / most);
                for (let i = 0; i < count; i++) {
                    const [x, y] = way(spots, move, (noise(k * 701 + i) + t * 0.12) % 1, w);
                    out.push([x + (noise(k + i * 3) - 0.5) * (3 + 16 * v), y + (noise(k + i * 5 + 0.3) - 0.5) * (3 + 16 * v), lit(current, k, 0.35 + 0.5 * noise(i), 0.09), k === current ? 2 : 1.6]);
                }
            });
            return out;
        },
        orte(w, h) {
            const { spots } = plan(w, h);
            const move = wege[Math.max(0, current)];
            return [move ? way(spots, move, 0.5, w) : [0, 0], ...spots.map(([x, y]) => [x, y + 14])];
        },
        treffer(x, y, w, h) {
            const { spots } = plan(w, h);
            let [best, far] = [-1, 20];
            wege.forEach((move, k) => { for (let i = 1; i < 20; i++) { const [px, py] = way(spots, move, i / 20, w); const d = Math.hypot(px - x, py - y); if (d < far) [best, far] = [k, d]; } });
            return best;
        },
    }, 'wechsel', [wege.length ? { side: 'o wert gross', value: zahl(wege[Math.max(0, current)][2]), text: '' } : { side: 'still', text: '' }, ...stufen.map(text => ({ side: 'u wert', text }))]];
}

/* ---------- routes: grains on their way, thick where more is moved ---------- */
// wege: [name, average, sightings]
function strassen({ wege, current = -1 }) {
    const [most, seen] = [Math.max(1, ...wege.map(r => r[1])), Math.max(1, ...wege.map(r => r[2]))];
    const plan = (w, h) => {
        const box = room(w, h);
        const gap = (box.b - box.t) / wege.length;
        return { box, gap, l: box.l + (box.low ? 44 : 112), y: (k, u) => box.t + (k + 0.62) * gap + Math.sin(u * 6 + k * 1.9) * gap * 0.2 + Math.sin(u * 13 + k) * gap * 0.06 };
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const { box, gap, l, y } = plan(w, h);
            const out = [];
            const budget = 5600 / Math.max(1, sum(wege.map(r => 0.35 + r[1] / most)));
            wege.forEach(([, average, count], k) => {
                const wide = 2 + (gap * 0.42 - 2) * average / most;
                const speed = 0.035 + 0.05 * count / seen;
                for (let i = 0, all = Math.floor(budget * (0.35 + average / most)); i < all; i++) {
                    const edge = i % 7 === 0;
                    const u = edge ? noise(k * 97 + i) : (noise(k * 97 + i) + t * speed) % 1;
                    const off = edge ? (i % 2 ? 1 : -1) * (wide / 2 + 3) : (noise(k * 41 + i + 0.5) - 0.5) * wide;
                    out.push([mix(l, box.r, u), y(k, u) + off, lit(current, k, edge ? 0.35 : 0.35 + 0.6 * noise(i), 0.12) * (edge ? 0.7 : 1), edge ? 1.4 : k === current ? 2.2 : 1.8]);
                }
            });
            return out;
        },
        orte(w, h) {
            const { box, y } = plan(w, h);
            return wege.map((_, k) => [box.l + (box.low ? 18 : 48), y(k, 0)]);
        },
        treffer(x, y, w, h) {
            const { box, gap, y: at } = plan(w, h);
            const u = (x - box.l) / (box.r - box.l);
            return u < 0 || u > 1 ? -1 : wege.findIndex((_, k) => Math.abs(at(k, u) - y) < gap * 0.45);
        },
    }, 'strassen', wege.map(([text, average]) => ({ side: 'mittig wert', value: average.toLocaleString('de-DE', { maximumFractionDigits: 1 }), text }))];
}

/* ---------- money and food: one stream in, one out, one glass between ---------- */
// schichten: what lies in the glass, bottom first; current 0 in, 1 out, from 2 on a layer
function becken({ rein, raus, schichten = [], texte, current = -1 }) {
    const most = Math.max(1, rein, raus);
    const level = rein + raus > 0 ? clamp(rein / (rein + raus), 0.08, 0.94) : 0.06;
    const held = Math.max(1, sum(schichten.map(s => s[1])));
    const plan = (w, h) => {
        const box = room(w, h);
        const wide = Math.min((box.r - box.l) * 0.46, (box.b - box.t) * 0.62);
        const cx = (box.l + box.r) / 2;
        const [t, b] = [box.t + (box.b - box.t) * 0.3, box.b - (box.b - box.t) * 0.1];
        return { box, l: cx - wide / 2, r: cx + wide / 2, t, b, top: mix(b - 5, t + 8, level) };
    };
    return [{
        kind: 'statistik', current: current < 2 ? current : -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { box, l, r, t: rim, b, top } = plan(w, h);
            const out = [];
            const glass = [[l - 5, rim - 6], [l, rim + 10], [l + 7, b - 12], [l + 20, b], [r - 20, b], [r - 7, b - 12], [r, rim + 10], [r + 5, rim - 6]];
            thread(out, glass, 860, 1, 0.8);
            for (let i = 0; i < 2900; i++) {
                const v = noise(i + 700);
                const y = mix(b - 5, top, v);
                // slow waves on the surface
                const x = mix(l + 9, r - 9, noise(i));
                let [below, k] = [v * held, 0];
                while (k < schichten.length - 1 && below > schichten[k][1]) below -= schichten[k++][1];
                const shade = schichten.length > 1 ? (k % 2 ? 0.9 : 0.4) : 0.6;
                out.push([x, y + Math.sin(x * 0.045 + t * 2) * 3 * v, current >= 2 && current - 2 < schichten.length ? k === current - 2 ? 1 : 0.12 : current >= 0 ? shade * 0.45 : shade, 1.8]);
            }
            const stream = (share, on, path, seed) => {
                const wide = 3 + 22 * share;
                for (let i = 0, count = share > 0 ? 260 + 850 * share : 0; i < count; i++) {
                    const u = (noise(seed + i) + t * 0.42) % 1;
                    const [x, y] = path(u);
                    out.push([x + (noise(seed + i + 0.5) - 0.5) * wide * (1 - u * 0.35), y + (noise(seed + i + 0.8) - 0.5) * 5, current < 0 ? 0.85 : on ? 1 : 0.13, on ? 2.1 : 1.8]);
                }
            };
            const into = mix(l, r, 0.32);
            stream(rein / most, current === 0, u => u < 0.42 ? [mix(box.l, into, ease(u / 0.42)), mix(box.t - 10, box.t + 16, (u / 0.42) ** 2)] : [into, mix(box.t + 16, top, ((u - 0.42) / 0.58) ** 1.4)], 100);
            stream(raus / most, current === 1, u => u < 0.3 ? [mix(r - 4, r + (box.r - r) * 0.42, u / 0.3), b - 34 + 6 * u] : [mix(r + (box.r - r) * 0.42, box.r - 14, ease((u - 0.3) / 0.7)), mix(b - 32, box.b + 26, ((u - 0.3) / 0.7) ** 1.7)], 5000);
            return out;
        },
        orte(w, h) {
            const { box, r, b, top, l } = plan(w, h);
            return [[Math.min(box.low ? mix(l, r, 0.32) + 64 : mix(l, r, 0.62), box.r - 60), box.t + 38], [box.r - 34, b - 44], [(l + r) / 2, (top + b) / 2]];
        },
        treffer(x, y, w, h) {
            const { l, r, t: rim, b, top } = plan(w, h);
            if (x < r && y < rim) return 0;
            if (x > r && y > rim) return 1;
            if (x < l || x > r || y < top || y > b || schichten.length < 2) return -1;
            return y > mix(b, top, schichten[0][1] / held) ? 2 : 3;
        },
    }, 'becken', [{ side: 'mittig wert', value: texte[0][1], text: texte[0][0] }, texte[1][1] ? { side: 'mittig wert', value: texte[1][1], text: texte[1][0] } : { side: 'still', text: '' }, current >= 2 || (current === 1 && !raus) ? { side: 'mittig wert gross', value: texte[current][1], text: texte[current][0] } : { side: 'still', text: '' }]];
}

/* ---------- limits: a glass per rank, too much runs over ---------- */
function glaeser({ glaeser: list, current = -1 }) {
    const plan = (w, h) => fields(list.length, room(w, h)).map(c => {
        const wide = Math.min(c.w * 0.5, (c.h - 60) * 0.62, 90);
        return { ...c, half: wide / 2, high: Math.min(wide * 1.45, c.h - (h < 420 ? 34 : 66)) };
    });
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const out = [];
            const each = Math.floor(5400 / list.length);
            plan(w, h).forEach((c, k) => {
                const [, used, limit] = list[k];
                const light = lit(current, k, 0.8);
                const share = limit > 0 ? used / limit : used > 0 ? 1.2 : 0;
                const top = c.b - c.high;
                thread(out, [[c.x - c.half, top], [c.x - c.half * 0.8, c.b], [c.x + c.half * 0.8, c.b], [c.x + c.half, top]], Math.min(320, Math.floor(each * 0.3)), 0.8, light);
                for (let i = 0, count = Math.min(900, each * 0.62) * Math.min(1, share); i < count; i++) {
                    const v = noise(k * 331 + i) * Math.min(1, share);
                    out.push([c.x + (noise(k * 173 + i + 0.5) - 0.5) * 2 * (c.half * mix(0.8, 1, v) - 5), c.b - 4 - v * (c.high - 6), light * (0.45 + 0.4 * noise(i)), 1.8]);
                }
                if (share > 1) for (let i = 0; i < 160; i++) {
                    const u = noise(k * 7 + i);
                    out.push([c.x + (i % 2 ? 1 : -1) * (c.half + 3 + noise(i + 5) * 9 * u), mix(top - 5, c.b, u * u), light, 1.8]);
                }
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(c => [c.x, c.b - c.high]),
        treffer: (x, y, w, h) => within(plan(w, h), x, y),
    }, 'glaeser', list.map(([text, used, limit]) => ({ side: 'o wert', value: limit > 0 ? `${Math.round(100 * used / limit)} %` : zahl(used), text }))];
}

/* ---------- people: heads, a row per rank or sized by their share ---------- */
function head(out, x, y, s, count, light) {
    for (let i = 0; i < count; i++) {
        if (i % 5 < 2) {
            const far = 0.27 * s * Math.sqrt(noise(i));
            out.push([x + Math.cos(i * GOLD) * far, y - 0.66 * s + Math.sin(i * GOLD) * far, light, 1.7]);
        } else {
            // shoulders
            const u = noise(i + 0.3) * 2 - 1;
            out.push([x + u * 0.46 * s, y - noise(i + 0.6) * Math.sqrt(1 - u * u) * 0.36 * s, light * 0.8, 1.7]);
        }
    }
}

function koepfe({ reihen, gross = false, current = -1 }) {
    const counts = reihen.map(r => r[1]);
    const most = Math.max(1, ...counts);
    // one head for several when a row is long
    const per = Math.max(1, Math.ceil(most / 26));
    const heads = counts.map(n => n && Math.max(1, Math.round(n / per)));
    const plan = (w, h) => {
        const box = room(w, h);
        if (gross) return fields(reihen.length, box).map((c, i) => ({ x: c.x, y: c.b - 6, w: c.w, t: c.t, b: c.b, s: Math.min(c.w * 0.92, c.h - (box.low ? 22 : 54)) * (0.22 + 0.78 * Math.sqrt(counts[i] / most)) }));
        const high = (box.b - box.t) / reihen.length;
        const left = box.low ? 104 : 118;
        const s = Math.min(high * 0.94, (box.r - box.l - left) / Math.max(...heads, 1) * 1.02, 64);
        return reihen.map((_, i) => ({ x: (box.l + left + box.r) / 2, y: box.t + (i + 0.9) * high, high, s, l: box.l }));
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const out = [];
            const rows = plan(w, h);
            const each = clamp(Math.floor(5600 / (gross ? reihen.length : Math.max(1, sum(heads)))), 12, gross ? 700 : 170);
            rows.forEach((row, k) => {
                const light = lit(current, k, 0.8);
                if (gross) return void (counts[k] ? head(out, row.x, row.y, row.s, Math.floor(each * (0.3 + 0.7 * counts[k] / most)), light) : out.push([row.x, row.y, 0.2, 2]));
                for (let i = 0; i < heads[k]; i++) head(out, row.x + (i - (heads[k] - 1) / 2) * row.s * 0.98, row.y, row.s, each, light * (0.8 + 0.2 * (i % 2)));
                if (!heads[k]) for (let i = 0; i < 30; i++) out.push([row.x + (i - 15) * 3, row.y, 0.2, 1.5]);
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(r => gross ? [r.x, r.y - r.s * 0.93] : [r.l, r.y + 2]),
        treffer: (x, y, w, h) => plan(w, h).findIndex(r => gross ? Math.abs(x - r.x) < r.w / 2 && y > r.t - 20 && y < r.b + 10 : y > r.y - r.high * 0.95 && y < r.y + r.high * 0.05),
    }, 'koepfe', reihen.map(([text, n]) => gross ? { side: 'o wert', value: zahl(n), text } : { side: 'schwelle rang', value: '', text: `${text} ${zahl(n)}` })];
}

/* ---------- usage: footprints wear a path ---------- */
// stumm: paths without figures, for what hardly anybody uses
function pfade({ wege, stumm = false, current = -1 }) {
    const most = Math.max(stumm ? 24 : 1, ...wege.map(r => r[1]));
    const plan = (w, h) => {
        const box = room(w, h);
        const wide = (box.r - box.l) / wege.length;
        return { box, wide, x: (k, u) => box.l + (k + 0.5) * wide + Math.sin(u * 4.4 + k * 1.3) * wide * 0.17, y: u => mix(box.b, box.t + 34, u) };
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const { wide, x, y, box } = plan(w, h);
            const out = [];
            const long = box.b - box.t - 34;
            const steps = Math.floor(long / (box.low ? 24 : 36));
            wege.forEach(([, n], k) => {
                const v = n / most;
                const light = lit(current, k, 0.45 + 0.5 * v);
                // trodden ground
                for (let i = 0, all = 420 * v; i < all; i++) {
                    const u = noise(k * 61 + i);
                    out.push([x(k, u) + (noise(k * 67 + i + 0.5) + noise(i + 0.2) - 1) * wide * (0.12 + 0.3 * v), y(u), light * 0.4, 1.6]);
                }
                const shown = n ? Math.max(1, Math.round(steps * (0.2 + 0.8 * Math.sqrt(v)))) : 0;
                const grains = clamp(Math.floor(4300 / wege.length / Math.max(1, shown)), 8, 46);
                const s = box.low ? 0.9 : Math.min(1.7, wide / 44);
                for (let i = 0; i < shown; i++) {
                    const u = (i + 0.5) / steps;
                    const [px, py] = [x(k, u) + (i % 2 ? 1 : -1) * 6.5 * s, y(u)];
                    const lean = Math.atan2(x(k, u + 0.03) - x(k, u), long * 0.03);
                    for (let p = 0; p < grains; p++) {
                        // sole and heel
                        const heel = p % 4 === 0;
                        const [a, far] = [p * GOLD, Math.sqrt((p + 0.5) / grains)];
                        const [dx, dy] = [Math.cos(a) * far * (heel ? 2.4 : 3.6) * s, (Math.sin(a) * far * (heel ? 2.4 : 6) + (heel ? 10 : -2)) * s];
                        out.push([px + dx * Math.cos(lean) - dy * Math.sin(lean), py + dx * Math.sin(lean) + dy * Math.cos(lean), light, 1.7]);
                    }
                }
            });
            return out;
        },
        orte(w, h) {
            const { box, x, y } = plan(w, h);
            const steps = Math.floor((box.b - box.t - 34) / (box.low ? 24 : 36));
            return wege.map(([, n], k) => { const u = Math.round(steps * (0.2 + 0.8 * Math.sqrt(n / most))) / steps; return [x(k, u), y(u) - 2]; });
        },
        treffer(x, y, w, h) {
            const { box, wide } = plan(w, h);
            const k = Math.floor((x - box.l) / wide);
            return k >= 0 && k < wege.length && y > box.t && y < box.b + 10 ? k : -1;
        },
    }, 'pfade', wege.map(([text, n], k) => ({ side: 'o wert', value: stumm ? '' : zahl(n), text: k === current || wege.length < 4 ? text : '' }))];
}

/* ---------- load times: runners, the fastest is already there ---------- */
// bahnen: [name, milliseconds, text]
function laeufer({ bahnen, current = -1 }) {
    const first = Math.min(...bahnen.map(b => b[1]));
    // log scale keeps slow ones on the track
    const spread = Math.log(Math.max(5, Math.max(...bahnen.map(b => b[1])) / first));
    const place = ms => clamp(1 - 0.78 * Math.log(ms / first) / spread, 0.2, 1);
    const plan = (w, h) => {
        const box = room(w, h);
        const high = (box.b - box.t) / bahnen.length;
        return { box, high, goal: box.r - 34, x: ms => mix(box.l + 22, box.r - 34, place(ms)), y: k => box.t + (k + 0.86) * high, s: Math.min(high * 0.56, 44) };
    };
    // a figure leaning forward, legs apart
    const body = [[[0.1, -0.84], [-0.06, -0.42]], [[-0.06, -0.42], [0.22, -0.26], [0.12, 0]], [[-0.06, -0.42], [-0.26, -0.22], [-0.5, -0.24]], [[0.07, -0.74], [0.32, -0.56], [0.46, -0.7]], [[0.07, -0.74], [-0.2, -0.64], [-0.26, -0.44]]];
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const { box, high, goal, x, y, s } = plan(w, h);
            const out = [];
            for (let i = 0; i < 260; i++) out.push([goal + (i % 2 ? 5 : 0), mix(box.t, box.b, i / 259), i % 16 < 8 ? 0.75 : 0.25, 2]);
            bahnen.forEach(([, ms], k) => {
                const light = lit(current, k, 0.9);
                const [px, py] = [x(ms), y(k)];
                for (let i = 0; i < 70; i++) out.push([mix(box.l, box.r, i / 69), py + 4, 0.18, 1.4]);
                const swing = 1 + 0.12 * Math.sin(t * 9 + k * 2);
                disc(out, px + 0.17 * s, py - 1.02 * s, 0.15 * s, 34, light, 1.8);
                body.forEach((part, i) => thread(out, part.map(([a, b]) => [px + a * s * (i ? swing : 1), py + b * s]), 46, 0.05 * s, light, 1.8, i * 100));
                // dust behind
                for (let i = 0, all = Math.min(320, 2400 / bahnen.length); i < all; i++) {
                    const back = (noise(k * 83 + i) + t * 0.25) % 1;
                    out.push([mix(px - 0.3 * s, box.l, back), py - noise(k * 89 + i + 0.5) * high * 0.4 * (0.25 + 0.75 * back * (1 - back) * 3), light * 0.55 * (1 - back), 1.6]);
                }
            });
            return out;
        },
        orte(w, h) {
            const { box, x, y, s } = plan(w, h);
            return bahnen.map(([, ms], k) => [clamp(x(ms) - s * 0.9, box.l + 6, box.r), y(k) - s * 0.5]);
        },
        treffer(x, y, w, h) {
            const { box, high } = plan(w, h);
            const k = Math.floor((y - box.t) / high);
            return k >= 0 && k < bahnen.length && x > box.l && x < box.r ? k : -1;
        },
    }, 'laeufer', bahnen.map(([, , text]) => ({ side: 'l bahn', text }))];
}

/* ---------- reports: sheets along a path, the newest in front ---------- */
function blaetter({ namen, current = 0 }) {
    const n = namen.length;
    const plan = (w, h) => {
        const box = room(w, h);
        return namen.map((_, i) => {
            const f = n > 1 ? i / (n - 1) : 0;
            const size = (box.b - box.t) * mix(0.5, 0.2, Math.sqrt(f)) * (box.low ? 1.2 : 1);
            const off = (box.r - box.l) * mix(0.24, 0.12, f) * (n === 1 ? 0 : i % 2 ? 1 : -1);
            return { size, x: (box.l + box.r) / 2 + off, y: mix(box.b - size * 0.52, box.t + size * 0.55, Math.pow(f, 0.8)) };
        });
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const spots = plan(w, h);
            const out = [];
            if (n > 1) thread(out, curve(spots.map(s => [s.x, s.y])), 700, 1.4, 0.35);
            const all = sum(spots.map(s => s.size));
            spots.forEach(({ x, y, size }, k) => {
                const light = lit(current, k, 0.85, 0.32);
                const [a, b, lean] = [size * 0.37, size * 0.5, (k % 2 ? 1 : -1) * 0.07];
                const turn = ([dx, dy]) => [x + dx * Math.cos(lean) - dy * Math.sin(lean), y + dx * Math.sin(lean) + dy * Math.cos(lean)];
                const many = 4700 * size / all;
                thread(out, [[-a, -b], [a, -b], [a, b], [-a, b], [-a, -b]].map(turn), Math.floor(many * 0.42), 0.8, light, 1.7);
                for (let line = 0; line < 6; line++) {
                    const long = line ? [1, 0.86, 0.94, 0.7, 0.4][line - 1] : 0.55;
                    thread(out, [[-a * 0.74, -b * 0.7 + line * b * 0.27], [-a * 0.74 + a * 1.48 * long, -b * 0.7 + line * b * 0.27]].map(turn), Math.floor(many * 0.09), line ? 0.7 : 2, light * (line ? 0.7 : 1), 1.6, line * 50);
                }
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(s => [s.x, s.y - s.size * 0.5]),
        treffer: (x, y, w, h) => plan(w, h).findIndex(s => Math.abs(x - s.x) < s.size * 0.42 && Math.abs(y - s.y) < s.size * 0.55),
    }, 'blaetter', namen.map((text, i) => ({ side: i && n > 4 ? 'o still' : 'o', text }))];
}

/* ---------- chronicle: the thread of the window with a knot per span ---------- */
// at.cube: { werte, namen, neu } with neu as the part of the window already seen; at: place of the row's event
function chronik({ at: event = -1, text = '' }, at) {
    const { werte, namen, neu = 1 } = stock(at, { werte: [0], namen: [''] });
    const max = Math.max(1, ...werte);
    const plan = (w, h) => {
        const box = room(w, h);
        const rows = box.low ? 2 : 4;
        const high = (box.b - box.t) / rows;
        const turn = Math.min(high / 2, 60);
        const [from, to] = [box.l + turn * 0.8, box.r - turn * 0.8 - 6];
        const points = [];
        for (let r = 0; r < rows; r++) {
            const y = box.t + (r + 0.5) * high;
            const [a, b] = r % 2 ? [to, from] : [from, to];
            for (let i = 0; i <= 40; i++) points.push([mix(a, b, i / 40), y + Math.sin(i / 40 * TAU + r) * high * 0.07]);
            if (r < rows - 1) points.push(...arc(b, y + high / 2, turn * 0.8, high / 2, -Math.PI / 2, r % 2 ? -Math.PI * 1.5 : Math.PI / 2, 14).slice(1, -1));
        }
        const lengths = [0];
        for (let i = 1; i < points.length; i++) lengths.push(lengths[i - 1] + Math.hypot(points[i][0] - points[i - 1][0], points[i][1] - points[i - 1][1]));
        const total = lengths.at(-1);
        // the newest end is on top
        const spot = u => {
            const far = (1 - clamp(u, 0, 1)) * total;
            let i = 1;
            while (i < lengths.length - 1 && lengths[i] < far) i++;
            const f = (far - lengths[i - 1]) / (lengths[i] - lengths[i - 1] || 1);
            return [mix(points[i - 1][0], points[i][0], f), mix(points[i - 1][1], points[i][1], f)];
        };
        return { spot, knots: werte.map((n, i) => [...spot((i + 0.5) / werte.length), n ? 2.5 + Math.min(15, high * 0.2) * Math.sqrt(n / max) : 0]) };
    };
    const near = (x, y, w, h) => {
        let [best, far] = [-1, 20];
        plan(w, h).knots.forEach(([px, py, r], i) => { const d = Math.hypot(px - x, py - y) - r; if (d < far) [best, far] = [i, d]; });
        return best;
    };
    return [{
        kind: 'statistik', current: event >= 0 ? 0 : -1,
        punkte(w, h) {
            const { spot, knots } = plan(w, h);
            const out = [];
            for (let i = 0; i < 1500; i++) {
                const u = i / 1499;
                const [x, y] = spot(u);
                out.push([x + (noise(i) - 0.5) * 2.4, y + (noise(i + 0.5) - 0.5) * 2.4, u >= neu ? 0.95 : 0.4, 1.6]);
            }
            const each = clamp(3600 / werte.length, 14, 90);
            knots.forEach(([x, y, r], i) => {
                if (!r) return;
                const fresh = (i + 1) / werte.length > neu;
                disc(out, x, y, r, Math.round(each * (0.35 + 0.65 * r / 17)), fresh ? 1 : 0.5, 1.8);
                // new ones shine
                if (fresh) for (let k = 0; k < 26; k++) { const a = k / 26 * TAU; const far = r + 4 + 7 * noise(i * 17 + k); out.push([x + Math.cos(a) * far, y + Math.sin(a) * far, 0.55, 1.5]); }
            });
            if (event >= 0) {
                const [x, y] = spot(event);
                disc(out, x, y, 8, 110, 1, 2);
                for (let i = 0; i < 120; i++) out.push([x + Math.cos(i / 120 * TAU) * 15, y + Math.sin(i / 120 * TAU) * 15, 1, 1.7]);
            }
            return out;
        },
        orte(w, h) {
            const { spot } = plan(w, h);
            const [x, y] = event >= 0 ? spot(event) : [0, 0];
            return [[clamp(x, 60, w - 60), y - 8], spot(1), spot(0)];
        },
        treffer: near,
        zeiger(x, y, w, h) {
            const i = near(x, y, w, h);
            if (i < 0) return null;
            const [px, py, r] = plan(w, h).knots[i];
            return [px, py - r, zahl(werte[i]), namen[i]];
        },
    }, 'chronik', [event >= 0 ? { side: 'o', text } : { side: 'still', text: '' }, { side: 'still', text: '' }, { side: 'still', text: '' }]];
}

/* ---------- changes: the sheet turns from before to after ---------- */
function wende({ felder = 1 }) {
    const plan = (w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) * 0.8, (box.r - box.l) * 0.72);
        return { cx: (box.l + box.r) / 2, cy: (box.t + box.b) / 2, high, wide: high * 0.62 };
    };
    return [{
        kind: 'statistik', current: 1, lebendig: true,
        punkte(w, h, t = 0) {
            const { cx, cy, high, wide } = plan(w, h);
            const out = [];
            const rows = clamp(felder, 1, 7);
            // three states of one sheet: flat on the left, upright, flat on the right
            const page = (turn, light, count, seed) => {
                const side = Math.cos(turn);
                const lift = Math.sin(turn) * high * 0.1;
                const at = (u, v) => [cx + side * u * wide, cy + (v - 0.5) * high - lift * u];
                thread(out, [at(0, 0), at(1, 0), at(1, 1), at(0, 1)], count, 0.9, light, 1.7, seed);
                for (let r = 0; r < 8; r++) {
                    const changed = r < rows;
                    const long = 0.5 + 0.34 * noise(r + 3);
                    thread(out, [at(0.12, 0.14 + r * 0.1), at(0.12 + long, 0.14 + r * 0.1)], Math.floor(count * (changed ? 0.13 : 0.05)), changed ? 1.7 : 0.7, light * (changed ? 1 : 0.45), 1.6, seed + r * 60);
                }
            };
            page(Math.PI, 0.3, 700, 10);
            const swing = 0.5 + 0.08 * Math.sin(t * 1.4);
            page(Math.PI * (swing + 0.13), 0.22, 300, 3000);
            page(Math.PI * (swing - 0.1), 0.45, 380, 5000);
            page(0, 1, 1100, 7000);
            for (let i = 0; i < 160; i++) out.push([cx + (noise(i) - 0.5) * 2, cy + (i / 159 - 0.5) * high, 0.9, 1.8]);
            return out;
        },
        orte(w, h) {
            const { cx, cy, high, wide } = plan(w, h);
            return [[cx - wide * 0.5, cy + high / 2 + 2], [cx + wide * 0.5, cy + high / 2 + 2]];
        },
    }, 'wende', [{ side: 'u', text: 'Vorher' }, { side: 'u', text: 'Nachher' }]];
}

/* ---------- situation: a calm swarm, the conspicuous ones leave it ---------- */
// current 1 agents, 3 the dark hours, 4 those who left
function ausbruch({ agenten, weg, nacht, current = -1 }) {
    const plan = (w, h) => {
        const box = room(w, h);
        const size = Math.min(box.r - box.l, box.b - box.t);
        return { cx: (box.l + box.r) / 2 - (weg ? size * 0.07 : 0), cy: (box.t + box.b) / 2 + size * 0.04, r: size * 0.36, size };
    };
    const shown = Math.min(weg, 9);
    // they fly off to the upper right, one behind the other
    const flight = ({ cx, cy, r, size }, k) => { const a = -1.15 + (k % 5) * 0.36 + (k > 4 ? 0.18 : 0); const far = r + size * (0.12 + 0.05 * (k * 2 % 3)); return [cx + Math.cos(a) * far, cy + Math.sin(a) * far, a, far - r]; };
    return [{
        kind: 'statistik', current: current === 4 ? 0 : -1, lebendig: true,
        punkte(w, h, t = 0) {
            const at = plan(w, h);
            const { cx, cy, r } = at;
            const out = [];
            // where the shadow ends so that it covers that share of the disc
            let shade = -1;
            while (shade < 1 && (Math.acos(-shade) + shade * Math.sqrt(1 - shade * shade)) / Math.PI < nacht) shade += 0.01;
            for (let i = 0; i < 4500; i++) {
                const far = Math.sqrt(noise(i));
                const angle = TAU * noise(i + 0.5) + t * 0.09 * (1.3 - far);
                const [u, v] = [Math.cos(angle) * far, Math.sin(angle) * far * (0.94 + 0.04 * Math.sin(angle * 3 + t * 0.6))];
                // the share of the night lies on the left side
                const dark = current === 3 && u < shade;
                const light = current === 3 ? dark ? 1 : 0.13 : current === 1 || current === 4 ? 0.14 : 0.22 + 0.4 * (1 - far) + 0.2 * noise(i + 3);
                out.push([cx + u * r, cy + v * r, light, dark ? 2.1 : 1.6]);
            }
            const people = Math.min(agenten, 60);
            for (let k = 0; k < people; k++) {
                const [far, angle] = [Math.sqrt((k + 0.5) / people) * 0.92, k * GOLD + t * 0.05];
                disc(out, cx + Math.cos(angle) * far * r, cy + Math.sin(angle) * far * r, current === 1 ? 5.5 : 3.4, current === 1 ? 26 : 12, current === 1 ? 1 : current < 0 ? 0.95 : 0.3, 1.8);
            }
            for (let k = 0; k < shown; k++) {
                const [x, y, a, long] = flight(at, k);
                const light = current < 0 || current === 4 ? 1 : 0.35;
                disc(out, x, y, 8, 80, light, 2);
                for (let i = 0; i < 80; i++) { const back = noise(k * 31 + i); out.push([x - Math.cos(a) * back * long * 1.3 + (noise(i + 2) - 0.5) * 6 * (1 - back), y - Math.sin(a) * back * long * 1.3 + (noise(i + 4) - 0.5) * 6 * (1 - back), light * 0.7 * (1 - back), 1.6]); }
            }
            return out;
        },
        orte(w, h) { const at = plan(w, h); return [shown ? flight(at, 0).slice(0, 2) : [at.cx, at.cy]]; },
        treffer(x, y, w, h) {
            const at = plan(w, h);
            for (let k = 0; k < shown; k++) { const [px, py] = flight(at, k); if (Math.hypot(px - x, py - y) < 22) return 4; }
            return Math.hypot(at.cx - x, at.cy - y) < at.r ? 1 : -1;
        },
    }, 'ausbruch', [{ side: weg ? 'o wert' : 'still', value: zahl(weg), text: weg === 1 ? 'fällt auf' : 'fallen auf' }]];
}

/* ---------- profile: a fingerprint, its ridges are habits ---------- */
// arten: [name, count], one band of ridges each; bruch: share outside duty hours, breaks the ridges
const RIDGES = 17;
// the whole print once, ridge by ridge; how large it is on a stage follows from its own edges
const PRINT = (() => {
    const out = [];
    for (let r = 0; r < RIDGES; r++) {
        const f = (r + 0.6) / RIDGES;
        for (let i = 0, count = Math.floor(70 + 470 * f); i < count; i++) {
            const a = TAU * i / count;
            // ovals that lean and swirl inside, longer towards the root of the finger
            const bend = 1 + 0.055 * Math.sin(2 * a + f * 6) + 0.03 * Math.sin(3 * a - f * 10);
            const long = Math.sin(a) > 0 ? 0.16 * f * Math.sin(a) ** 3 : 0;
            out.push([Math.cos(a) * f * bend * 0.7, (Math.sin(a) * f * bend + long) * 0.86, r, Math.floor(i / count * (6 + 16 * f)), noise(i), noise(i + 0.5)]);
        }
    }
    const [xs, ys] = [out.map(p => p[0]), out.map(p => p[1])];
    const edges = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
    return { points: out, wide: edges[1] - edges[0], high: edges[3] - edges[2], x: (edges[0] + edges[1]) / 2, y: (edges[2] + edges[3]) / 2 };
})();

function finger({ arten, bruch, current = -1 }) {
    const total = Math.max(1, sum(arten.map(a => a[1])));
    const kinds = [];
    arten.forEach(([, n], k) => { for (let i = 0, all = Math.max(1, Math.round(RIDGES * n / total)); i < all && kinds.length < RIDGES; i++) kinds.push(k); });
    while (kinds.length < RIDGES && arten.length) kinds.push(0);
    kinds.sort((a, b) => a - b);
    const plan = (w, h) => {
        const box = room(w, h);
        const size = Math.min((box.r - box.l - 8) / PRINT.wide, (box.b - box.t - 8) / PRINT.high);
        return { size, cx: (box.l + box.r) / 2 - PRINT.x * size, cy: (box.t + box.b) / 2 - PRINT.y * size };
    };
    return [{
        kind: 'statistik', current: -1,
        punkte(w, h) {
            const { cx, cy, size } = plan(w, h);
            return PRINT.points.map(([x, y, r, part, a, b]) => {
                // a break where the agent leaves the habit
                const gap = noise(r * 71 + part) < bruch * 0.8;
                return [cx + x * size + (a - 0.5) * 2.2, cy + y * size + (b - 0.5) * 2.2, gap ? 0.06 : lit(current, kinds[r], 0.5 + 0.45 * noise(r * 5), 0.15), current === kinds[r] ? 2.4 : 2];
            });
        },
        orte: () => [],
        treffer(x, y, w, h) {
            const { cx, cy, size } = plan(w, h);
            const f = Math.hypot((x - cx) / size / 0.7, (y - cy) / size / 0.94);
            return f < 1 && arten.length ? kinds[Math.min(RIDGES - 1, Math.floor(f * RIDGES))] : -1;
        },
    }, 'finger', []];
}

/* ---------- findings: all swim one way, one does not ---------- */
function gegenstrom({ grad = 1, platz = 0 }) {
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            const out = [];
            const [cx, cy] = [mix(box.l, box.r, 0.42 + 0.16 * noise(platz + 1)), mix(box.t, box.b, 0.36 + 0.28 * noise(platz + 5))];
            const fish = (x, y, s, dir, light, count) => {
                for (let p = 0; p < count; p++) {
                    const u = p / (count - 1);
                    // body and tail
                    const [dx, dy] = p % 5 ? [(u * 2 - 1) * s, (noise(p) - 0.5) * s * 0.75 * Math.sin(Math.PI * clamp(u * 1.02, 0, 1))] : [-s * (1 + 0.42 * noise(p + 3)), (noise(p + 8) - 0.5) * s * 0.95];
                    out.push([x + dir * dx, y + dy, light, s > 20 ? 2 : 1.6]);
                }
            };
            for (let k = 0; k < 205; k++) {
                const u = (noise(k) + t * 0.035 * (0.8 + 0.4 * noise(k + 0.5))) % 1;
                // they come and go at the edges, nobody is cut
                const x = mix(box.l - 2, box.r + 4, u);
                const there = clamp(Math.min(u, 1 - u) * 14, 0, 1);
                let y = mix(box.t, box.b, noise(k + 0.25)) + Math.sin(u * 8 + k) * 5;
                // they part around the one
                const [dx, dy] = [x - cx, y - cy];
                const near = Math.exp(-(dx * dx) / 5200 - (dy * dy) / 3600);
                y += (dy < 0 ? -1 : 1) * near * 52;
                fish(x, clamp(y, box.t - 8, box.b + 8), 10, 1, (0.32 + 0.2 * noise(k + 9)) * there, 26);
            }
            fish(cx, cy + Math.sin(t * 2.4) * 3, 24 + 5 * grad, -1, 1, 420);
            return out;
        },
        orte: () => [],
    }, 'gegenstrom', []];
}

/* ---------- rules: trip wires, a hit makes one vibrate ---------- */
// draehte: [active, hits]
function draehte({ draehte: list, current = -1 }) {
    const plan = (w, h) => { const box = room(w, h); const gap = Math.min((box.b - box.t) / list.length, 92); const t = (box.t + box.b - gap * list.length) / 2; return { box, gap, y: k => t + (k + 0.6) * gap }; };
    return [{
        kind: 'statistik', current, lebendig: list.some(d => d[0] && d[1]),
        punkte(w, h, t = 0) {
            const { box, gap, y } = plan(w, h);
            const out = [];
            const [l, r] = [box.l + 8, box.r - 8];
            const each = Math.min(900, Math.floor(5400 / list.length));
            list.forEach(([on, hits], k) => {
                const light = lit(current, k, on ? 0.75 : 0.3, 0.16);
                // posts
                for (const x of [l, r]) for (let i = 0; i < 60; i++) out.push([x + (noise(i) - 0.5) * 5, y(k) + (i / 59 - 0.42) * gap * 0.55, light, 1.8]);
                const swing = on ? Math.min(gap * 0.3, hits ? 5 + 4 * Math.sqrt(hits) : 0) : 0;
                for (let i = 0; i < each; i++) {
                    const u = noise(k * 131 + i);
                    // several moments of the swing at once
                    const phase = Math.sin(t * 16 + (i % 5) * 1.26);
                    const wave = Math.sin(Math.PI * u * 3) * phase * swing;
                    const sag = on ? 0 : Math.sin(Math.PI * u) * gap * 0.3;
                    out.push([mix(l, r, u), y(k) + wave + sag + (noise(i + 0.5) - 0.5) * 1.8, light * (swing ? 0.65 + 0.35 * Math.abs(phase) : 1) * (on || i % 2 ? 1 : 0.2), k === current ? 2 : 1.7]);
                }
                // whoever touched it
                if (on) for (let hit = 0; hit < Math.min(hits, 12); hit++) disc(out, mix(l, r, (hit + 0.5) / Math.min(hits, 12)), y(k) - 2 - swing, 4.4, 22, light, 1.9);
            });
            return out;
        },
        orte: (w, h) => { const { box, y } = plan(w, h); return list.map((_, k) => [box.r - 30, y(k) - 14]); },
        treffer(x, y, w, h) { const { box, gap, y: at } = plan(w, h); return x > box.l && x < box.r ? list.findIndex((_, k) => Math.abs(at(k) - y) < gap / 2) : -1; },
    }, 'draehte', list.map(([on, hits]) => on && hits ? { side: 'o wert', value: zahl(hits), text: '' } : { side: 'still', text: '' })];
}

/* ---------- leads ---------- */
// two loose ends that nearly touch, tied by what they share
function enden({ gemeinsam = 2 }) {
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            const [cx, cy] = [(box.l + box.r) / 2, (box.t + box.b) / 2];
            const [half, high] = [(box.r - box.l) / 2, (box.b - box.t) / 2];
            const out = [];
            const breath = 1 + 0.12 * Math.sin(t * 1.6);
            for (const side of [-1, 1]) {
                const knot = [cx + side * half * 0.78, cy + side * high * 0.12];
                disc(out, ...knot, 19, 300, 1, 2);
                for (let i = 0; i < 1150; i++) {
                    const u = noise(i + side * 500);
                    const loose = Math.max(0, u - 0.72) / 0.28;
                    out.push([mix(knot[0], cx + side * 15 * breath, u) + (noise(i + 3) - 0.5) * (3 + 6 * loose), mix(knot[1], cy, u) + Math.sin(u * 7 + side) * high * 0.1 * (1 - u) + (noise(i + side * 77 + 0.4) - 0.5) * (3 + 46 * loose * loose), 1 - loose * 0.5, 1.8]);
                }
                // shared contacts, each tied to both
                const many = Math.min(gemeinsam, 9);
                for (let k = 0; k < many; k++) {
                    const up = k % 2 ? 1 : -1;
                    const spot = [cx + ((Math.floor(k / 2) + 0.5) / Math.ceil(many / 2) - 0.5) * half * 0.9, cy + up * high * (0.55 + 0.16 * noise(k + 4))];
                    if (side < 0) disc(out, ...spot, 8, 60, 0.8, 1.8);
                    thread(out, curve([knot, [mix(knot[0], spot[0], 0.5), mix(knot[1], spot[1], 0.62)], spot]), 90, 0.7, 0.3, 1.5, k * 200);
                }
            }
            return out;
        },
        orte: () => [],
    }, 'enden', []];
}

// two faces, closer the surer the double is
function gesichter({ naehe = 0.5 }) {
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            // both busts fit as a whole
            const s = Math.min((box.r - box.l) / 2.8, (box.b - box.t) / 1.84);
            const [cx, cy] = [(box.l + box.r) / 2 - s * 0.08, (box.t + box.b) / 2 - s * 0.185];
            const apart = s * mix(0.4, 0.1, naehe) * (1 + 0.14 * Math.sin(t * 1.3));
            const face = profile({ haar: 'kurz' }).filter(([x]) => x < 1);
            const out = [];
            for (const side of [-1, 1]) {
                const own = [];
                thread(own, face.map(([x, y]) => [cx + side * apart + x * s, cy + side * apart * 0.12 + y * s]), 2300, 1.4, side < 0 ? 1 : 0.6, 1.8, side * 900);
                // the shoulders fade out
                for (const [x, y, light, size] of own) out.push([x, y, light * clamp((cy + side * apart * 0.12 + s * 1.1 - y) / s * 4, 0.25, 1), size]);
            }
            return out;
        },
        orte: () => [],
    }, 'gesichter', []];
}

// a sheet that has lain too long: it curls, cracks and crumbles
function vergilbt() {
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            const high = Math.min((box.b - box.t) * 0.82, (box.r - box.l) * 0.95);
            const wide = high * 0.72;
            const [l, y0] = [(box.l + box.r - wide) / 2, (box.t + box.b - high) / 2 - 6];
            const out = [];
            // how far the rot has come from the lower right
            const rot = (u, v) => clamp((u + v * 1.35 - 1.2) * 1.7 + 0.22 * Math.sin(u * 19 + v * 7) * v, 0, 1);
            const put = (u, v, light, seed) => {
                const gone = rot(u, v);
                if (noise(seed) < gone) {
                    const fall = (noise(seed + 0.6) + t * 0.09) % 1;
                    if (noise(seed + 0.2) < 0.55) out.push([l + u * wide + 26 * fall * (0.4 + noise(seed + 2)), y0 + mix(v, 1.13, fall) * high, light * 0.6 * (1 - fall * 0.6), 1.8]);
                    return;
                }
                out.push([l + u * wide + Math.sin(v * 5) * 5, y0 + v * high + Math.sin(u * 4 + 1) * 5, light, 1.7]);
            };
            for (let i = 0; i < 1300; i++) { const p = i / 1300 * 4; const f = p % 1; const [u, v] = p < 1 ? [f, 0] : p < 2 ? [1, f] : p < 3 ? [1 - f, 1] : [0, 1 - f]; put(u, v, 0.95, i); }
            for (let line = 0; line < 9; line++) for (let i = 0; i < 230; i++) put(0.12 + (0.42 + 0.34 * noise(line + 2)) * noise(line * 300 + i), 0.13 + line * 0.085 + (noise(i) - 0.5) * (line ? 0.008 : 0.022), line ? 0.6 : 1, 4000 + line * 300 + i);
            // stains
            for (let i = 0; i < 1300; i++) put(noise(i + 0.1), noise(i + 0.7), 0.17, 9000 + i);
            return out;
        },
        orte: () => [],
    }, 'vergilbt', []];
}

// two fronts run into each other
function stoss() {
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const box = room(w, h);
            const [cx, cy, half, high] = [(box.l + box.r) / 2, (box.t + box.b) / 2, (box.r - box.l) / 2, (box.b - box.t) / 2];
            const out = [];
            for (const side of [-1, 1]) for (let i = 0; i < 2100; i++) {
                const u = (noise(i + side * 300) + t * 0.09) % 1;
                const v = (noise(i + 0.5 + side) - 0.5) * 2;
                // wedges that flatten at the front
                const x = cx + side * mix(half, 9 + 12 * v * v, Math.pow(u, 0.7));
                out.push([x, cy + v * high * mix(0.16, 0.62, u * u), 0.25 + (side < 0 ? 0.7 : 0.35) * u, 1.8]);
            }
            for (let i = 0; i < 520; i++) {
                const a = TAU * noise(i + 11);
                const far = (noise(i + 17) + t * 0.5) % 1;
                out.push([cx + Math.cos(a) * far * high * 0.5, cy + Math.sin(a) * far * high * 0.95, 1 - far * 0.8, 2.2]);
            }
            return out;
        },
        orte: () => [],
    }, 'stoss', []];
}

// von: place of the first row this picture shows, when a list is leafed through
const from = draw => (s, at) => {
    const [shape, name, labels] = draw(s, at);
    const hit = shape.treffer;
    if (!s.von || !hit) return [shape, name, labels];
    return [{ ...shape, treffer(...place) { const i = hit(...place); return i < 0 ? i : i + s.von; } }, name, labels];
};

export const BILDER = Object.fromEntries(Object.entries({
    haufen, staub, ringe, fluss, lichter, tage, woge, gebirge, spruenge, strahlen, wolke, entfuehrt, bund, sterne, wechsel, strassen,
    becken, glaeser, koepfe, pfade, laeufer, blaetter, chronik, wende, ausbruch, finger, gegenstrom, draehte, enden, gesichter, vergilbt, stoss,
}).map(([name, draw]) => [name, from(draw)]));
