// The pictures of cash, requests and absences: coins in stacks and a month with its gaps. A point is [x, y, brightness, size].
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
// brightness of part k while one is chosen
const lit = (current, k, all = 0.85, rest = 0.26) => current < 0 ? all : k === current ? 1 : rest;
// the short version stands below the picture, phones have none
const room = (w, h) => h < 420 ? { l: 20, r: w - 20, t: 52, b: h - 26, low: true } : { l: 44, r: w - 48, t: 110, b: h - 180, low: false };

/* ---------- money: a stack of coins per position ---------- */
// the far rim of a coin hides behind the one above it
function coin(out, x, y, rx, ry, count, light, top) {
    const rim = top ? count * 2 : count;
    for (let i = 0; i < rim; i++) {
        const angle = top ? TAU * i / rim : Math.PI * i / (rim - 1);
        out.push([x + Math.cos(angle) * rx, y + Math.sin(angle) * ry, light * (0.72 + 0.28 * Math.sin(angle + 0.9)), 1.6]);
    }
    if (top) for (let i = 0; i < count * 2; i++) {
        const far = Math.sqrt(noise(i + x)) * 0.9;
        const angle = TAU * noise(i + 0.5 + y);
        out.push([x + Math.cos(angle) * rx * far, y + Math.sin(angle) * ry * far, light * 0.5, 1.4]);
    }
}

// stapel: name, the whole amount, the part that counts and its words; richtung 1 coins come down, -1 they leave; von: place of the first one
export function stapel({ stapel: list, richtung = 0, current = -1, von = 0 }) {
    const most = Math.max(1, ...list.map(s => s[1]));
    const FULL = 22;
    const coins = list.map(s => s[1] > 0 ? Math.max(1, Math.round(FULL * s[1] / most)) : 0);
    const plan = (w, h) => {
        const box = room(w, h);
        // the words below a moving stack need their line
        if (richtung && box.low) box.b -= 44;
        const alone = list.length === 1;
        // amount and name of a single stack stand above it
        if (!richtung && box.low && alone) box.t += 48;
        const wide = Math.min((box.r - box.l) / list.length, box.low ? 160 : alone ? 320 : 210);
        const rx = Math.min(wide * 0.36, box.low ? (alone ? 52 : 34) : alone ? 112 : 74);
        const step = Math.min((box.b - box.t - rx * 0.6) / FULL, rx * 0.3);
        return list.map((_, k) => ({ x: (box.l + box.r) / 2 + (k - (list.length - 1) / 2) * wide, b: box.b - rx * 0.3, rx, ry: rx * 0.3, step, wide, top: box.b - rx * 0.3 - Math.max(0, coins[k] - 1) * step }));
    };
    const each = clamp(Math.floor(4600 / Math.max(1, coins.reduce((a, b) => a + b, 0))), 16, 90);
    return [{
        kind: 'statistik', current, lebendig: richtung !== 0,
        punkte(w, h, t = 0) {
            const out = [];
            plan(w, h).forEach((s, k) => {
                const light = lit(current, k);
                const counts = list[k][1] > 0 ? Math.round(coins[k] * clamp(list[k][2] / list[k][1], 0, 1)) : 0;
                for (let i = 0; i < coins[k]; i++) {
                    const x = s.x + (noise(k * 31 + i) - 0.5) * s.rx * 0.1;
                    coin(out, x, s.b - i * s.step, s.rx, s.ry, each, i < counts ? light : light * 0.3, i === coins[k] - 1);
                }
                // an empty place keeps its ground
                if (!coins[k]) for (let i = 0; i < 220; i++) out.push([s.x + Math.cos(TAU * i / 220) * s.rx, s.b + Math.sin(TAU * i / 220) * s.ry, light * 0.6, 1.5]);
                if (richtung) for (let i = 0; i < 4; i++) {
                    const way = (noise(i + 3) + t * 0.32) % 1;
                    const u = richtung > 0 ? way * way : 1 - way * way;
                    const y = mix(s.top - Math.min(s.rx * 3, s.top - 12), s.top - s.step, u);
                    coin(out, s.x + (noise(i) - 0.5) * s.rx * 1.1 * (1 - u), y, s.rx * 0.62, s.ry * 0.62, 26, 0.25 + 0.7 * (richtung > 0 ? u : 1 - way), true);
                }
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(s => richtung ? [s.x, s.b + s.ry + 6] : [s.x, s.top - s.ry]),
        treffer: (x, y, w, h) => { const hit = plan(w, h).findIndex(s => Math.abs(x - s.x) < s.wide / 2 && y > s.top - 40 && y < s.b + 24); return hit < 0 ? -1 : hit + von; },
    }, 'stapel', list.map(([text, , , value]) => ({ side: `${richtung ? 'u' : 'o'} wert${list.length === 1 ? ' gross' : ''}`, value, text }))];
}

/* ---------- food is an apple, drink a glass, both filled as far as something is left ---------- */
// the way around an apple: 0 is the dent with the stalk, one side per sign; everything in units of its half width
const around = a => 1 - 0.3 * Math.exp(-((a / 0.4) ** 2)) - 0.09 * Math.exp(-(((Math.PI - Math.abs(a)) / 0.3) ** 2));
const rind = a => { const r = around(a); return [r * Math.sin(a) * (1 + 0.07 * Math.cos(a)), -r * Math.cos(a) * 0.94]; };
const inApple = (x, y) => { const a = Math.atan2(x / (1 + 0.07 * -Math.sign(y) * Math.min(1, Math.abs(y))), -y / 0.94); const [ex, ey] = rind(a); return Math.hypot(x, y) < Math.hypot(ex, ey) * 0.94; };
// what is left of an eaten apple: wide at both ends, thin in the middle
const core = y => 0.13 + 0.5 * Math.abs(y / 0.8) ** 2.4;

function apple(out, x, y, r, left, limit, light, seed, count, sway) {
    const share = limit > 0 ? clamp(left / limit, 0, 1) : 0;
    const empty = share === 0;
    const rim = Math.round(clamp(r * 3.4, 90, 420));
    for (let i = 0; i < rim; i++) {
        const [px, py] = rind(-Math.PI + 2 * Math.PI * i / rim);
        out.push([x + px * r, y + py * r, light * (empty ? 0.28 : 0.85), 1.7]);
    }
    // stalk and leaf
    const [rootX, rootY] = [x, y - 0.62 * r];
    for (let i = 0, n = Math.round(clamp(r * 0.7, 22, 70)); i < n; i++) {
        const u = i / (n - 1);
        out.push([rootX + (0.05 + 0.13 * u * u) * r, rootY - u * 0.58 * r, light * 0.95, 2]);
    }
    const turn = -0.5 + sway;
    for (let i = 0, n = Math.round(clamp(r * 2.2, 60, 240)); i < n; i++) {
        const u = noise(seed + i + 0.3);
        const wide = Math.sin(Math.PI * u) * 0.15;
        const v = i % 3 ? (i % 2 ? 1 : -1) * wide : (noise(seed + i + 0.7) * 2 - 1) * wide;
        const [lx, ly] = [u * 0.62, v];
        out.push([rootX + (0.1 + lx * Math.cos(turn) - ly * Math.sin(turn)) * r, rootY - 0.22 * r + (lx * Math.sin(turn) + ly * Math.cos(turn)) * r, light * (i % 3 ? 0.9 : 0.55), 1.6]);
    }
    if (empty) {
        for (let i = 0, n = Math.round(count * 0.5); i < n; i++) {
            const py = -0.8 + 1.6 * noise(seed + i + 0.1);
            const half = core(py);
            const px = i % 4 ? (i % 2 ? 1 : -1) * half : (noise(seed + i + 0.6) * 2 - 1) * half;
            out.push([x + px * r, y + py * r * 0.94, light * (i % 4 ? 0.9 : 0.4), 1.7]);
        }
        // two pips
        for (const side of [-1, 1]) for (let i = 0; i < 16; i++) out.push([x + side * 0.055 * r + Math.cos(i) * 0.03 * r, y + (noise(i) - 0.5) * 0.16 * r, light, 1.8]);
    } else {
        const top = mix(0.86, -0.92, share);
        for (let i = 0, put = 0, want = Math.round(count * mix(0.25, 1, share)); put < want && i < want * 5; i++) {
            const [px, py] = [noise(seed + i * 2 + 0.2) * 2 - 1, mix(top, 0.9, noise(seed + i * 2 + 1.2))];
            if (!inApple(px, py)) continue;
            put++;
            out.push([x + px * r, y + py * r, light * (0.42 + 0.42 * noise(i + seed)), 1.8]);
        }
    }
    if (left < 0) crumbs(out, x, y + 1.02 * r, r, light, seed);
}

// more than there was: it lies beside
function crumbs(out, x, y, r, light, seed) {
    for (let i = 0; i < 120; i++) {
        const side = i % 2 ? 1 : -1;
        const far = 0.55 + 0.75 * noise(seed + i);
        out.push([x + side * far * r, y - noise(seed + i + 0.4) ** 2 * 0.3 * r * (1.4 - far), light, 2.1]);
    }
}

function tumbler(out, x, y, r, left, limit, light, seed, count, t) {
    const share = limit > 0 ? clamp(left / limit, 0, 1) : 0;
    const [half, top, base] = [0.72 * r, y - 1.12 * r, y + 0.92 * r];
    const wall = v => half * mix(0.8, 1, v);
    const rim = Math.round(clamp(r * 1.2, 40, 150));
    const edge = light * (share ? 0.85 : 0.5);
    for (let i = 0; i < rim; i++) {
        const v = i / (rim - 1);
        for (const side of [-1, 1]) out.push([x + side * wall(v), mix(base, top, v), edge, 1.7]);
    }
    for (let i = 0; i < rim * 0.8; i++) out.push([mix(x - wall(0), x + wall(0), i / (rim * 0.8 - 1)), base, edge, 1.7]);
    const level = share * 0.94;
    for (let i = 0, want = Math.round(count * mix(0.2, 1, share) * (share ? 1 : 0)); i < want; i++) {
        const v = level * noise(seed + i + 0.3);
        const u = noise(seed + i + 0.9) * 2 - 1;
        const wave = Math.sin(u * 4 + t * 1.6) * 0.03 * r * v;
        out.push([x + u * (wall(v) - 5), mix(base - 4, top, v) + wave, light * (0.42 + 0.42 * noise(i + seed)), 1.8]);
    }
    // the last drop
    if (!share) for (let i = 0; i < 26; i++) out.push([x + (noise(seed + i) - 0.5) * 0.3 * r, base - 4 - noise(i + 0.5) * 3, light, 1.8]);
    if (left < 0) crumbs(out, x, base + 2, r, light, seed);
}

// speisen: name, what is left (below zero: too much), the limit and 1 for a drink
export function speise({ speisen: list, current = -1 }) {
    const n = list.length;
    const plan = (w, h) => {
        const box = room(w, h);
        const wide = Math.min((box.r - box.l) / n, n <= 2 ? 360 : 210);
        // name and figure stand above, the stalk too
        const r = Math.min(wide * (n <= 2 ? 0.4 : 0.37), (box.b - box.t) / (box.low ? 3.4 : 3));
        const y = box.low ? box.b - r * 1.05 : (box.t + box.b) / 2 + r * 0.3;
        return list.map((_, k) => ({ x: (box.l + box.r) / 2 + (k - (n - 1) / 2) * wide, y, r, wide }));
    };
    const each = Math.floor(5200 / Math.max(1, n));
    return [{
        kind: 'statistik', current, lebendig: n <= 2,
        punkte(w, h, t = 0) {
            const out = [];
            plan(w, h).forEach((c, k) => {
                const [, left, limit, drink] = list[k];
                const count = Math.min(1500, each * 0.6);
                if (drink) tumbler(out, c.x, c.y, c.r, left, limit, lit(current, k), k * 331, count, t);
                else apple(out, c.x, c.y, c.r, left, limit, lit(current, k), k * 331, count, Math.sin(t * 1.3) * 0.05);
            });
            return out;
        },
        orte: (w, h) => plan(w, h).map(c => [c.x, c.y - c.r * 1.28]),
        treffer: (x, y, w, h) => plan(w, h).findIndex(c => Math.abs(x - c.x) < c.wide / 2 && Math.abs(y - c.y) < c.r * 1.4),
        // many stand close, so only what is left fits above each
    }, 'speise', list.map(([text, left, limit]) => ({ side: `o wert${n <= 2 ? ' gross' : ''}${n === 2 ? ' zuzweit' : ''}`, value: n > 2 ? `${left}`.replace('-', '\u2212') : left < 0 ? `${-left} zu viel` : `${left} von ${limit}`, text }))];
}

/* ---------- absences: a month, a band for every gap ---------- */
// start: weekday of the first, Monday is 0; reihen: name, first and last day counted from 0
export function fehlband({ tage, start, heute = -1, reihen, current = -1 }) {
    const rows = Math.max(1, reihen.length);
    const plan = (w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) / rows, box.low ? 46 : 78);
        const t = box.low ? box.t : (box.t + box.b - high * rows) / 2;
        const day = (box.r - box.l) / tage;
        return { box, day, high, t, b: t + high * rows, x: d => box.l + (d + 0.5) * day, y: k => t + (k + 0.68) * high, half: Math.min(high * 0.17, 11) };
    };
    const firsts = Array.from({ length: Math.ceil(tage / 7) }, (_, i) => i * 7);
    return [{
        kind: 'statistik', current, lebendig: current >= 0,
        punkte(w, h, t = 0) {
            const p = plan(w, h);
            const out = [];
            for (let k = 0; k < rows; k++) for (let d = 0; d < tage; d++) {
                const free = (start + d) % 7 > 4;
                out.push([p.x(d), p.y(k), free ? 0.16 : 0.34, 2]);
            }
            // today goes through every line
            if (heute >= 0) for (let i = 0; i < 260; i++) out.push([p.x(heute) + (noise(i) - 0.5) * 2, mix(p.t - 6, p.b + 10, i / 259), 0.5 + 0.3 * noise(i + 7), 1.5]);
            const long = reihen.reduce((sum, r) => sum + r[2] - r[1] + 1, 0);
            const each = clamp(Math.floor(4200 / Math.max(1, long)), 26, 170);
            reihen.forEach(([, from, to], k) => {
                const light = lit(current, k);
                const [l, r, y] = [p.x(from) - p.day * 0.42, p.x(to) + p.day * 0.42, p.y(k)];
                for (let i = 0, count = each * (to - from + 1); i < count; i++) {
                    const u = k === current ? (noise(k * 97 + i) + t * 0.05) % 1 : noise(k * 97 + i);
                    const x = mix(l, r, u);
                    // round ends
                    const near = Math.min(1, Math.min(x - l, r - x) / p.half);
                    const deep = p.half * Math.sqrt(Math.max(0, near * (2 - near)));
                    out.push([x, y + (noise(k * 53 + i + 0.5) - 0.5) * 2 * deep, light * (0.6 + 0.4 * noise(i + 11)), 1.7]);
                }
            });
            return out;
        },
        orte(w, h) {
            const p = plan(w, h);
            // a name near the right edge moves in
            return [...reihen.map(([name, from], k) => [clamp(p.x(from) - p.day * 0.42, p.box.l, p.box.r - 9 * name.length - 8), p.y(k) - p.half]),
                ...firsts.map(d => [p.x(d), p.b + 16]), ...(heute < 0 ? [] : [[p.x(heute), p.t - 14]])];
        },
        treffer(x, y, w, h) { const p = plan(w, h); return y < p.t || x < p.box.l || x > p.box.r ? -1 : reihen.findIndex((_, k) => y < p.t + (k + 1) * p.high); },
    }, 'fehlband', [...reihen.map(([name]) => ({ side: 'schwelle rang', text: name })), ...firsts.map(d => ({ side: 'mittig grau', text: String(d + 1) })),
        ...(heute < 0 ? [] : [{ side: 'mittig grau', text: 'Heute' }])]];
}

export const GELD = { stapel, speise, fehlband };
