// The pictures of the duty pages: a day with its clock and a table with its seats. A point is [x, y, brightness, size].
const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const disc = (x, y, radius, count, light, size = 1.6) => Array.from({ length: count }, (_, i) => {
    const far = radius * Math.sqrt((i + 0.5) / count);
    return [x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, light, size];
});
const circle = (x, y, radius, count, light, size = 1.5) => Array.from({ length: count }, (_, i) => {
    const angle = TAU * i / count;
    return [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius, light, size];
});

/* ---------- a day: its number in the middle, the hour on the ring ---------- */
const ROOM = 220;
const written = new Map();
// spots inside the number, from -1 to 1
function digits(text) {
    const ready = document.fonts.check(`800 ${ROOM}px "Roboto Flex"`, text);
    const known = written.get(text);
    if (known && (known.ready || !ready)) return known.spots;
    const canvas = Object.assign(document.createElement('canvas'), { width: ROOM * 2, height: ROOM * 2 });
    const g = canvas.getContext('2d', { willReadFrequently: true });
    g.font = `800 ${ROOM}px "Roboto Flex", sans-serif`;
    [g.textAlign, g.textBaseline] = ['center', 'alphabetic'];
    const box = g.measureText(text);
    g.fillText(text, ROOM, ROOM + (box.actualBoundingBoxAscent - box.actualBoundingBoxDescent) / 2);
    const { data } = g.getImageData(0, 0, canvas.width, canvas.height);
    const spots = [];
    const step = 4;
    for (let y = 0; y < canvas.height; y += step) for (let x = 0; x < canvas.width; x += step)
        if (data[(y * canvas.width + x) * 4 + 3] > 120) spots.push([(x - ROOM) / ROOM, (y - ROOM) / ROOM]);
    written.set(text, { ready, spots });
    return spots;
}

// minute: since midnight, below zero for a whole day
export function tagblatt({ tag, minute, monat, zeit }) {
    // a low stage keeps room for the hour below the ring
    const middle = h => h * (h < 420 ? 0.4 : 0.47);
    const radius = (w, h) => Math.min(w * 0.38, h * (h < 420 ? 0.27 : 0.36));
    const hour = minute < 0 ? -1 : minute / 60 % 12;
    const at = value => value / 12 * TAU - TAU / 4;
    return [{
        kind: 'statistik', current: -1,
        punkte(w, h) {
            const [cx, cy, r] = [w / 2, middle(h), radius(w, h)];
            const out = digits(String(tag)).map(([x, y], i) =>
                [cx + x * r * 0.9 + (noise(i) - 0.5) * 2.2, cy + y * r * 0.9 + (noise(i + 9000) - 0.5) * 2.2, 0.62 + 0.38 * noise(i + 400), 1.7]);
            // a whole day closes the ring
            if (hour < 0) return [...out, ...circle(cx, cy, r, 900, 0.7), ...circle(cx, cy, r + 5, 500, 0.35)];
            for (let k = 0; k < 12; k++) {
                const [x, y] = [cx + Math.cos(at(k)) * r, cy + Math.sin(at(k)) * r];
                out.push(...disc(x, y, k % 3 ? 3 : 5, k % 3 ? 14 : 30, 0.45));
            }
            // the way from twelve to the hour
            const steps = Math.round(560 * hour / 12);
            for (let i = 0; i < steps; i++) {
                const angle = at(hour * i / steps);
                const far = r + (noise(i + 77) - 0.5) * 3;
                out.push([cx + Math.cos(angle) * far, cy + Math.sin(angle) * far, 0.25 + 0.65 * i / steps, 1.6]);
            }
            return [...out, ...disc(cx + Math.cos(at(hour)) * r, cy + Math.sin(at(hour)) * r, 13, 260, 1, 1.8)];
        },
        orte: (w, h) => [[w / 2, middle(h) + radius(w, h) + (h < 420 ? 6 : 18)]],
    }, 'tagblatt', [{ side: 'u wert gross', value: zeit, text: monat }]];
}

/* ---------- a table: every seat is one agent ---------- */
// plaetze: 0 expected, 1 there, 2 signed off, 3 missing
export function runde({ plaetze, current = -1 }) {
    const FULL = 26;
    const rings = Math.max(1, Math.ceil(plaetze.length / FULL));
    const form = (w, h) => {
        const far = Math.min(w * 0.43, h * 0.4);
        return { cx: w / 2, cy: h * 0.48, far, table: far * (rings > 1 ? 0.42 : 0.6) };
    };
    const seat = (i, f) => {
        const ring = i % rings;
        const inRing = Math.ceil((plaetze.length - ring) / rings);
        const angle = TAU * (Math.floor(i / rings) + ring * 0.5) / inRing - TAU / 4;
        const far = f.far - ring * f.far * 0.2;
        return [f.cx + Math.cos(angle) * far, f.cy + Math.sin(angle) * far];
    };
    const size = f => Math.min(f.far * 0.085, TAU * f.far / Math.max(8, plaetze.length / rings) * 0.32);
    const there = plaetze.filter(p => p === 1).length;
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const f = form(w, h);
            const r = size(f);
            const out = [...circle(f.cx, f.cy, f.table, 620, 0.6), ...circle(f.cx, f.cy, f.table - 7, 300, 0.22)];
            plaetze.forEach((state, i) => {
                const [x, y] = seat(i, f);
                if (state === 1) out.push(...disc(x, y, r, 90, 1, 1.7));
                else if (state === 2) out.push(...circle(x, y, r * 0.8, 16, 0.4));
                else out.push(...circle(x, y, r, 38, state === 3 ? 0.22 : 0.62));
                if (i === current) out.push(...circle(x, y, r + 6, 60, 1));
            });
            return out;
        },
        orte: (w, h) => { const f = form(w, h); return [[f.cx, f.cy]]; },
        treffer(x, y, w, h) { const f = form(w, h); return plaetze.findIndex((_, i) => { const [sx, sy] = seat(i, f); return Math.hypot(sx - x, sy - y) < size(f) + 5; }); },
    }, 'runde', [{ side: 'mittig wert gross', value: String(there), text: there === 1 ? 'ist da' : 'sind da' }]];
}

export const DIENST = { tagblatt, runde };
