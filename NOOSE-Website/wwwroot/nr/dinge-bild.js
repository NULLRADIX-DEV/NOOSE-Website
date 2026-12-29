import { thing } from './kammer-dinge.js';
import { TAU, clamp } from './karte.js';

const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const MOST = { 1: 460, 2: 300 };

let flat = null;
/** True where the browser cannot draw bodies; the swarm forms the things then. */
export function onlyFlat() {
    if (flat === null) {
        const gl = document.createElement('canvas').getContext('webgl');
        flat = !gl;
        gl?.getExtension('WEBGL_lose_context')?.loseContext();
    }
    return flat;
}

/** Places of n things: the grid that lets them be largest, each with room for its name below. */
export function places(n, w, h, more = false) {
    const low = h < 420;
    const box = low ? { l: 14, r: w - 14, t: 10, b: h - (more ? 34 : 10) } : { l: 26, r: w - 30, t: 26, b: h - (h < 600 ? 60 : 150) - (more ? 24 : 0) };
    const [wide, high] = [box.r - box.l, box.b - box.t];
    // phone: no amounts
    const words = low ? 18 : 40;
    let best = null;
    for (let cols = 1; cols <= n; cols++) {
        const rows = Math.ceil(n / cols);
        const [cw, ch] = [wide / cols, high / rows];
        const size = Math.min(cw * 0.86, ch - words - (low ? 8 : 22), MOST[n] ?? 240);
        if (!best || size > best.size + 0.5) best = { cols, rows, size, cw, ch };
    }
    const size = Math.max(14, best.size);
    const [px, py] = [Math.min(best.cw, Math.max(size * 1.3, 116)), Math.min(best.ch, size + words + (low ? 10 : 30))];
    const top = (box.t + box.b - py * best.rows) / 2;
    return Array.from({ length: n }, (_, i) => {
        const row = Math.floor(i / best.cols);
        const across = row === best.rows - 1 ? n - row * best.cols : best.cols;
        const x = (box.l + box.r) / 2 + (i % best.cols - (across - 1) / 2) * px;
        const y = top + row * py + (py - words) / 2;
        return { x, y, size, foot: y + size * 0.5, wide: px, words };
    });
}

/** The things of a record side by side; vitrine.js puts the bodies on the rings. */
export function dinge({ dinge: list, current, hell, von, gesamt, foto }) {
    const n = list.length;
    const lit = new Set(hell ?? (current >= 0 ? [current] : []));
    const more = gesamt > n;
    const at = (w, h) => places(n, w, h, more);
    const rest = more ? `${n} von ${gesamt}, ${gesamt - n === 1 ? 'einer steht' : `${gesamt - n} stehen`} nur in der Liste` : '';
    return [{
        kind: 'statistik', current: -1, dinge: list, vorn: lit, foto, at,
        punkte(w, h) {
            const out = [];
            at(w, h).forEach((p, k) => {
                const light = lit.size === 0 ? 0.4 : lit.has(k) ? 0.85 : 0.16;
                const [rx, ry] = [p.size * (n === 1 ? 0.4 : 0.44), p.size * 0.075];
                const count = Math.round(clamp(p.size * 1.5, 60, 520));
                for (const [grow, share, dim] of [[1, 1, 1], [0.8, 0.5, 0.5]]) for (let i = 0; i < count * share; i++) {
                    const a = TAU * i / (count * share);
                    out.push([p.x + Math.cos(a) * rx * grow, p.foot + Math.sin(a) * ry * grow, light * dim * (0.7 + 0.3 * Math.sin(a)), 1.5]);
                }
                if (!onlyFlat()) return;
                const dots = thing(list[k][1]);
                const each = Math.min(dots.length / 4, Math.floor(5600 / n));
                const [c, s] = [Math.cos(-0.42), Math.sin(-0.42)];
                for (let i = 0; i < each; i++) {
                    const [x, y, z, shine] = dots.subarray(i * 4, i * 4 + 4);
                    out.push([p.x + (x * c + z * s) * p.size, p.y - y * p.size + (z * c - x * s) * p.size * 0.16, shine * (lit.size === 0 ? 0.9 : lit.has(k) ? 1 : 0.4) * (0.8 + 0.2 * noise(i)), 1.5]);
                }
            });
            return out;
        },
        orte: (w, h) => [...at(w, h).map(p => [p.x, p.foot + p.size * 0.075 + 3, p.wide - 8]), ...(more ? [[w / 2, Math.max(...at(w, h).map(p => p.foot + p.size * 0.08 + p.words + 6))]] : [])],
        /** Which thing lies there. */
        ding: (x, y, w, h) => at(w, h).findIndex(p => Math.abs(x - p.x) < Math.min(p.size * 0.56, p.wide / 2) && y > p.y - p.size * 0.54 && y < p.foot + p.words),
        treffer(x, y, w, h) { const i = this.ding(x, y, w, h); return i < 0 ? -1 : list[i][3] ?? i + (von ?? 0); },
    }, 'dinge', [...list.map(([name, , amount], k) => ({ side: `ding${n === 1 ? ' allein' : lit.has(k) ? ' voran' : ''}`, value: name, text: amount })), ...(more ? [{ side: 'ding rest', text: rest }] : [])]];
}

export const DINGE = { dinge };
