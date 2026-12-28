// The pictures of the personal pages: a bell with what is new around it, a word that stands still. A point is [x, y, brightness, size].
import { letters } from './such-bilder.js';
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };

/* ---------- the bell: it rings while something is unread, a ball per notice ---------- */
export function laeuten({ neu = 0 }) {
    // half the width of the bell, u from the crown (0) to the rim (1)
    const half = u => 0.2 + 0.36 * Math.sin(Math.min(1, u * 1.35) * Math.PI / 2) + 0.4 * Math.max(0, u - 0.68) ** 1.5 * 3;
    return [{
        kind: 'statistik', current: -1, lebendig: neu > 0,
        punkte(w, h, t = 0) {
            const low = h < 420;
            const high = Math.min(h * (low ? 0.58 : 0.44), w * 0.42, 400);
            const [cx, top] = [w / 2, h * (low ? 0.5 : 0.45) - high / 2];
            // rings for a while, then rests
            const beat = t % 7;
            const swing = neu > 0 && t ? Math.sin(beat * 5.2) * 0.2 * Math.exp(-beat * 0.55) : 0;
            const turned = (x, y, light, size, angle = swing) => [cx + x * Math.cos(angle) - y * Math.sin(angle), top + x * Math.sin(angle) + y * Math.cos(angle), light, size];
            const out = [];
            for (let i = 0; i < 3400; i++) {
                const [u, a] = [Math.sqrt(noise(i * 3 + 1)), TAU * noise(i * 5 + 2)];
                const far = half(u) * high * 0.62;
                // light from the upper left
                const lit = 0.24 + 0.62 * Math.max(0, Math.cos(a + 2.3));
                out.push(turned(Math.cos(a) * far, u * high * 0.86 + Math.sin(a) * far * 0.12, lit, 1.5));
            }
            for (const [u, count, light, size] of [[1, 620, 1, 2], [0.93, 420, 0.6, 1.6], [0.7, 340, 0.55, 1.5]]) for (let i = 0; i < count; i++) {
                const a = TAU * i / count;
                out.push(turned(Math.cos(a) * half(u) * high * 0.62, u * high * 0.86 + Math.sin(a) * half(u) * high * 0.0744, light, size));
            }
            for (let i = 0; i < 150; i++) out.push(turned(Math.cos(TAU * i / 150) * high * 0.06, -high * 0.05 + Math.sin(TAU * i / 150) * high * 0.06, 0.95, 1.8));
            // the clapper lags behind
            for (let i = 0; i < 260; i++) {
                const [a, far] = [TAU * noise(i), Math.sqrt(noise(i + 9)) * high * 0.065];
                out.push(turned(Math.cos(a) * far, high * 0.97 + Math.sin(a) * far, 0.95, 1.8, -swing * 0.7));
            }
            const [wide, tall] = [Math.min(w * 0.42, high * 0.95), high * (low ? 0.6 : 0.72)];
            for (let k = 0; k < neu; k++) {
                const a = TAU * (k / neu) + t * 0.12;
                const [x, y, r] = [cx + Math.cos(a) * wide, top + high * 0.45 + Math.sin(a) * tall, low ? 4 : 7];
                for (let i = 0; i < 46; i++) {
                    const [b, far] = [TAU * noise(i + k), Math.sqrt(noise(i * 3 + k)) * r];
                    out.push([clamp(x + Math.cos(b) * far, 6, w - 6), clamp(y + Math.sin(b) * far, 6, h - 6), 1, 1.8]);
                }
            }
            return out;
        },
        orte: () => [],
    }, 'laeuten', []];
}

/* ---------- a short word or number out of grains, its meaning below ---------- */
export function wort({ wort: word, unten }) {
    const plan = (w, h) => {
        const { spots, tall } = letters(word);
        const low = h < 420;
        const wide = Math.min(w * 0.7, h * (low ? 0.5 : 0.36) / tall, 620);
        return { spots, wide, x: (w - wide) / 2, y: h * (low ? 0.44 : 0.42) - wide * tall / 2, end: h * (low ? 0.44 : 0.42) + wide * tall / 2 };
    };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { spots, wide, x, y } = plan(w, h);
            // a gleam runs over the letters
            const gleam = mix(-0.4, 1.4, (t * 0.12) % 1);
            return spots.map(([sx, sy], i) => [x + sx * wide + Math.sin(t * 0.9 + noise(i) * TAU) * 1.6, y + sy * wide + Math.cos(t * 0.7 + noise(i + 3) * TAU) * 1.6,
                0.62 + 0.38 * Math.max(0, 1 - Math.abs(sx - gleam) * 5), 1.7]);
        },
        orte: (w, h) => unten ? [[w / 2, Math.min(h - 24, plan(w, h).end + 14)]] : [],
    }, 'wort', unten ? [{ side: 'u', text: unten }] : []];
}

export const EIGENES = { laeuten, wort };
