// The pictures of the search: a word the grains look for and a word that blows away. FIBI at work stands in fibi-bilder.js.
// A point is [x, y, brightness, size].
const TAU = Math.PI * 2;
const GRAINS = 5200;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const mix = (a, b, t) => a + (b - a) * t;
const smooth = (from, to, v) => { const t = clamp((v - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); };
const circle = (out, x, y, radius, count, light, size = 1.5) => {
    for (let i = 0; i < count; i++) out.push([x + Math.cos(TAU * i / count) * radius, y + Math.sin(TAU * i / count) * radius, light, size]);
};

/* ---------- words in grains ---------- */
const SIZE = 150;
const FONT = `800 ${SIZE}px "Roboto Flex"`;
const LINE = 15;
const known = new Map();

// at most three lines of about the same length
function broken(text) {
    const wide = Math.max(LINE, Math.ceil(text.length / 3) + 2);
    const rows = [''];
    for (const word of text.split(' ')) {
        const row = rows.at(-1) ? `${rows.at(-1)} ${word}` : word;
        if (row.length <= wide || !rows.at(-1)) rows[rows.length - 1] = row;
        else rows.push(word);
    }
    return rows.slice(0, 3);
}

// spots of the letters, from 0 to 1 across and in the same scale down
export function letters(text) {
    const ready = document.fonts.check(FONT, text);
    const old = known.get(text);
    if (old && (old.ready || !ready)) return old;
    const rows = broken(text);
    const canvas = document.createElement('canvas');
    let g = canvas.getContext('2d', { willReadFrequently: true });
    g.font = `${FONT}, sans-serif`;
    const widest = Math.max(1, ...rows.map(row => g.measureText(row).width));
    [canvas.width, canvas.height] = [Math.ceil(widest) + 8, Math.ceil(rows.length * SIZE * 1.05) + 8];
    g = canvas.getContext('2d', { willReadFrequently: true });
    g.font = `${FONT}, sans-serif`;
    [g.textAlign, g.textBaseline] = ['center', 'middle'];
    rows.forEach((row, i) => g.fillText(row, canvas.width / 2, (i + 0.5) * SIZE * 1.05 + 4));
    const { data } = g.getImageData(0, 0, canvas.width, canvas.height);
    const spots = [];
    for (let y = 1; y < canvas.height; y += 4) for (let x = 1; x < canvas.width; x += 4)
        if (data[(y * canvas.width + x) * 4 + 3] > 120) spots.push([x / canvas.width, y / canvas.width]);
    // as many as there are grains, spread over all letters
    const step = Math.max(1, spots.length / GRAINS);
    const kept = Array.from({ length: Math.min(spots.length, GRAINS) }, (_, i) => spots[Math.floor(i * step)]);
    const made = { ready, spots: kept, tall: canvas.height / canvas.width };
    known.set(text, made);
    if (known.size > 12) known.delete(known.keys().next().value);
    return made;
}

const field = ({ tall }, w, h) => {
    const low = h < 420;
    const wide = Math.min(w * 0.76, h * (low ? 0.6 : 0.46) / tall, 700);
    return { wide, x: (w - wide) / 2, y: h * (low ? 0.5 : 0.44) - wide * tall / 2, high: wide * tall };
};

// a lens passes over scattered grains; under it they are the searched words
function spur({ wort }) {
    return [{
        kind: 'statistik', current: -1, lebendig: true, eile: 1.6,
        punkte(w, h, t) {
            const word = letters(wort);
            const { wide, x, y, high } = field(word, w, h);
            // still pictures show the word itself
            const turn = t ? (t * 0.34) % 2 : 1;
            const at = turn < 1 ? turn : 2 - turn;
            const reach = Math.min(Math.max(high * 0.8, wide * 0.2), Math.min(w, h) * 0.3);
            const [cx, cy] = [x + mix(0.1, 0.9, smooth(0, 1, at)) * wide, y + high / 2 + Math.sin(t * 0.9) * high * 0.08];
            const out = word.spots.map(([sx, sy], i) => {
                const [hx, hy] = [x + sx * wide, y + sy * wide];
                const near = t ? 1 - smooth(reach * 0.7, reach * 1.6, Math.hypot(hx - cx, hy - cy)) : 1;
                // a trace of the word stays where the lens has been
                const held = Math.max(near, 0.16);
                const [angle, far] = [noise(i) * TAU + Math.sin(t * 0.5 + i) * 0.4, (1 - held) * (26 + 150 * noise(i + 0.5))];
                return [hx + Math.cos(angle) * far, hy + Math.sin(angle) * far * 0.8, 0.16 + 0.84 * near, 1.5 + 0.5 * near];
            });
            if (!t) return out;
            circle(out, cx, cy, reach, 460, 0.85, 1.7);
            circle(out, cx, cy, reach + 5, 260, 0.35);
            for (let i = 0; i < 190; i++) {
                const far = reach + 6 + i * reach * 0.0042;
                out.push([cx + (far + (noise(i) - 0.5) * 7) * 0.7071, cy + (far + (noise(i + 9) - 0.5) * 7) * 0.7071, 0.85, 1.9]);
            }
            return out;
        },
        orte: () => [],
    }, 'spur', []];
}

// the words lose their end to the wind
function verweht({ wort }) {
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t) {
            const word = letters(wort);
            const { wide, x, y } = field(word, w, h);
            return word.spots.map(([sx, sy], i) => {
                const loose = smooth(0.3, 1.15, sx + (noise(i) - 0.5) * 0.55);
                const swing = Math.sin(t * 0.7 + noise(i + 3) * TAU) * 9;
                const far = loose * loose * wide * (0.12 + 0.34 * noise(i + 7));
                return [x + sx * wide + far + swing * loose, y + sy * wide - far * (0.75 * noise(i + 11) - 0.12) + swing * loose * 0.6, mix(0.85, 0.2, loose), 1.7];
            });
        },
        orte: () => [],
    }, 'verweht', []];
}

export const SUCHE = { spur, verweht };
