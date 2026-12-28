// The picture of the reference pages: a card index, one card per section or paragraph. A point is [x, y, brightness, size].
import { clamp, mix } from './linien.js';

const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
// the short version stands below the picture, phones have none
const room = (w, h) => h < 420 ? { l: 24, r: w - 24, t: 24, b: h - 22 } : { l: 40, r: w - 48, t: 70, b: h - 70 };

/* ---------- the card index: the card being read stands out, new ones carry a bright tab ---------- */
// karten: how many; offen: places of the cards that wait to be read
export function kartei({ karten, current = -1, offen = [] }) {
    const open = new Set(offen);
    const plan = (w, h) => {
        const box = room(w, h);
        const wide = Math.min(box.r - box.l, (box.b - box.t) * 1.02);
        const high = wide * 0.5;
        const step = Math.min((box.b - box.t - high) * 0.72 / Math.max(1, karten - 1), high * 0.3);
        // the first card stands in front, the whole stack in the middle
        const base = (box.t + box.b) / 2 + (high + step * (karten - 1)) / 2;
        const lift = Math.min(high * 0.55, base - high - box.t - step * (karten - 1) * 0.4);
        return { x: w / 2, wide, high, step, base, lift: Math.max(high * 0.12, lift), tab: Math.max(7, Math.min(step * 0.6, high * 0.11)) };
    };
    const card = (p, k) => {
        const half = p.wide / 2 * (1 - 0.3 * k / Math.max(8, karten));
        const high = p.high * half / (p.wide / 2);
        const top = p.base - p.high - k * p.step - (k === current ? p.lift : 0);
        const from = mix(-half * 0.92, half * 0.6, (k % 5) / 4);
        return { top, bottom: top + high, half, tab: [from, from + half * 0.32] };
    };
    const covers = (p, c, x, y) => Math.abs(x - p.x) < c.half && y > c.top && y < c.bottom
        || x - p.x > c.tab[0] && x - p.x < c.tab[1] && y > c.top - p.tab && y <= c.top;
    return [{
        kind: 'statistik', current: -1, lebendig: open.size > 0,
        punkte(w, h, t = 0) {
            const p = plan(w, h);
            const cards = Array.from({ length: karten }, (_, k) => card(p, k));
            const out = [];
            const each = clamp(Math.floor(5200 / Math.max(1, karten)), 200, 1100);
            cards.forEach((c, k) => {
                const read = k === current;
                const light = current < 0 ? mix(0.95, 0.5, k / Math.max(1, karten - 1)) : read ? 1 : 0.38;
                // hidden by the cards in front
                const front = cards.slice(0, k);
                const put = (x, y, b, size) => { if (!front.some(other => covers(p, other, x, y))) out.push([x, y, b, size]); };
                const around = 2 * (2 * c.half + c.bottom - c.top);
                const count = Math.round(each * 0.6);
                for (let i = 0; i < count; i++) {
                    const at = around * i / count;
                    const [long, deep] = [2 * c.half, c.bottom - c.top];
                    const [x, y] = at < long ? [at - c.half, 0] : at < long + deep ? [c.half, at - long]
                        : at < 2 * long + deep ? [c.half - (at - long - deep), deep] : [-c.half, deep - (at - 2 * long - deep)];
                    // the top edge is open where the tab stands
                    if (y === 0 && x > c.tab[0] && x < c.tab[1]) continue;
                    put(p.x + x, c.top + y, light, read ? 1.8 : 1.6);
                }
                const [from, to] = c.tab;
                const glow = open.has(k) ? 0.8 + 0.2 * Math.sin(t * 2.4 + k) : 0;
                for (let i = 0; i < 90; i++) {
                    const f = i / 89 * (to - from + 2 * p.tab);
                    const [x, y] = f < p.tab ? [from, -f] : f < p.tab + to - from ? [from + f - p.tab, -p.tab] : [to, -(2 * p.tab + to - from - f)];
                    put(p.x + x, c.top + y, Math.max(light, glow), 1.6);
                }
                if (glow) for (let i = 0; i < 260; i++) put(p.x + mix(from, to, noise(i * 3 + k)), c.top - p.tab * noise(i * 5 + k + 1), glow, 1.7);
                // words, only where a card shows its face
                if (!read && !(current < 0 && k === 0)) return;
                for (let row = 0; row < 6; row++) {
                    const long = row === 0 ? 0.5 : row === 5 ? 0.45 : 0.72 + 0.16 * noise(row + k);
                    const y = c.top + (c.bottom - c.top) * (0.17 + row * 0.135);
                    const dots = Math.round(each * 0.11 * long * (row ? 1 : 1.7));
                    for (let i = 0; i < dots; i++) {
                        // gaps between the words
                        const u = i / dots;
                        if (row && noise(Math.floor(u * 11) + row * 17 + k) < 0.12) continue;
                        put(p.x - c.half * 0.82 + u * long * c.half * 1.75, y + (noise(i + row) - 0.5) * (row ? 2 : 4), row ? light * 0.62 : light, row ? 1.5 : 1.9);
                    }
                }
            });
            return out;
        },
        orte: () => [],
    }, 'kartei', []];
}

export const NACHSCHLAGEN = { kartei };
