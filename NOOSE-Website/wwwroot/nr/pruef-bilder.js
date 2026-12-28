// The picture of the radio plan: the dial. A point is [x, y, brightness, size].
import { mix } from './linien.js';

const GOLD = 2.399963;
const disc = (x, y, radius, count, light, size = 1.6) => Array.from({ length: count }, (_, i) => {
    const far = radius * Math.sqrt((i + 0.5) / count);
    return [x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, light, size];
});
const line = ([ax, ay], [bx, by], count, light, size = 1.4) => Array.from({ length: count }, (_, i) => {
    const f = count < 2 ? 0 : i / (count - 1);
    return [mix(ax, bx, f), mix(ay, by, f), light, size];
});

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

export const PRUEFUNG = { skala };
