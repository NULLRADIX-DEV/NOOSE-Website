// The pictures of the search and of FIBI: a word the grains look for, a word that blows away, a page that writes itself.
// A point is [x, y, brightness, size].
const TAU = Math.PI * 2;
const GOLD = 2.399963;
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
function letters(text) {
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

/* ---------- a page that writes itself ---------- */
const ROWS = 7;
// what a hand would write: loops, gaps between the words, a short last line
function script() {
    const out = [];
    for (let row = 0; row < ROWS; row++) {
        const end = row === ROWS - 1 ? 0.55 : 0.9 + 0.1 * noise(row + 40);
        let u = 0;
        for (let word = 0; u < end; word++) {
            const long = 0.05 + 0.12 * noise(row * 31 + word);
            const stop = Math.min(end, u + long);
            for (let v = u; v < stop; v += 0.0016) {
                const wave = Math.sin(v * 210 + row) * 0.62 + Math.sin(v * 97 + word * 2) * 0.38;
                out.push([v + Math.cos(v * 210 + row) * 0.0035, row, wave * (noise(row * 7 + word * 3 + Math.floor(v * 60)) > 0.8 ? 1.5 : 0.8)]);
            }
            u = stop + 0.022;
        }
    }
    return out;
}
const SCRIPT = script();

function denkt({ gelesen = 0 }) {
    return [{
        kind: 'statistik', current: -1, lebendig: true, eile: 1.8,
        punkte(w, h, t) {
            const low = h < 420;
            const wide = Math.min(w * 0.74, 560);
            const [x, top] = [(w - wide) / 2, h * (low ? 0.14 : 0.2)];
            const gap = (h * (low ? 0.56 : 0.46)) / (ROWS - 1);
            const place = ([u, row, wave]) => [x + u * wide, top + row * gap + wave * gap * 0.2];
            // a still page is finished
            const head = t ? (t * 0.085) % 1.12 : 2;
            const [sx, sy] = [w / 2, top + gap * ROWS + (low ? 8 : 34)];
            const every = Math.max(1, Math.ceil(SCRIPT.length / 4600));
            const out = [];
            for (let i = 0; i < SCRIPT.length; i += every) {
                const home = place(SCRIPT[i]);
                const written = smooth(i / SCRIPT.length - 0.015, i / SCRIPT.length + 0.02, head);
                // what is not written yet circles below
                const [angle, far] = [i * GOLD + t * 0.5, Math.sqrt(noise(i + 0.5))];
                const waiting = [sx + Math.cos(angle) * far * wide * 0.34, sy + Math.sin(angle) * far * gap * 0.55];
                out.push([mix(waiting[0], home[0], written), mix(waiting[1], home[1], written), mix(0.22, 0.8, written), 1.7]);
            }
            if (t && head < 1) {
                const [px, py] = place(SCRIPT[Math.min(SCRIPT.length - 1, Math.floor(head * SCRIPT.length))]);
                for (let i = 0; i < 130; i++) out.push([px + Math.cos(i * GOLD) * Math.sqrt(i) * 0.62, py + Math.sin(i * GOLD) * Math.sqrt(i) * 0.62, 1, 1.9]);
            }
            // one sheet per step it took, the newest brightest
            const [sheet, tall] = low ? [16, 21] : [26, 34];
            for (let k = 0; k < gelesen; k++) {
                const [lx, ly] = [w / 2 + (k - (gelesen - 1) / 2) * sheet * 1.7 - sheet / 2, sy + gap * 0.75 + 6];
                const light = k === gelesen - 1 ? 1 : 0.45;
                for (let i = 0; i < 90; i++) {
                    const side = i / 90 * 4;
                    const v = side % 1;
                    out.push([...(side < 1 ? [lx + v * sheet, ly] : side < 2 ? [lx + sheet, ly + v * tall] : side < 3 ? [lx + sheet - v * sheet, ly + tall] : [lx, ly + tall - v * tall]), light, 1.5]);
                }
                for (let i = 0; i < 24; i++) out.push([lx + 5 + (i % 8) / 8 * (sheet - 9), ly + tall * (0.3 + 0.22 * Math.floor(i / 8)), light * 0.7, 1.4]);
            }
            return out;
        },
        orte: () => [],
    }, 'denkt', []];
}

export const SUCHE = { spur, verweht, denkt };
