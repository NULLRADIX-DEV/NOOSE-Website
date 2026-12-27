// The thread: a line, a dot, a colour field. Physics and curves come from thread.js by Edvaniq.
// The swarm takes its shapes and label spots from here.
import { AUGE, profile, zusatz } from './gesicht.js';
import { arc, clamp, curve, mix } from './linien.js';

const TAIL = 120;
const BODY = 440;
const N = TAIL + BODY;
const TAU = Math.PI * 2;
const AWAKE_SECONDS = 4.6;
const FALL_ASLEEP_SECONDS = 1.4;
const STEP_SECONDS = 1 / 60;

const smooth = (from, to, x) => {
    const t = clamp((x - from) / (to - from), 0, 1);
    return t * t * (3 - 2 * t);
};

// evenly spaced points
function even(points, count = BODY) {
    const lengths = [0];
    for (let i = 1; i < points.length; i++) {
        lengths.push(lengths[i - 1] + Math.hypot(points[i][0] - points[i - 1][0], points[i][1] - points[i - 1][1]));
    }
    const total = lengths[lengths.length - 1];
    const result = [];
    let next = 1;
    for (let i = 0; i < count; i++) {
        const at = total * i / (count - 1);
        while (next < points.length - 1 && lengths[next] < at) next++;
        const t = clamp((at - lengths[next - 1]) / (lengths[next] - lengths[next - 1] || 1), 0, 1);
        result.push([mix(points[next - 1][0], points[next][0], t), mix(points[next - 1][1], points[next][1], t)]);
    }
    return result;
}

/* ---------- objects ---------- */

// round corners
const soften = (points, times = 2) => times ? soften([points[0], ...points.slice(0, -1).flatMap(([x, y], i) => {
    const [a, b] = points[i + 1];
    return [[mix(x, a, 0.2), mix(y, b, 0.2)], [mix(x, a, 0.8), mix(y, b, 0.8)]];
}), points[points.length - 1]], times - 1) : points;

const things = {
    telefon(cx, cy, s) {
        const [w, h, r] = [s * 0.27, s * 0.52, s * 0.07];
        const outline = [[-1, 1], [-1, -1], [1, -1], [1, 1]].flatMap(([sx, sy], i) =>
            arc(sx * (w - r), sy * (h - r), r, r, Math.PI / 2 * (1 + i), Math.PI / 2 * (2 + i), 8));
        const tilt = 0.14;
        const turn = ([x, y]) => [cx + x * Math.cos(tilt) - y * Math.sin(tilt), cy + x * Math.sin(tilt) + y * Math.cos(tilt)];
        const lead = curve([[-s * 0.8, h * 0.95], [-s * 0.52, h * 1.12], [-s * 0.26, h * 1.03], [0, h]]);
        return { points: [...lead, ...outline, [0, h]].map(turn), dot: turn([0, h * 0.78]) };
    },
    wagen(cx, cy, s) {
        const p = (x, y) => [cx + x * s, cy + y * s];
        const wheel = x => arc(cx + x * s, cy + 0.24 * s, s * 0.145, s * 0.145, Math.PI, Math.PI * 3, 36);
        return {
            points: [...curve([p(-1.0, 0.36), p(-0.86, 0.33), p(-0.74, 0.25), p(-0.625, 0.24)]), ...wheel(-0.48), ...arc(cx - 0.48 * s, cy + 0.24 * s, s * 0.145, s * 0.145, Math.PI, Math.PI * 2, 18),
                ...wheel(0.44), ...arc(cx + 0.44 * s, cy + 0.24 * s, s * 0.145, s * 0.145, Math.PI, Math.PI * 2, 18), p(0.8, 0.24),
                ...curve([p(0.8, 0.24), p(0.84, 0.08), p(0.78, -0.08), p(0.52, -0.12), p(0.3, -0.33), p(-0.02, -0.38), p(-0.26, -0.33), p(-0.46, -0.1), p(-0.74, -0.04), p(-0.86, 0.06), p(-0.86, 0.24)])],
            dot: p(-0.48, 0.24),
        };
    },
    waffe(cx, cy, s) {
        const p = (x, y) => [cx + x * s, cy + y * s];
        return {
            points: soften([p(-1.0, 0.0), p(-0.72, -0.08), p(-0.72, -0.27), p(0.5, -0.27), p(0.56, -0.2), p(0.5, -0.1), p(0.62, 0.5), p(0.33, 0.55), p(0.2, 0.08),
                ...arc(cx + 0.04 * s, cy + 0.08 * s, s * 0.16, s * 0.14, 0, Math.PI * 1.1, 16), p(-0.12, -0.08), p(-0.72, -0.08)]),
            dot: p(0.05, 0.04),
        };
    },
};

/* ---------- map: rough coast, 0 to 1 ---------- */

const COAST = [[0.4, 0.03], [0.55, 0.02], [0.68, 0.09], [0.76, 0.2], [0.8, 0.33], [0.77, 0.46], [0.8, 0.6], [0.75, 0.73], [0.69, 0.82], [0.66, 0.93], [0.56, 0.985],
    [0.48, 0.93], [0.42, 0.86], [0.31, 0.83], [0.25, 0.74], [0.29, 0.63], [0.21, 0.54], [0.22, 0.41], [0.29, 0.33], [0.27, 0.22], [0.33, 0.12]];

const onMap = ([x, y], w, h) => {
    const size = Math.min(w * 1.05, h * 0.96);
    return [w / 2 + (x - 0.51) * size, h / 2 + (y - 0.5) * size];
};

const spin = ([x, y], angle) => [x * Math.cos(angle) - y * Math.sin(angle), x * Math.sin(angle) + y * Math.cos(angle)];

// figures span about -1 to 1
function frameOf(w, h) {
    const s = Math.min(w * 0.4, h * 0.5);
    return { s, unit: ([x, y]) => [w * 0.52 + x * s, h * 0.46 + y * s] };
}
function figure(points, dot, w, h, color, radius = 0.6, middle = [0, 0]) {
    const { s, unit } = frameOf(w, h);
    return { line: even(points.map(unit)), dot: unit(dot), field: [...unit(middle), s * radius], color };
}

/* ---------- scenes: line, dot, field (x, y, radius), colour ---------- */

const scenes = {
    profil({ look, color, scale = 1 }, w, h) {
        const s = Math.min(w * 0.48, h * 0.44) * scale;
        const [cx, cy] = [w * 0.54, h * 0.46];
        const place = ([x, y]) => [cx + x * s, cy + y * s];
        return { line: even(profile(look).map(place)), dot: place(AUGE(look)), field: [cx + s * 0.04, cy - s * 0.04, s * 0.66], color, wide: true, zusatz: zusatz(look).map(part => ({ ...part, line: part.line.map(place) })) };
    },

    frage({ color = 'lilac' }, w, h) {
        const s = Math.min(w, h) * 0.42;
        const [cx, cy] = [w / 2, h * 0.42];
        const mark = [[-1.2, 0.1], [-0.8, 0.02], [-0.5, -0.32], [-0.36, -0.74], [0, -0.92], [0.38, -0.76], [0.48, -0.42], [0.3, -0.12], [0.06, 0.1], [0, 0.42]];
        return { line: even(curve(mark.map(([x, y]) => [cx + x * s, cy + y * s]))), dot: [cx, cy + s * 0.76], field: [cx, cy - s * 0.12, s * 0.72], color };
    },

    ding({ thing, color }, w, h) {
        const s = Math.min(w * 0.46, h * 0.5);
        const { points, dot } = things[thing](w / 2, h * 0.46, s);
        return { line: even(points), dot, field: [w / 2, h * 0.46, s * 0.62], color };
    },

    // ring split by reasons
    ring({ percent, parts, current, color, middle }, w, h, seconds, calm) {
        const size = Math.min(w, h);
        const [cx, cy, radius] = [w / 2, h * 0.47, size * 0.36];
        const grown = calm ? 1 : 1 - Math.pow(1 - clamp((seconds - 0.25) / 1.7, 0, 1), 4);
        const angleOf = value => -Math.PI / 2 + TAU * Math.max(0.004, value * grown / 100);
        const on = value => [cx + Math.cos(angleOf(value)) * radius, cy + Math.sin(angleOf(value)) * radius];
        let sum = 0;
        const ends = parts.map(part => sum += part);
        return {
            line: even(arc(cx, cy, radius, radius, -Math.PI / 2, angleOf(percent), 200)),
            dot: on(current >= 0 ? ends[current] : percent),
            field: [cx, cy, size * mix(0.14, 0.29, grown)],
            color, stiff: true, ring: [cx, cy, radius], count: middle ?? Math.round(percent * grown),
            marks: ends.slice(0, -1).map(on),
            bright: current >= 0 ? [cx, cy, radius, angleOf(ends[current] - parts[current]), angleOf(ends[current])] : null,
        };
    },

    // visit each contact and return
    netz({ nodes, current, color }, w, h) {
        const [cx, cy] = [w / 2, h * 0.48];
        const spots = webSpots(nodes, w, h);
        const points = [[w * 0.12, h * 0.605], [w * 0.22, h * 0.585], [cx - 20, cy + 6], [cx, cy]];
        spots.forEach(([x, y]) => {
            const [dx, dy] = [x - cx, y - cy];
            const bend = 0.13;
            points.push([cx + dx * 0.55 - dy * bend, cy + dy * 0.55 + dx * bend], [x, y], [cx + dx * 0.55 + dy * bend, cy + dy * 0.55 - dx * bend], [cx, cy]);
        });
        const at = current >= 0 && spots[current] ? spots[current] : [cx, cy];
        return {
            line: even(curve(points)), dot: at, color, pins: spots,
            field: [mix(cx, at[0], 0.55), mix(cy, at[1], 0.55), Math.min(w, h) * (current >= 0 ? 0.2 : 0.24)],
        };
    },

    // route over the island
    karte({ places, current, color }, w, h) {
        const spots = places.map(place => onMap(place, w, h));
        const points = [[w * 0.12, h * 0.55]];
        spots.forEach(([x, y]) => {
            const [px, py] = points[points.length - 1];
            points.push([mix(px, x, 0.5) + (y - py) * 0.16, mix(py, y, 0.5) - (x - px) * 0.16], [x, y]);
        });
        const at = spots[current >= 0 ? current : 0] ?? onMap([0.5, 0.5], w, h);
        return {
            line: even(curve(points)), dot: at, color, pins: spots,
            coast: curve([COAST[COAST.length - 1], ...COAST, COAST[0], COAST[1]].map(point => onMap(point, w, h))).slice(16, -16),
            field: [...at, Math.min(w, h) * 0.17],
        };
    },

    // path with loop, one knot per entry
    weg({ steps, current, color, forward, done = 0 }, w, h) {
        const size = Math.min(w, h);
        const loop = size * 0.17;
        const points = [];
        for (let i = 0; i <= 400; i++) {
            const u = i / 400;
            const angle = TAU * smooth(0.3, 0.7, u);
            points.push([mix(w * 0.1, w * 0.94, u) + loop * Math.sin(angle), mix(h * 0.74, h * 0.34, u) + Math.sin(u * TAU) * h * 0.05 - loop * (1 - Math.cos(angle))]);
        }
        const line = even(points);
        const nodes = Array.from({ length: steps }, (_, i) => steps === 1 ? 0.92 : forward ? mix(0.08, 0.95, i / (steps - 1)) : mix(0.92, 0.1, i / (steps - 1)));
        const [x, y] = line[Math.round((nodes[Math.max(0, current)] ?? 0.92) * (BODY - 1))];
        return { line, nodes, done, current: Math.max(0, current), dot: [x, y], field: [x, y - size * 0.03, size * 0.24], color, pulse: true };
    },

    // the turning card
    blatt({ turned, color }, w, h) {
        const size = Math.min(w, h);
        const [cx, cy] = [w * 0.52, h * 0.44];
        const [wide, high, corner] = [size * 0.27, size * 0.36, size * 0.05];
        const [side, tilt] = turned ? [-1, 0.09] : [1, -0.1];
        const points = [[0, high]];
        [[-1, 1], [-1, -1], [1, -1], [1, 1]].forEach(([sx, sy], i) =>
            points.push(...arc(sx * (wide - corner), sy * (high - corner), corner, corner, Math.PI / 2 * (1 + i), Math.PI / 2 * (2 + i), 8)));
        points.push([0, high]);
        const flip = points.map(([x, y]) => [cx + side * x * Math.cos(tilt) - y * Math.sin(tilt), cy + side * x * Math.sin(tilt) + y * Math.cos(tilt)]);
        const [x, y] = flip[0];
        const lead = curve([[x - size * 0.4, y + size * 0.03], [x - size * 0.27, y + size * 0.09], [x - size * 0.12, y + size * 0.04], [x, y]]);
        return { line: even([...lead, ...flip]), dot: [cx, cy - high * 0.66], field: [cx, cy, size * 0.31], color };
    },

    // preview: the line frames the picture, upright or wide after it
    vorschau({ bild, papier, turned }, w, h) {
        const ratio = papier ? 0.75 : bild.width >= bild.height ? 1.36 : 0.8;
        const wide = Math.min(w * 0.84, h * 0.8 * ratio) / 2;
        const high = wide / ratio;
        const [cx, cy, corner] = [w * 0.5, h * 0.46, papier ? 14 : 3];
        const tilt = papier ? (turned ? 0.05 : -0.05) : 0;
        const edge = [[-1, 1], [-1, -1], [1, -1], [1, 1]].flatMap(([sx, sy], i) =>
            arc(sx * (wide - corner), sy * (high - corner), corner, corner, Math.PI / 2 * (1 + i), Math.PI / 2 * (2 + i), 8));
        const turn = point => { const [x, y] = spin(point, tilt); return [cx + x, cy + y]; };
        const rand = even([...edge, edge[0]].map(turn), 361).slice(0, -1);
        return { line: even([...edge, edge[0]].map(turn)), rand, tilt, bild, unten: [cx, cy + high + wide * Math.abs(Math.sin(tilt))], innen: (x, y) => { const [px, py] = spin([x - cx, y - cy], -tilt); return Math.abs(px) < wide + 4 && Math.abs(py) < high + 4; } };
    },

    /* ---------- section shapes ---------- */

    lupe: ({ color }, w, h) => figure([...curve([[-1.0, 0.82], [-0.8, 0.86], [-0.55, 0.68], [-0.27, 0.36]]), ...arc(0.12, -0.08, 0.55, 0.55, Math.PI * 0.73, Math.PI * 2.75, 60)], [0.12, -0.08], w, h, color),

    // the pupil follows the reader
    auge({ color, current }, w, h) {
        const lid = curve([[-1.1, 0.12], [-0.98, 0.08], [-0.55, 0.38], [0, 0.5], [0.55, 0.38], [0.98, 0.02], [0.6, -0.31], [0.28, -0.42], [0, -0.45]]);
        const rest = curve([[0, -0.45], [-0.28, -0.42], [-0.6, -0.31], [-0.94, 0]]);
        const look = current >= 0 ? [-0.13, -0.08 + Math.min(4, current) * 0.05] : [0, -0.04];
        return figure([...lid, ...arc(0, -0.07, 0.38, 0.38, -Math.PI / 2, -Math.PI * 2.5, 50), ...rest], look, w, h, color);
    },

    schellen: ({ color }, w, h) => figure([[-1.15, 0.2], [-1.02, 0.1], ...arc(-0.52, 0, 0.42, 0.42, Math.PI * 0.95, Math.PI * 4, 70),
        ...Array.from({ length: 41 }, (_, i) => [mix(-0.1, 0.1, i / 40) + 0.035 * Math.sin(i / 40 * TAU * 3), 0.05 * Math.sin(i / 40 * TAU * 3 + 1.2) - 0.047]),
        ...arc(0.52, 0, 0.42, 0.42, Math.PI, Math.PI * 3.9, 70)], [0.52, 0], w, h, color),

    umschlag: ({ color }, w, h) => figure([[-1.1, -0.3], [-0.78, -0.48], [-0.78, 0.5], [0.78, 0.5], [0.78, -0.48], [-0.78, -0.48], [0, 0.12], [0.78, -0.48]], [0, 0.12], w, h, color),

    schrift({ color, rows = 3 }, w, h) {
        const points = [[-1.05, -0.32]];
        for (let row = 0; row < rows; row++) {
            const long = row === rows - 1 ? 0.25 : 0.85;
            const count = Math.round((long + 0.85) * 6.5);
            for (let i = 0; i <= count * 14; i++) {
                const angle = TAU * i / 14;
                const tall = 0.075 + 0.045 * Math.sin((Math.floor(i / 14) + row * 3) * 2.4);
                points.push([mix(-0.85, long, i / count / 14) + 0.05 * Math.sin(angle), -0.36 + row * 0.42 - tall * (1 - Math.cos(angle))]);
            }
        }
        return figure(points, points[points.length - 1], w, h, color);
    },

    unterschrift: ({ color }, w, h) => {
        const end = [0.98, 0.36];
        return figure(curve([[-1.1, 0.2], [-0.9, 0.05], [-0.66, -0.55], [-0.56, -0.2], [-0.64, 0.24], [-0.42, -0.2], [-0.24, -0.5], [-0.2, 0.08], [-0.04, -0.12], [0.04, 0.08], [0.16, -0.14],
            [0.24, 0.08], [0.38, -0.16], [0.46, 0.08], [0.66, -0.04], [0.92, 0.02], [0.6, 0.3], [-0.2, 0.42], [-0.72, 0.5], [0.1, 0.42], end]), end, w, h, color);
    },

    // arrow back, it returns
    wieder({ color }, w, h) {
        const ring = arc(0, 0, 0.6, 0.6, Math.PI, Math.PI * 2.72, 80);
        const [x, y] = ring[80];
        return figure([[-1.05, 0.2], [-0.8, 0.12], ...ring, [x + 0.02, y - 0.26], [x, y], [x + 0.26, y + 0.04]], [0, 0], w, h, color);
    },

    kiste: ({ color }, w, h) => figure([[-1.05, -0.1], [-0.68, -0.26], [0, -0.56], [0.68, -0.26], [0, 0.06], [-0.68, -0.26], [-0.68, 0.4], [0, 0.74], [0, 0.06], [0, 0.74], [0.68, 0.4], [0.68, -0.26]],
        [0, -0.25], w, h, color),

    klammer({ color }, w, h) {
        const clip = [[-0.3, 0.42], ...arc(0, -0.5, 0.3, 0.3, Math.PI, TAU, 20), ...arc(0.075, 0.55, 0.225, 0.225, 0, Math.PI, 20), ...arc(0, -0.3, 0.15, 0.15, Math.PI, TAU, 16), [0.15, 0.34]];
        const turned = clip.map(([x, y]) => spin([x, y], 0.5));
        return figure([...curve([[-1.05, 0.55], [-0.85, 0.72], [-0.6, 0.6], turned[0]]), ...turned], turned[turned.length - 1], w, h, color);
    },

    // text rows, the dot reads along
    zeilen({ color, rows, current, knots }, w, h) {
        const gap = 1.1 / Math.max(1, rows - 1);
        const points = [];
        const starts = [];
        for (let row = 0; row < rows; row++) {
            const to = row % 2 ? -1 : 1;
            const y = -0.55 + row * gap;
            starts.push([knots ? [-0.35, 0.3, -0.1, 0.45, -0.5][row % 5] : -0.72, y]);
            points.push([-to * 0.72, y], [to * 0.72, y]);
            if (row < rows - 1) points.push(...arc(to * 0.72, y + gap / 2, gap / 2, gap / 2, -Math.PI / 2, to > 0 ? Math.PI / 2 : -Math.PI * 1.5, 12));
        }
        const { unit } = frameOf(w, h);
        const scene = figure([[-1.05, -0.5], ...points], starts[Math.max(0, current)] ?? starts[0], w, h, color);
        return { ...scene, spots: starts.map(unit), pins: knots ? starts.map(unit) : undefined };
    },

    schluessel({ color }, w, h) {
        const key = [...arc(-0.42, 0, 0.32, 0.32, Math.PI, Math.PI * 4, 60), [0.6, 0], [0.6, 0.22], [0.6, 0], [0.88, 0], [0.88, 0.28]].map(point => spin(point, -0.32));
        return figure([...curve([[-1.12, 0.42], [-0.95, 0.38], key[0]]), ...key], spin([-0.42, 0], -0.32), w, h, color);
    },

    stift({ color }, w, h) {
        const tip = [-0.42, 0.52];
        const pen = [[0, 0], [0.3, -0.13], [0.3, 0.13], [1.3, 0.13], [1.3, -0.13], [0.3, -0.13], [0.3, 0.13], [0, 0]].map(point => spin(point, -0.85)).map(([x, y]) => [x + tip[0], y + tip[1]]);
        return figure([...curve([[-1.15, 0.5], [-1.0, 0.44], [-0.92, 0.58], [-0.82, 0.46], [-0.74, 0.58], [-0.64, 0.46], [-0.56, 0.56], tip]), ...pen], tip, w, h, color);
    },

    // four stairs, dot on the current
    treppe({ color, current }, w, h) {
        const points = [[-1.05, 0.56]];
        const spots = [];
        for (let i = 0; i < 4; i++) {
            const [x, y] = [-0.95 + i * 0.48, 0.56 - i * 0.34];
            points.push([x, y], [x + 0.48, y]);
            spots.push([x + 0.24, y - 0.045]);
        }
        const { unit } = frameOf(w, h);
        return { ...figure(points, spots[clamp(current, 0, 3)], w, h, color, 0.42, spots[clamp(current, 0, 3)]), spots: spots.map(unit) };
    },

    gruppe({ color }, w, h) {
        const one = (x, k) => [...curve([[x - 0.42 * k, 0.6], [x - 0.36 * k, 0.6 - 0.3 * k], [x - 0.1 * k, 0.6 - 0.42 * k]]), ...arc(x, 0.6 - 0.72 * k, 0.27 * k, 0.29 * k, Math.PI * 0.64, Math.PI * 2.36, 36),
            ...curve([[x + 0.1 * k, 0.6 - 0.42 * k], [x + 0.36 * k, 0.6 - 0.3 * k], [x + 0.42 * k, 0.6]])];
        return figure([[-1.12, 0.62], ...one(-0.66, 0.82), ...one(0, 1.18), ...one(0.66, 0.82), [1.12, 0.62]], [0, 0.6 - 0.72 * 1.18], w, h, color);
    },

    korb: ({ color }, w, h) => figure([[-1.05, -0.3], [-0.8, -0.42], [0.58, -0.42], [0.46, -0.42], [0.36, 0.68], [-0.36, 0.68], [-0.46, -0.42], [-0.18, -0.42], [-0.15, -0.6], [0.15, -0.6], [0.18, -0.42]],
        [0, 0.1], w, h, color),

    // trend over weeks
    kurve({ values, current, color }, w, h) {
        const spots = values.map((value, i) => [mix(w * 0.14, w * 0.9, i / (values.length - 1)), h * 0.84 - h * 0.7 * value / 100]);
        const at = spots[current] ?? spots[spots.length - 1];
        return { line: even(curve(spots)), dot: at, field: [...at, Math.min(w, h) * 0.2], color, pins: spots, spots, floor: h * 0.9 };
    },

    // framed poster, photo or printout
    rahmen({ inner, look, color, wide = false }, w, h) {
        const [x, y] = wide ? [0.92, 0.6] : [0.62, 0.86];
        const start = y * 0.62;
        const content = inner === 'profil'
            ? profile(look).filter(([px]) => px <= 1.02).map(([px, py]) => [px * 0.6, py * (wide ? 0.52 : 0.6) - (wide ? 0.02 : 0.08)])
            : inner === 'halle'
                ? [[-0.7, 0.36], [-0.5, 0.36], [-0.5, -0.08], [-0.2, -0.3], [0.1, -0.08], [0.1, 0.36], [0.1, 0.06], [0.52, 0.06], [0.52, 0.36], [0.3, 0.36], [0.3, 0.2], [0.18, 0.2], [0.18, 0.36], [0.8, 0.36]]
                : inner === 'wagen'
                    ? things.wagen(0.02, 0.02, 0.72).points
                    : [0, 1, 2, 3, 4].flatMap(row => row % 2 ? [[0.42, -0.5 + row * 0.24], [-0.42, -0.5 + row * 0.24]] : [[-0.42, -0.5 + row * 0.24], [0.42 - (row === 4 ? 0.4 : 0), -0.5 + row * 0.24]]);
        const edge = [[-x, start], [-x, y], [x, y], [x, -y], [-x, -y], [-x, start]];
        const eye = inner === 'profil' ? [-0.225 * 0.6, -0.07 * (wide ? 0.52 : 0.6) - (wide ? 0.02 : 0.08)] : inner === 'wagen' ? [0.02 - 0.48 * 0.72, 0.02 + 0.24 * 0.72] : inner === 'halle' ? [-0.2, 0.08] : content[content.length - 1];
        return figure([[-1.08, start + 0.08], ...edge, ...content], eye, w, h, color);
    },

    // two records merge, one line
    zwei({ left, right, color }, w, h) {
        const s = Math.min(w * 0.235, h * 0.42);
        const cy = h * 0.44;
        const [ax, bx] = [w / 2 - s * 0.92, w / 2 + s * 0.92];
        const a = profile(left).filter(([x]) => x <= 0.98).map(([x, y]) => [ax - x * s, cy + y * s]).reverse();
        const b = profile(right).map(([x, y]) => [bx + x * s, cy + y * s]);
        return { line: even([...a, ...b]), dot: [bx - 0.225 * s, cy - 0.07 * s], field: [bx, cy - 0.05 * s, s * 0.68], color, wide: true, eyes: [[ax + 0.225 * s, cy - 0.07 * s]] };
    },

    tuer: ({ color }, w, h) => figure([[-1.08, 0.74], [-0.42, 0.74], [-0.42, -0.74], [0.42, -0.74], [0.42, 0.74], [-0.42, 0.74], [-0.42, -0.74], [0.16, -0.54], [0.16, 0.94], [-0.42, 0.74], [1.05, 0.74]], [0.05, 0.16], w, h, color),

    schild: ({ color }, w, h) => figure([[-1.08, 0.1], ...curve([[-0.92, 0.04], [-0.6, -0.1], [-0.58, -0.5], [-0.3, -0.56], [0, -0.76], [0.3, -0.56], [0.58, -0.5], [0.56, 0.02], [0.34, 0.46], [0, 0.78], [-0.34, 0.46], [-0.58, -0.08]])], [0, -0.02], w, h, color),

    maske: ({ color }, w, h) => figure([[-1.12, -0.1], ...curve([[-1.0, -0.16], [-0.82, -0.3], [-0.4, -0.36], [0, -0.22], [0.4, -0.36], [0.82, -0.3], [0.76, 0.08], [0.42, 0.34], [0.14, 0.16], [0, 0.04], [-0.14, 0.16], [-0.42, 0.34], [-0.74, 0.1], [-0.62, -0.06]]),
        ...arc(-0.38, -0.02, 0.2, 0.12, Math.PI, Math.PI * 3, 30)], [0.38, -0.02], w, h, color),

    glocke: ({ color }, w, h) => figure([[-1.08, 0.5], [-0.62, 0.46], ...curve([[-0.62, 0.46], [-0.44, 0.24], [-0.42, -0.14], [-0.28, -0.46], [-0.06, -0.58], [0, -0.76], [0.06, -0.58], [0.28, -0.46], [0.42, -0.14], [0.44, 0.24], [0.62, 0.46]]), [-0.62, 0.46]], [0, 0.64], w, h, color),

    haken: ({ color }, w, h) => figure([[-1.05, 0.0], ...soften([[-0.95, -0.02], [-0.55, 0.04], [-0.14, 0.48], [0.72, -0.52]], 1)], [0.72, -0.52], w, h, color, 0.66),

    schloss: ({ color }, w, h) => figure([[-1.08, 0.6], [-0.52, 0.66], [-0.52, -0.1], [-0.32, -0.1], [-0.32, -0.36], ...arc(0, -0.36, 0.32, 0.32, Math.PI, TAU, 24), [0.32, -0.1], [-0.32, -0.1], [0.52, -0.1], [0.52, 0.66], [-0.52, 0.66]], [0, 0.24], w, h, color),

    zahnrad({ color }, w, h) {
        const points = [[-1.08, 0.1], [-0.85, 0.06]];
        for (let i = 0; i <= 8; i++) {
            const at = Math.PI + TAU * i / 8;
            for (const [offset, radius] of i < 8 ? [[-0.2, 0.52], [-0.14, 0.7], [0.14, 0.7], [0.2, 0.52]] : [[-0.2, 0.52]]) points.push([Math.cos(at + offset) * radius, Math.sin(at + offset) * radius]);
        }
        points.push(...arc(0, 0, 0.24, 0.24, Math.PI, Math.PI * 3, 30));
        return figure(points, [0, 0], w, h, color);
    },

    // one corner per category, further out is better
    netzwert({ color, values, current }, w, h) {
        const spots = values.map((value, i) => {
            const angle = -Math.PI / 2 + TAU * i / values.length;
            return [Math.cos(angle) * (0.14 + 0.62 * value / 5), Math.sin(angle) * (0.14 + 0.62 * value / 5)];
        });
        const { unit } = frameOf(w, h);
        const scene = figure([[-1.08, -0.5], ...spots, spots[0]], spots[current] ?? [0, 0], w, h, color, 0.4);
        const ends = values.map((_, i) => unit([Math.cos(-Math.PI / 2 + TAU * i / values.length) * 0.92, Math.sin(-Math.PI / 2 + TAU * i / values.length) * 0.92]));
        return { ...scene, pins: spots.map(unit), spots: ends };
    },

    knoten(_, w, h) {
        const size = Math.min(w, h);
        const points = [];
        for (let i = 0; i <= 500; i++) {
            const t = Math.PI + TAU * 0.94 * i / 500;
            points.push([w / 2 + size * 0.36 * Math.sin(3 * t + 0.5), h * 0.46 + size * 0.26 * Math.sin(4 * t)]);
        }
        return { line: even(points), dot: points[500], field: [w / 2, h * 0.46, size * 0.22], color: 'ocher' };
    },
};

function webSpots(count, w, h) {
    const [cx, cy] = [w / 2, h * 0.48];
    return Array.from({ length: count }, (_, i) => {
        const angle = -Math.PI * 0.62 + TAU * i / count;
        const far = i % 2 && count > 3 ? 0.82 : 1;
        return [cx + Math.cos(angle) * w * 0.32 * far, cy + Math.sin(angle) * h * 0.34 * far];
    });
}

// label spots, relative to the stage
export function spots(shape, w, h) {
    const scene = scenes[shape.kind](shape, w, h, 99, true);
    if (shape.kind === 'karte') return shape.places.map(place => onMap(place, w, h));
    if (shape.kind === 'vorschau') return [scene.unten];
    if (shape.kind === 'blatt') return [[scene.field[0], scene.field[1]]];
    return scene.spots ?? scene.pins ?? scene.nodes?.map(at => scene.line[Math.round(at * (BODY - 1))]) ?? [];
}

/* ---------- stage ---------- */

// stage: element drawn into. anchor(): { left, right, y, side } of the underline or null.
export function attach(canvas, { stage, anchor, isCalm }) {
    const g = canvas.getContext('2d');
    const points = [];
    const dot = { x: 0, y: 0, vx: 0, vy: 0, r: 0 };
    let field = null;
    let shape = null;
    let key = '';
    let colors = null;
    let pointer = null;
    let request = 0;
    let last = 0;
    let clock = 0;
    let entered = 0;
    let awakeUntil = 0;
    let phase = 0;

    function readColors() {
        const style = getComputedStyle(document.documentElement);
        const read = name => { g.fillStyle = style.getPropertyValue(name).trim(); return g.fillStyle; };
        const channels = name => [1, 3, 5].map(i => parseInt(read(name).slice(i, i + 2), 16));
        colors = { ink: read('--color-ink'), paper: read('--color-paper'), font: style.getPropertyValue('--font-display') };
        for (const tone of ['clay', 'sage', 'ocher', 'lilac', 'sky']) colors[tone] = channels(`--color-field-${tone}`);
    }

    function spring(point, x, y, stiffness, damping, dt) {
        point.vx += (stiffness * (x - point.x) - damping * point.vx) * dt;
        point.vy += (stiffness * (y - point.y) - damping * point.vy) * dt;
        point.x += point.vx * dt;
        point.y += point.vy * dt;
    }

    function circle(x, y, radius) {
        g.beginPath();
        g.arc(x, y, Math.max(0, radius), 0, TAU);
    }

    function stroke(width, alpha = 1) {
        g.strokeStyle = colors.ink;
        g.lineWidth = width;
        g.globalAlpha = alpha;
        g.stroke();
        g.globalAlpha = 1;
    }

    // underline in the text and the way to the drawing
    function tail(body) {
        const start = body[0];
        const mark = anchor();
        if (!mark) return even([[start[0] - 60, start[1] + 20], start], TAIL);
        const [sx, sy] = start;
        const { left, right, y, phone } = mark;
        if (phone) {
            const edge = 9;
            const down = Math.max(14, Math.min(40, (y - sy) * 0.3));
            return even([[right, y], ...curve([[left + 24, y], [edge + 5, y - 5], [edge, y - down], [edge, mix(y, sy, 0.6)], [edge + 3, sy + 12], [sx, sy]])], TAIL);
        }
        const line = [[left, y]];
        for (let i = 1; i <= 8; i++) line.push([mix(left, right, i / 8), y + Math.sin(i * 1.1) * 0.9]);
        // large rises run beside the text column
        const rise = sy - y;
        if (Math.abs(rise) > 110) {
            const [way, lane] = [Math.sign(rise), right + Math.min(44, (sx - right) * 0.4)];
            const [ax, ay] = [body[10][0] - sx, body[10][1] - sy];
            return even([...line, ...curve([line[8], [mix(right, lane, 0.75), y + way * 12], [lane, y + way * 46], [lane, mix(y, sy, 0.5)], [lane + 2, sy - way * 46], [sx - ax * 0.6, sy - ay * 0.6], [sx, sy]]).slice(1)], TAIL);
        }
        const pull = Math.max(30, (sx - right) * 0.55);
        // turn towards the drawing
        const [ax, ay] = [body[8][0] - sx, body[8][1] - sy];
        const long = Math.hypot(ax, ay) || 1;
        const [ex, ey] = [sx - ax / long * pull, sy - ay / long * pull];
        const from = line[8];
        for (let i = 1; i <= 24; i++) {
            const t = i / 24;
            const b = (p0, p1, p2, p3) => (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3;
            line.push([b(from[0], from[0] + pull, ex, sx), b(from[1], from[1], ey, sy)]);
        }
        return even(line, TAIL);
    }

    function compute(calm) {
        const box = stage.getBoundingClientRect();
        const scene = scenes[shape.kind](shape, box.width, box.height, clock - entered, calm);
        const move = ([x, y]) => [x + box.left, y + box.top];
        scene.box = box;
        scene.body = scene.line.map(move);
        scene.all = [...tail(scene.body), ...scene.body];
        scene.dot = move(scene.dot);
        const room = scene.field[2] * 1.12;
        scene.field = [...move([clamp(scene.field[0], room, Math.max(room, box.width - room)), clamp(scene.field[1], room, Math.max(room, box.height - room))]), scene.field[2]];
        if (scene.floor) scene.floor += box.top;
        for (const name of ['pins', 'marks', 'coast', 'eyes']) scene[name] = scene[name]?.map(move);
        for (const name of ['ring', 'bright']) if (scene[name]) scene[name] = [...move(scene[name]), ...scene[name].slice(2)];
        return scene;
    }

    function move(scene, seconds, dt, calm) {
        if (points.length === 0) {
            scene.all.forEach(([x, y]) => points.push({ x, y, vx: 0, vy: 0 }));
            [dot.x, dot.y] = scene.dot;
        }
        const settled = scene.stiff && seconds > 1.1;
        points.forEach((point, i) => {
            let [x, y] = scene.all[i];
            if (calm) return void Object.assign(point, { x, y, vx: 0, vy: 0 });
            if (i < TAIL) {
                // underline follows tighter, else it smears
                const soft = smooth(0.45, 1, i / TAIL);
                spring(point, x, y, mix(520, 170, soft), mix(38, 20, soft), dt);
                return;
            }
            if (pointer) {
                const [dx, dy] = [x - pointer[0], y - pointer[1]];
                const distance = Math.hypot(dx, dy) || 1;
                const push = Math.max(0, 1 - distance / 90) * 26;
                x += dx / distance * push;
                y += dy / distance * push;
            }
            // the change runs as a wave
            const pull = clock <= 0.4 ? 1 : smooth(0, 0.16, seconds - (i - TAIL) / BODY * 0.34);
            spring(point, x, y, (settled ? 420 : 130) * pull, settled ? 38 : 16, dt);
        });
        if (calm) {
            Object.assign(dot, { x: scene.dot[0], y: scene.dot[1], vx: 0, vy: 0, r: 9 });
        } else {
            spring(dot, ...scene.dot, scene.stiff ? 260 : 150, scene.stiff ? 26 : 16, dt);
            dot.r += (9 - dot.r) * Math.min(1, dt * 7);
        }
        const color = colors[scene.color];
        field ??= { x: scene.field[0], y: scene.field[1], r: 0, color: [...color] };
        const ease = calm ? 1 : Math.min(1, dt * 5.5);
        field.x += (scene.field[0] - field.x) * ease;
        field.y += (scene.field[1] - field.y) * ease;
        field.r += (scene.field[2] - field.r) * ease;
        field.color = field.color.map((channel, i) => mix(channel, color[i], ease));
    }

    function trace(list) {
        g.beginPath();
        list.forEach(([x, y], i) => i ? g.lineTo(x, y) : g.moveTo(x, y));
    }

    function paint(scene, seconds, awake, calm) {
        const shown = calm ? 1 : smooth(0.1, 0.9, seconds);
        if (scene.coast) {
            trace(scene.coast);
            g.fillStyle = colors.ink;
            g.globalAlpha = 0.045 * shown;
            g.fill();
            stroke(1.25, 0.3 * shown);
        }
        g.beginPath();
        for (let i = 0; i <= 72; i++) {
            const angle = TAU * i / 72;
            const radius = field.r * (1 + 0.07 * Math.sin(2 * angle + phase * 0.5) + 0.05 * Math.sin(3 * angle - phase * 0.7) + 0.025 * Math.sin(5 * angle + phase * 0.9));
            g.lineTo(field.x + Math.cos(angle) * radius, field.y + Math.sin(angle) * radius);
        }
        g.closePath();
        g.fillStyle = `rgb(${field.color.map(Math.round).join(',')})`;
        g.fill();

        if (scene.ring) {
            const [cx, cy, radius] = scene.ring;
            circle(cx, cy, radius);
            stroke(2.5, 0.16 * shown);
            g.globalAlpha = shown;
            g.fillStyle = scene.color === 'clay' || scene.color === 'sky' ? colors.ink : colors.paper;
            g.font = `300 ${Math.round(radius * 0.72)}px ${colors.font}`;
            g.textAlign = 'center';
            g.textBaseline = 'middle';
            g.fillText(scene.count, cx, cy + 4);
            g.globalAlpha = 1;
        }

        // first page draws itself
        const drawn = calm ? N : Math.max(2, Math.ceil(N * (1 - Math.pow(1 - clamp((clock - 0.15) / 1.8, 0, 1), 3))));
        const swing = i => i < TAIL * 0.6 ? 0 : 1.3;
        const sway = i => [points[i].x + Math.sin(i * 0.034 + phase * 0.9) * swing(i), points[i].y + Math.cos(i * 0.029 + phase * 0.8) * swing(i)];
        g.beginPath();
        g.moveTo(...sway(0));
        for (let i = 1; i < drawn - 1; i++) {
            const [here, there] = [sway(i), sway(i + 1)];
            g.quadraticCurveTo(...here, (here[0] + there[0]) / 2, (here[1] + there[1]) / 2);
        }
        stroke(2.75);

        if (scene.bright) {
            const [cx, cy, radius, from, to] = scene.bright;
            g.beginPath();
            g.arc(cx, cy, radius, from, to);
            stroke(9, shown);
        }
        const knot = ([x, y], radius, full) => {
            circle(x, y, radius);
            g.fillStyle = full ? colors.ink : colors.paper;
            g.fill();
            stroke(2.5);
        };
        if (scene.floor) {
            scene.pins.forEach(([x, y]) => {
                trace([[x, y + 10], [x, scene.floor]]);
                stroke(1, 0.22 * shown);
            });
        }
        scene.eyes?.forEach(([x, y]) => {
            circle(x, y, 8 * shown);
            g.fillStyle = colors.ink;
            g.fill();
        });
        scene.marks?.forEach(point => knot(point, 5.5 * shown));
        scene.pins?.forEach((point, i) => knot(point, 8 * (calm ? 1 : smooth(0.35 + i * 0.09, 0.95 + i * 0.09, seconds))));
        scene.nodes?.forEach((at, i) => {
            const point = points[TAIL + Math.round(at * (BODY - 1))];
            if (i !== scene.current) knot([point.x, point.y], 7 * (calm ? 1 : smooth(0.1 + i * 0.08, 0.7 + i * 0.08, seconds)), i < scene.done);
        });

        if (scene.pulse && !calm) {
            const beat = phase * 0.55 % 1;
            circle(dot.x, dot.y, dot.r + beat * 20);
            stroke(1.5, (1 - beat) * 0.55 * awake);
        }
        circle(dot.x, dot.y, dot.r);
        g.fillStyle = colors.ink;
        g.fill();
    }

    function frame(now) {
        request = 0;
        const [w, h] = [canvas.clientWidth, canvas.clientHeight];
        if (!shape || !w || !h) return;
        const calm = isCalm();
        const density = Math.min(2, devicePixelRatio || 1);
        const [pixelsWide, pixelsHigh] = [Math.round(w * density), Math.round(h * density)];
        if (canvas.width !== pixelsWide || canvas.height !== pixelsHigh) {
            canvas.width = pixelsWide;
            canvas.height = pixelsHigh;
        }
        const passed = clamp(last ? (now - last) / 1000 : STEP_SECONDS, 0.001, 1);
        const steps = Math.ceil(passed / STEP_SECONDS);
        last = now;
        let scene = compute(calm);
        let awake = 0;
        for (let i = 0; i < steps; i++) {
            const dt = passed / steps;
            clock += dt;
            awake = calm ? 0 : clamp((awakeUntil - clock) / FALL_ASLEEP_SECONDS, 0, 1);
            phase += dt * awake;
            move(scene, clock - entered, dt, calm);
        }
        g.setTransform(density, 0, 0, density, 0, 0);
        g.clearRect(0, 0, w, h);
        g.lineCap = g.lineJoin = 'round';
        paint(scene, clock - entered, awake, calm);
        if (awake > 0) request = requestAnimationFrame(frame);
        else last = 0;
    }

    function wake() {
        awakeUntil = clock + AWAKE_SECONDS;
        request ||= requestAnimationFrame(frame);
    }

    addEventListener('pointermove', event => {
        const box = stage.getBoundingClientRect();
        const inside = event.clientX > box.left - 30 && event.clientY > box.top && event.clientY < box.bottom && event.pointerType !== 'touch';
        if (!inside && !pointer) return;
        pointer = inside ? [event.clientX, event.clientY] : null;
        wake();
    }, { passive: true });
    document.documentElement.addEventListener('pointerleave', () => { pointer = null; wake(); });
    addEventListener('scroll', wake, { passive: true });
    new ResizeObserver(wake).observe(canvas);
    new ResizeObserver(wake).observe(stage);
    document.fonts.ready.then(wake);

    return {
        wake,
        // same id: only the dot moves
        show(next, id) {
            if (id !== key) entered = clock;
            key = id;
            shape = scenes[next.kind] ? next : null;
            colors ?? readColors();
            wake();
        },
    };
}
export const sceneFor = (shape, w, h) => scenes[shape.kind](shape, w, h, 99, true);
