// The evidence room itself: where the cabinets stand and the dots of floor, walls, dome, cabinet and door.
// One metre is one unit, up is y, the viewer comes from +z.
import { seeded } from './kammer-dinge.js';

const TAU = Math.PI * 2;
// places of a full cabinet; EvidenceVault.cs counts with the same number
export const PLACES = 20;
// few things get large compartments: columns, rows
const GRIDS = [[2, 3], [3, 4], [4, 5]];
export const gridFor = count => Math.max(0, GRIDS.findIndex(([columns, rows]) => count <= columns * rows)) || (count > 6 ? 2 : 0);
export const [WIDE, HIGH, DEEP] = [1.7, 2.96, 0.55];
const [PITCH, STOREY, STEP] = [1.92, 3.3, 1.15];
const [SOLE, LINTEL] = [0.14, 2.54];
export const BOARD = { low: 2.58, high: 2.94, wide: 1.62 };

/** The compartment of a thing: middle, width and height; rows from the top, each from the left. */
export function cell(index, grid) {
    const [columns, rows] = GRIDS[grid];
    const [w, h] = [(WIDE - 0.1) / columns, (LINTEL - SOLE) / rows];
    return [(index % columns - (columns - 1) / 2) * w, LINTEL - (Math.floor(index / columns) + 0.5) * h, w, h];
}
/** Where it stands in there, and how large it is. */
export function place(index, grid) {
    const [x, y, w, h] = cell(index, grid);
    // room for its name below
    const size = Math.min(w * 0.82, h * 0.7);
    return [x, y - h / 2 + h * 0.21 + size / 2, -0.26, size];
}

/** Walls of a drawing: dots with their light. */
function dots() {
    const list = [];
    const r = seeded(5);
    return {
        list,
        // evenly set, a touch uneven
        line([ax, ay, az], [bx, by, bz], gap, light, end = light) {
            const count = Math.max(1, Math.round(Math.hypot(bx - ax, by - ay, bz - az) / gap));
            for (let i = 0; i <= count; i++) {
                const t = i / count;
                list.push(ax + (bx - ax) * t, ay + (by - ay) * t, az + (bz - az) * t, (light + (end - light) * t) * (0.82 + 0.36 * r()));
            }
        },
        arc(radius, y, from, to, gap, light) {
            const count = Math.max(1, Math.round(Math.abs(to - from) * radius / gap));
            for (let i = 0; i <= count; i++) {
                const a = from + (to - from) * i / count;
                list.push(Math.sin(a) * radius, y, -Math.cos(a) * radius, (typeof light === 'function' ? light(a) : light) * (0.82 + 0.36 * r()));
            }
        },
    };
}

/** The dots of a cabinet without its doors. */
export function cabinet(grid) {
    const [columns, rows] = GRIDS[grid];
    const d = dots();
    const [x, z] = [WIDE / 2, -DEEP];
    for (const side of [-x, x]) {
        d.line([side, 0, 0], [side, HIGH, 0], 0.028, 0.95);
        d.line([side, 0, z], [side, HIGH, z], 0.06, 0.3);
        for (const y of [0, HIGH]) d.line([side, y, 0], [side, y, z], 0.05, 0.6, 0.3);
    }
    for (const y of [0, SOLE - 0.02, LINTEL, HIGH]) d.line([-x, y, 0], [x, y, 0], 0.028, 0.95);
    for (const y of [0, HIGH]) d.line([-x, y, z], [x, y, z], 0.06, 0.3);
    for (let row = 1; row < rows; row++) {
        const y = LINTEL - row * (LINTEL - SOLE) / rows;
        d.line([-x + 0.04, y, -0.02], [x - 0.04, y, -0.02], 0.034, 0.6);
        d.line([-x + 0.04, y, z], [x - 0.04, y, z], 0.07, 0.2);
    }
    for (let column = 1; column < columns; column++) {
        const at = (column - columns / 2) * (WIDE - 0.1) / columns;
        d.line([at, SOLE, z + 0.01], [at, LINTEL, z + 0.01], 0.075, 0.2);
        d.line([at, SOLE, -0.03], [at, LINTEL, -0.03], 0.085, 0.24);
    }
    return new Float32Array(d.list);
}

export const DOOR = { wide: WIDE / 2 - 0.02, low: SOLE, high: LINTEL - 0.02 };
/** One leaf, its hinge at the left edge: a frame with a wire mesh. */
export function door() {
    const d = dots();
    const { wide, low, high } = DOOR;
    for (const y of [low, high]) d.line([0, y, 0], [wide, y, 0], 0.032, 0.8);
    for (const x of [0, wide]) d.line([x, low, 0], [x, high, 0], 0.032, 0.8);
    const gap = 0.12;
    // two families of slanted wires
    for (let s = -high; s < wide + high; s += gap) for (const way of [1, -1]) {
        const at = y => way > 0 ? s + y - low : wide - (s + y - low);
        const [from, to] = [Math.max(low, low - s), Math.min(high, low + wide - s)];
        if (to - from > 0.05) d.line([at(from), from, 0], [at(to), to, 0], 0.055, 0.2);
    }
    d.line([wide - 0.07, 1.22, 0.02], [wide - 0.07, 1.48, 0.02], 0.02, 1);
    return new Float32Array(d.list);
}

/** The light ring under a thing taken out. */
export function plinth() {
    const d = dots();
    for (const [radius, light] of [[0.5, 1], [0.47, 0.5], [0.36, 0.3], [0.24, 0.18]]) d.arc(radius, 0, 0, TAU, 0.022, light);
    for (let i = 0; i < 48; i++) {
        const a = i * TAU / 48;
        const out = i % 4 ? 0.54 : 0.58;
        d.line([Math.cos(a) * 0.52, 0, Math.sin(a) * 0.52], [Math.cos(a) * out, 0, Math.sin(a) * out], 0.02, 0.7);
    }
    return new Float32Array(d.list);
}

const spot = (a, radius, y) => ({ x: Math.sin(a) * radius, y, z: -Math.cos(a) * radius, turn: -a });

// shelves in their order onto the storeys, none torn apart; null when they do not fit
function pack(shelves, shares) {
    const all = shelves.reduce((a, b) => a + b, 0);
    for (let cap = Math.ceil(all / shares.length); cap <= Math.max(...shares); cap++) {
        const used = shares.map(() => 0);
        let k = 0;
        for (const bays of shelves) {
            while (k < shares.length && used[k] + bays > Math.min(cap, shares[k])) k++;
            if (k === shares.length) break;
            used[k] += bays;
        }
        if (k < shares.length) return used;
    }
    return null;
}

/** A round vault: storeys of cabinets, every one further back, under a dome. Takes the bays of each shelf. */
export function rotunda(shelves, storeys) {
    const reach = 1.42;
    // the upper storeys are wider and take more
    const share = (radius, k) => Math.max(1, Math.floor(reach * 2 * (radius + k * STEP) / PITCH));
    let [radius, per] = [4.4, null];
    while (!(per = pack(shelves, Array.from({ length: storeys }, (_, k) => share(radius, k))))) radius += 0.1;
    const bays = [];
    per.forEach((mine, k) => {
        const far = radius + k * STEP;
        const step = Math.min(PITCH / far * 1.04, reach * 2 / Math.max(1, mine - 1));
        for (let i = 0; i < mine; i++) bays.push(spot((i - (mine - 1) / 2) * step, far, k * STOREY));
    });
    const d = dots();
    const [side, top] = [2.75, storeys * STOREY];
    const outer = radius + (storeys - 1) * STEP;
    // the ring dies away beside the viewer
    const fade = a => Math.max(0, 1 - Math.max(0, Math.abs(a) - 1.2) / 1.1) * (1 - Math.abs(a) * 0.15);
    // the floor
    for (let r = 0.6; r < radius; r += 0.62) d.arc(r, 0, 0, TAU, 0.11, a => 0.34 * (0.45 + 0.55 * r / radius) * (0.6 + 0.4 * Math.cos(a)));
    for (let i = 0; i < 36; i++) {
        const a = i * TAU / 36;
        d.line([Math.sin(a) * 1.84, 0, -Math.cos(a) * 1.84], [Math.sin(a) * radius, 0, -Math.cos(a) * radius], 0.13, 0.1, 0.42);
    }
    for (const r of [1.18, 1.24, 1.84, 1.9]) d.arc(r, 0.002, 0, TAU, 0.05, 0.7);
    for (let i = 0; i < 8; i++) {
        const [a, b] = [i * TAU / 8, (i + 0.5) * TAU / 8];
        d.line([Math.sin(a) * 1.16, 0, -Math.cos(a) * 1.16], [Math.sin(b) * 0.5, 0, -Math.cos(b) * 0.5], 0.05, 0.8);
        d.line([Math.sin(b) * 0.5, 0, -Math.cos(b) * 0.5], [Math.sin(a + TAU / 8) * 1.16, 0, -Math.cos(a + TAU / 8) * 1.16], 0.05, 0.8);
    }
    // storeys: the edge of each walk, its depth and the wall behind
    for (let k = 0; k < storeys; k++) {
        const [far, y] = [radius + k * STEP, k * STOREY];
        if (k) {
            for (const [r, light] of [[far - STEP + 0.02, 0.85], [far - STEP * 0.5, 0.3], [far, 0.35]]) d.arc(r, y, -side, side, 0.05, a => light * fade(a));
            for (let a = -side; a <= side; a += 0.09) d.line([Math.sin(a) * (far - STEP), y, -Math.cos(a) * (far - STEP)], [Math.sin(a) * far, y, -Math.cos(a) * far], 0.12, 0.3 * fade(a));
            d.arc(far - STEP + 0.02, y - 0.12, -side, side, 0.06, a => 0.5 * fade(a));
        }
        for (const h of [0.02, 1.1, 2.2, HIGH + 0.12]) d.arc(far + DEEP * 0.5, y + h, -side, side, 0.09, a => 0.34 * fade(a));
    }
    // pillars between the cabinets
    for (let a = -side; a <= side + 0.01; a += PITCH / radius) for (const s of [-0.012, 0.012]) {
        const r = outer + DEEP;
        d.line([Math.sin(a + s) * r, 0, -Math.cos(a + s) * r], [Math.sin(a + s) * r, top + 0.15, -Math.cos(a + s) * r], 0.1, 0.22 * fade(a));
    }
    // the dome with its eye
    const rise = 3.4;
    const vault = t => [(outer + DEEP) * Math.cos(t * 1.32), top + 0.2 + Math.sin(t * 1.32) * rise];
    for (let i = 0; i < 40; i++) {
        const a = -side + i * side * 2 / 39;
        for (let t = 0; t < 1; t += 0.05) {
            const [[r0, y0], [r1, y1]] = [vault(t), vault(t + 0.05)];
            d.line([Math.sin(a) * r0, y0, -Math.cos(a) * r0], [Math.sin(a) * r1, y1, -Math.cos(a) * r1], 0.12, (0.2 + t * 0.35) * fade(a));
        }
    }
    for (const t of [0, 0.02, 0.2, 0.4, 0.6, 0.8, 1]) d.arc(vault(t)[0], vault(t)[1], -side, side, 0.09, a => (t === 1 ? 1 : 0.28 + 0.25 * t) * fade(a));
    return { bays, room: new Float32Array(d.list), storeys, look: [0, top * 0.5 + 0.1, -radius * 0.55], rise: top * 0.52 + 0.55, back: radius * 0.4, tall: top };
}
