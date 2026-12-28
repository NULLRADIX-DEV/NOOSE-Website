// The bookcase in numbers and dots: how many boards, how thick every book, its bands, its covers.
// One unit is a pixel of the screen, y goes down, z comes towards the reader; the spines stand at z = 0.
import { TAU, clamp } from './karte.js';
import { seeded } from './kammer-dinge.js';

const name = text => [...text].reduce((sum, sign) => Math.imul(sum, 31) + sign.codePointAt(0) | 0, 7);

/* ---------- where everything stands ---------- */
// share of its height, by its number of paragraphs
const thick = count => Math.min(0.5, 0.15 + 0.023 * Math.sqrt(Math.max(0, count)));

/** Boards and places for books given as [key, paragraphs], as large as the room allows. */
export function shelve(books, wide, high, phone) {
    const [side, board, cornice, plinth] = phone ? [9, 7, 18, 12] : [16, 11, 34, 22];
    const [least, most] = phone ? [30, 300] : [34, 340];
    const inner = wide - 2 * side - 2 * (phone ? 4 : 14);
    const width = (count, h) => Math.max(Math.min(least, h * 0.4), thick(count) * h);
    const pack = h => {
        const rows = [[]];
        let used = 0;
        for (const book of books) {
            const t = width(book[1], h);
            if (used + t > inner && rows.at(-1).length) { rows.push([]); used = 0; }
            rows.at(-1).push([book, t]);
            used += t;
        }
        return rows;
    };
    const tall = h => Math.round(h * 1.13);
    const height = (rows, h) => cornice + plinth + rows * (tall(h) + board);
    let [low, top] = [36, most];
    for (let i = 0; i < 18; i++) {
        const h = (low + top) / 2;
        if (height(pack(h).length, h) <= high) low = h;
        else top = h;
    }
    const h = Math.floor(low);
    const rows = pack(h);
    const sum = row => row.reduce((all, [, t]) => all + t, 0);
    // a short row leaves room for the scales, a long one fills its board
    const longest = Math.max(...rows.map(sum));
    const room = rows.length === 1 ? Math.min(inner, longest + h * 1.15) : inner;
    const full = room + 2 * side;
    const left = Math.round((wide - full) / 2);
    const start = Math.max(0, Math.round((high - height(rows.length, h)) * 0.4));
    const places = [];
    const floors = [];
    rows.forEach((row, k) => {
        const y = start + cornice + (k + 1) * tall(h) + k * board;
        floors.push(y);
        const spare = room - sum(row);
        const grow = k < rows.length - 1 ? 1 + spare / sum(row) : 1;
        let x = left + side;
        for (const [[key, count], t] of row) {
            const wideOne = t * grow;
            const r = seeded(name(key));
            places.push({ key, count, row: k, t: wideOne - 1.5, h: Math.round(h * (0.87 + 0.13 * r())), x: x + wideOne / 2, y, seed: name(key) });
            x += wideOne;
        }
        row.end = x;
    });
    const last = rows.at(-1);
    const free = left + side + room - last.end;
    return {
        places, floors, h, side, board, cornice, plinth, left, start, wide: full, deep: Math.round(h * 0.74),
        high: height(rows.length, h), tall: tall(h),
        scales: free > h * 0.62 ? { x: last.end + free / 2, y: floors.at(-1), size: Math.min(h * 0.86, free * 0.86) } : null,
    };
}

/* ---------- dots ---------- */
function dots(seed = 5) {
    const list = [];
    const r = seeded(seed);
    const put = (x, y, z, light) => list.push(x, y, z, light * (0.84 + 0.32 * r()));
    const line = ([ax, ay, az], [bx, by, bz], gap, light, end = light) => {
        const count = Math.max(1, Math.round(Math.hypot(bx - ax, by - ay, bz - az) / gap));
        for (let i = 0; i <= count; i++) {
            const t = i / count;
            put(ax + (bx - ax) * t, ay + (by - ay) * t, az + (bz - az) * t, light + (end - light) * t);
        }
    };
    const path = (points, gap, light) => points.slice(1).forEach((p, i) => line(points[i], p, gap, light));
    return { list, r, put, line, path, done: () => new Float32Array(list) };
}

/** The case: frame, boards, cornice and back wall. */
export function bookcase(plan, gap) {
    const d = dots();
    const { left, start, wide, deep, side, board, cornice, plinth, floors, tall } = plan;
    const [l, r, back] = [left, left + wide, -deep];
    const [head, foot] = [start + cornice, floors.at(-1) + board];
    const ground = foot + plinth;
    // uprights, outside and inside, front and back
    for (const x of [l, l + side, r - side, r]) {
        d.line([x, head, 5], [x, ground, 5], gap, 0.95);
        d.line([x, head, 1], [x, ground, 1], gap * 2, 0.4);
    }
    for (const x of [l + side, r - side]) d.line([x, head, back], [x, foot, back], gap * 1.6, 0.42);
    // the back wall in panels
    const panels = Math.max(2, Math.round(wide / 92));
    for (let i = 1; i < panels; i++) {
        const x = l + side + (wide - 2 * side) * i / panels;
        d.line([x, head, back], [x, foot, back], gap * 2.6, 0.2);
    }
    // boards: a thick front edge, the way into the depth, what lies behind
    for (const y of floors) {
        d.line([l + side, y, 5], [r - side, y, 5], gap, 1);
        d.line([l + side, y + board, 5], [r - side, y + board, 5], gap, 0.75);
        d.line([l + side, y, back], [r - side, y, back], gap * 1.6, 0.4);
        for (let x = l + side; x <= r - side; x += gap * 5.4) d.line([x, y + board, 3], [x, y + board, back], gap * 3.4, 0.26, 0.08);
        for (let x = l + side; x <= r - side; x += gap * 6) d.line([x, y, 3], [x, y, back], gap * 3, 0.3, 0.1);
        for (const x of [l + side, r - side]) d.line([x, y, 3], [x, y, back], gap * 1.6, 0.5);
    }
    // the ceiling
    for (let x = l + side; x <= r - side; x += gap * 6) d.line([x, head, 3], [x, head, back], gap * 3, 0.2, 0.06);
    d.line([l + side, head, back], [r - side, head, back], gap * 1.8, 0.35);
    // cornice in three steps with a row of teeth
    const steps = [[0, 5, 0], [0.34, 13, 7], [0.72, 20, 12], [1, 24, 15]];
    for (const [t, z, out] of steps) {
        const y = head - cornice * t;
        d.line([l - out, y, z], [r + out, y, z], gap, t === 0.34 ? 0.5 : 0.95);
        for (const x of [l - out, r + out]) d.line([x, y, z], [x, y, back * 0.8], gap * 2.4, 0.4, 0.1);
    }
    for (let x = l; x <= r; x += gap * 3.4) d.line([x, head - cornice * 0.38, 13], [x, head - cornice * 0.6, 15], gap * 0.9, 0.55);
    // plinth
    d.line([l - 4, ground, 9], [r + 4, ground, 9], gap, 0.95);
    d.line([l - 4, foot + plinth * 0.35, 9], [r + 4, foot + plinth * 0.35, 9], gap, 0.5);
    for (const x of [l - 4, r + 4]) d.line([x, foot + plinth * 0.35, 9], [x, ground, 9], gap, 0.8);
    return d.done();
}

/* ---------- signs on spines and covers, in a circle of one ---------- */
const round = (n, radius, from = 0, to = TAU) => Array.from({ length: n + 1 }, (_, i) => {
    const a = from + (to - from) * i / n;
    return [Math.sin(a) * radius, -Math.cos(a) * radius];
});
const star = (points, out, inner) => Array.from({ length: points * 2 + 1 }, (_, i) => {
    const a = i * Math.PI / points;
    const radius = i % 2 ? inner : out;
    return [Math.sin(a) * radius, -Math.cos(a) * radius];
});
const pan = x => [[[0, -0.62], [x - 0.27, 0.16]], [[0, -0.62], [x + 0.27, 0.16]]].map(([, to]) => [[x, -0.6], to]).concat([round(14, 0.29, TAU / 4, TAU * 3 / 4).map(([a, b]) => [x + a, 0.16 + b * 0.62]), [[x - 0.3, 0.16], [x + 0.3, 0.16]]]);
const SIGNS = [
    // scales
    [[[0, -0.86], [0, 0.8]], [[-0.62, -0.6], [0, -0.7], [0.62, -0.6]], ...pan(-0.62), ...pan(0.62), [[-0.34, 0.86], [0.34, 0.86]], [[-0.2, 0.76], [0.2, 0.76]], round(10, 0.07).map(([x, y]) => [x, y - 0.9])],
    // star in a ring
    [star(5, 0.74, 0.29), round(44, 0.95)],
    // shield
    [[[0, -0.92], [0.72, -0.7], [0.72, 0.05], [0.5, 0.52], [0, 0.94], [-0.5, 0.52], [-0.72, 0.05], [-0.72, -0.7], [0, -0.92]], star(5, 0.42, 0.17), [[-0.72, -0.44], [-0.34, -0.44]], [[0.34, -0.44], [0.72, -0.44]]],
    // wreath
    [...[-1, 1].flatMap(s => [round(26, 0.84, s * 0.35, s * 2.9), ...Array.from({ length: 7 }, (_, i) => {
        const a = s * (0.55 + i * 0.35);
        const [x, y] = [Math.sin(a) * 0.84, -Math.cos(a) * 0.84];
        return [[x, y], [x * 1.22 - s * 0.05, y * 1.2 - 0.12]];
    })]), star(5, 0.4, 0.16)],
    // compass
    [star(4, 0.95, 0.2), round(36, 0.62), round(14, 0.13)],
];
const sign = (d, kind, cx, cy, radius, gap, light, place) => {
    for (const stroke of SIGNS[kind % SIGNS.length]) d.path(stroke.map(([x, y]) => place(cx + x * radius, cy + y * radius)), gap, light);
};
export const signOf = seed => Math.abs(seed >> 3) % SIGNS.length;

/** The scales that hold the row, a body to look around. */
export function scales({ x, y, size }, gap) {
    const d = dots(9);
    const [r, foot] = [size / 2, y - 2];
    const deep = -r * 0.9;
    const ring = (cx, cy, radius, light, squash = 1) => {
        const n = Math.max(10, Math.round(TAU * radius / gap));
        for (let i = 0; i < n; i++) { const a = i * TAU / n; d.put(cx + Math.sin(a) * radius, cy, deep + Math.cos(a) * radius * squash, light); }
    };
    for (const [h, radius] of [[0, 0.44], [0.05, 0.44], [0.09, 0.32], [0.13, 0.14]]) ring(x, foot - h * size, radius * r, 0.95);
    // the column is a turned one
    for (let a = 0; a < TAU; a += TAU / 7) d.path([[0.05, 0.13], [0.035, 0.4], [0.06, 0.5], [0.03, 0.6], [0.03, 0.86]].map(([radius, h]) => [x + Math.sin(a) * radius * size, foot - h * size, deep + Math.cos(a) * radius * size]), gap, 0.75);
    ring(x, foot - 0.93 * size, 0.05 * size, 1);
    d.path([[-0.43, 0.83], [-0.2, 0.89], [0, 0.86], [0.2, 0.89], [0.43, 0.83]].map(([a, h]) => [x + a * size, foot - h * size, deep]), gap * 0.7, 1);
    for (const s of [-1, 1]) {
        const cx = x + s * 0.43 * size;
        for (let i = 0; i < 4; i++) { const a = (i + 0.5) * TAU / 4; d.line([cx, foot - 0.83 * size, deep], [cx + Math.sin(a) * 0.15 * size, foot - 0.42 * size, deep + Math.cos(a) * 0.15 * size], gap, 0.5); }
        for (const [radius, h] of [[0.16, 0.42], [0.14, 0.395], [0.1, 0.375], [0.05, 0.365]]) ring(cx, foot - h * size, radius * size, 0.9);
    }
    return d.done();
}

/* ---------- a book on its board: the middle of its foot is the origin ---------- */
const BANDS = [[0.1, 0.17, 0.76, 0.83], [0.06, 0.08, 0.2, 0.22, 0.8, 0.82], [0.12, 0.8], [0.05, 0.19, 0.21, 0.78, 0.8, 0.94], [0.09, 0.11, 0.13, 0.84, 0.86, 0.88]];
const swell = (x, t) => t * 0.1 * (1 - (2 * x / t) ** 2);

// spine at x from -t/2 to t/2, y from -h to 0; the same dots on the board and in the air
function spine(d, t, h, seed, gap) {
    const w = t / 2;
    const across = (y, light, out = 0) => {
        const n = Math.max(3, Math.round(t / gap));
        for (let i = 0; i <= n; i++) { const x = -w + t * i / n; d.put(x, y, swell(x, t) + out, light); }
    };
    for (const x of [-w, w]) d.line([x, -h, 0], [x, 0, 0], gap, 0.8);
    across(-h, 1);
    across(-h + 2.5, 0.7);
    across(0, 0.85);
    for (const at of BANDS[Math.abs(seed) % BANDS.length]) across(-h * (1 - at), 0.95, 2);
    // the cloth
    for (let i = 0; i < t * h / 70; i++) { const x = (d.r() - 0.5) * t; d.put(x, -h * d.r(), swell(x, t), 0.16); }
    // a small sign in its foot, a dotted weave on the thick ones
    const size = Math.min(t * 0.27, h * 0.055);
    if (size > 5.5) sign(d, signOf(seed), 0, -h * 0.11 + (Math.abs(seed) % BANDS.length === 2 ? h * 0.02 : 0), size, 2, 0.95, (x, y) => [x, y, swell(x, t) + 1]);
}
function block(d, t, h, deep, gap) {
    const w = t / 2;
    for (const y of [-h, 0]) {
        for (const x of [-w, w]) d.line([x, y, 0], [x, y, -deep], gap * 1.2, 0.75, 0.3);
        // the pages between the covers
        const inset = y ? y + 4 : y - 3;
        for (let x = -w + 3; x < w - 2; x += 3.2) d.line([x, inset, -3], [x, inset, -deep + 5], gap * 1.7, 0.42, 0.12);
    }
    for (const x of [-w, w]) d.line([x, -h, -deep], [x, 0, -deep], gap * 2, 0.3);
}
export function volume({ t, h, seed }, deep, gap) {
    const d = dots(seed);
    spine(d, t, h, seed, gap);
    block(d, t, h, deep, gap);
    return d.done();
}

/* ---------- the book in the hand: the middle of its spine is the origin, its covers go back ---------- */
/** Dots of every part of a book with pages of this size; the front cover and the leaves turn about their left edge. */
export function flying({ t, wide, high, seed }, gap) {
    const h = high;
    const part = make => { const d = dots(seed); make(d); return d.done(); };
    const board = (d, sheet = 0) => {
        const [l, r, top, foot] = [0, wide, -h / 2, h / 2];
        const frame = (i, light, step = gap) => d.path([[l + i, top + i, sheet], [r - i, top + i, sheet], [r - i, foot - i, sheet], [l + i, foot - i, sheet], [l + i, top + i, sheet]], step, light);
        frame(0, 1);
        return frame;
    };
    return {
        ruecken: part(d => {
            const own = dots(seed);
            spine(own, t, h, seed, gap);
            for (let i = 0; i < own.list.length; i += 4) d.list.push(own.list[i], own.list[i + 1] + h / 2, own.list[i + 2], own.list[i + 3]);
        }),
        deckel: part(d => {
            const frame = board(d);
            frame(wide * 0.055, 0.85);
            frame(wide * 0.055 + 7, 0.4, gap * 1.6);
            d.line([wide * 0.03, -h / 2, 0], [wide * 0.03, h / 2, 0], gap * 1.5, 0.5);
            // flourishes in the corners
            const inset = wide * 0.055 + 7;
            for (const sx of [-1, 1]) for (const sy of [-1, 1]) {
                const [cx, cy] = [wide / 2 + sx * (wide / 2 - inset), sy * (h / 2 - inset)];
                for (const radius of [0.16, 0.12, 0.05]) d.path(round(22, wide * radius, 0, TAU / 4).map(([x, y]) => [cx - sx * Math.abs(x), cy - sy * Math.abs(y), 0]), gap, radius === 0.05 ? 1 : 0.65);
            }
            sign(d, signOf(seed), wide / 2, h * 0.12, Math.min(wide, h) * 0.2, gap * 0.85, 1, (x, y) => [x, y, 0]);
            // the cloth
            for (let i = 0; i < 1500; i++) d.put(d.r() * wide, (d.r() - 0.5) * h, 0, 0.12);
        }),
        rueckseite: part(d => { board(d); for (let i = 0; i < 500; i++) d.put(d.r() * wide, (d.r() - 0.5) * h, 0, 0.1); }),
        blatt: part(d => {
            const [r, top, foot] = [wide - 9, -h / 2 + 9, h / 2 - 9];
            d.path([[0, top, 0], [r, top, 0], [r, foot, 0], [0, foot, 0]], gap, 0.7);
            // lines one cannot read yet
            for (let y = top + h * 0.1; y < foot - h * 0.07; y += h * 0.036) d.line([wide * 0.1, y, 0], [wide * (0.62 + 0.28 * d.r()), y, 0], gap * 1.5, 0.26);
        }),
        schnitt: part(d => {
            const w = t / 2 - 3;
            for (let x = -w; x <= w; x += 2.6) {
                d.line([x, -h / 2 + 9, -wide + 9], [x, h / 2 - 9, -wide + 9], gap * 1.6, 0.34);
                for (const y of [-h / 2 + 9, h / 2 - 9]) d.line([x, y, -4], [x, y, -wide + 9], gap * 1.8, 0.34);
            }
        }),
    };
}

/* ---------- the open book at rest: the middle of its fold is the origin ---------- */
export const SHEETS = 9;
// from one sheet to the next, so that a rim of cover stays free
export const sheetGap = margin => (margin - 5) / SHEETS;
/** Cover, the edges of the pages on both sides, sheet by sheet, and the dust around it. */
export function opened({ page, high, pages, margin }, gap) {
    const h = high / 2;
    const out = margin;
    const part = make => { const d = dots(11); make(d); return d.done(); };
    const [l, r] = [pages === 2 ? -page : -page / 2, pages === 2 ? page : page / 2];
    const cover = part(d => {
        for (const [i, light, step] of [[out, 1, 1], [out - 3, 0.45, 1.6]]) {
            d.path([[l - i, -h - i, 0], [r + i, -h - i, 0], [r + i, h + i, 0], [l - i, h + i, 0], [l - i, -h - i, 0]], gap * step, light);
        }
        // the spine shows at head and foot
        if (pages === 2) for (const s of [-1, 1]) for (const x of [-9, 9]) d.line([x, s * h, 0], [x, s * (h + out), 0], gap * 0.8, 0.8);
        // corners of leather
        for (const x of [l - out, r + out]) for (const y of [-h - out, h + out]) {
            const [sx, sy] = [Math.sign(x || l), Math.sign(y)];
            for (let i = 16; i <= 40; i += 4) d.line([x - sx * i, y, 0], [x, y - sy * i, 0], gap, i < 40 ? 0.3 : 0.8);
        }
    });
    // the edges of the sheets run down the side and along the foot to the fold
    const sheets = side => part(d => {
        const [edge, fold] = [side < 0 ? l : r, pages === 2 ? 0 : l];
        const count = Math.round((2 * h + Math.abs(edge - fold)) / gap);
        for (let i = 0; i < SHEETS; i++) {
            const by = 1.5 + i * sheetGap(out);
            const [x, foot] = [edge + side * by, h + by];
            const [down, along] = [foot + h, Math.abs(x - fold)];
            // each sheet has the same number of dots, so a part of the list is a part of the book
            for (let k = 0; k <= count; k++) {
                const way = k / count * (down + along);
                if (way <= down) d.put(x, -h + way, 0, 0.62 - i * 0.045);
                else d.put(x - side * (way - down), foot, 0, 0.62 - i * 0.045);
            }
        }
    });
    const dust = part(d => {
        const reach = 120;
        for (let i = 0; i < 2600; i++) {
            const [x, y] = [l - reach + d.r() * (r - l + 2 * reach), -h - reach + d.r() * (2 * h + 2 * reach)];
            const [dx, dy] = [Math.max(l - out - x, x - r - out, 0), Math.max(-h - out - y, y - h - out, 0)];
            const far = Math.hypot(dx, dy);
            if (far < 3) continue;
            // its shadow falls down and to the right
            const shade = Math.max(0, Math.min(1, (x - r + 26) / 40, 1)) * clamp((y + h - 20) / 40, 0, 1) + clamp((y - h) / 20, 0, 1) * clamp((x - l + 10) / 60, 0, 1);
            const under = shade > 0 && far < 34 ? 0.12 + far / 40 : 1;
            d.put(x, y, -14, 0.3 * Math.max(0, 1 - far / reach) ** 1.6 * under);
        }
    });
    return { einband: cover, links: sheets(-1), rechts: sheets(1), staub: dust };
}
