// The things of the evidence room in the shape of their own pictures: small masks of light the server works out, set in dots.
// The dots stand in an order in which any first part of them is a rougher picture of the whole.

const SOLID = 0.4;
// ImageShape.cs counts with the same number
export const STEPS = 15;
const DEPTH = 0.055;

/** The answer of the server: id -> { w, h, top, light }; a light of 0 is nothing, 1 is dark, top is bright. */
export function unpack(buffer) {
    const long = new DataView(buffer).getUint32(0, true);
    const list = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, 4, long)));
    const shapes = new Map();
    let at = 4 + long;
    for (const [id, w, h] of list) {
        shapes.set(id, { w, h, top: STEPS, light: new Uint8Array(buffer, at, w * h) });
        at += w * h;
    }
    return shapes;
}

/** The shape of a picture the page has loaded, finer than the one of the server; null for a plain rectangle. */
export function trace(image, longest = 150) {
    const read = (width, height, ...from) => {
        const canvas = document.createElement('canvas');
        [canvas.width, canvas.height] = [width, height];
        const g = canvas.getContext('2d', { willReadFrequently: true });
        g.imageSmoothingQuality = 'high';
        g.drawImage(image, ...from, 0, 0, width, height);
        return g.getImageData(0, 0, width, height).data;
    };
    const [wide, high] = [image.naturalWidth, image.naturalHeight];
    const zoom = Math.min(1, 256 / Math.max(wide, high, 1));
    const [cw, ch] = [Math.max(1, Math.round(wide * zoom)), Math.max(1, Math.round(high * zoom))];
    const whole = read(cw, ch, 0, 0, wide, high);
    let [l, r, t, b, count] = [cw, -1, ch, -1, 0];
    for (let i = 0; i < cw * ch; i++) if (whole[i * 4 + 3] > SOLID * 255) {
        const [x, y] = [i % cw, Math.floor(i / cw)];
        [l, r, t, b] = [Math.min(l, x), Math.max(r, x), Math.min(t, y), Math.max(b, y)];
        count++;
    }
    // a photo without a cut-out has no shape of its own
    if (count < 24 || count > cw * ch * 0.93) return null;
    const [bw, bh] = [r - l + 1, b - t + 1];
    const share = longest / Math.max(bw, bh);
    const [w, h] = [Math.max(1, Math.round(bw * share)), Math.max(1, Math.round(bh * share))];
    const data = read(w, h, l / zoom, t / zoom, bw / zoom, bh / zoom);
    const seen = [];
    const tone = new Float32Array(w * h).fill(-1);
    for (let i = 0; i < w * h; i++) if (data[i * 4 + 3] > SOLID * 255) {
        tone[i] = (data[i * 4] * 0.3 + data[i * 4 + 1] * 0.59 + data[i * 4 + 2] * 0.11) / 255;
        seen.push(tone[i]);
    }
    if (!seen.length) return null;
    seen.sort((x, y) => x - y);
    // the darkest and the brightest of the picture become dark and bright
    const [low, high2] = [seen[Math.floor(seen.length * 0.03)], seen[Math.floor((seen.length - 1) * 0.97)]];
    const span = Math.max(high2 - low, 0.3);
    const light = new Uint8Array(w * h);
    tone.forEach((v, i) => { if (v >= 0) light[i] = 1 + Math.round(Math.max(0, Math.min(1, (v - (low + high2) / 2) / span + 0.5)) * 254); });
    return { w, h, top: 255, light };
}

// a tile of numbers from 0 to 1, each set where the ones before it left the most room: any first part of them
// lies loosely over the whole, without stripes
const TILE = 32;
let tile = null;
function spread(x, y) {
    if (!tile) {
        const size = TILE * TILE;
        const near = (a, b) => { const d = Math.abs(a - b); return Math.min(d, TILE - d); };
        const push = Float32Array.from({ length: size }, (_, i) => Math.exp(-(near(i % TILE, 0) ** 2 + near(Math.floor(i / TILE), 0) ** 2) / 4.5));
        const load = new Float32Array(size);
        tile = new Float32Array(size).fill(-1);
        for (let rank = 0; rank < size; rank++) {
            let at = -1;
            for (let i = 0; i < size; i++) if (tile[i] < 0 && (at < 0 || load[i] < load[at])) at = i;
            tile[at] = (rank + 0.5) / size;
            for (let i = 0; i < size; i++) load[i] += push[((i % TILE - at % TILE + TILE) % TILE) + ((Math.floor(i / TILE) - Math.floor(at / TILE) + TILE) % TILE) * TILE];
        }
    }
    return tile[x % TILE + y % TILE * TILE];
}

// every place of a shape with its light, its part of the rim and its turn in the order
function places({ w, h, top, light }) {
    const at = (x, y) => x >= 0 && y >= 0 && x < w && y < h ? light[y * w + x] : 0;
    const list = [];
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
        const mine = light[y * w + x];
        if (!mine) continue;
        let [sum, near] = [0, 0];
        for (const [dx, dy] of [[2, 0], [-2, 0], [0, 2], [0, -2], [1, 1], [1, -1], [-1, 1], [-1, -1]]) {
            const other = at(x + dx, y + dy);
            if (other) { sum += other; near++; }
        }
        const v = (mine - 1) / (top - 1);
        // what differs from its neighbours stands out
        const edge = near ? v - (sum / near - 1) / (top - 1) : 0;
        const rim = !at(x - 1, y) || !at(x + 1, y) || !at(x, y - 1) || !at(x, y + 1);
        const bright = Math.max(0.1, Math.min(1, 0.12 + 0.88 * v + edge * 0.9));
        const shown = rim ? Math.max(0.55, bright) : bright;
        list.push({ x, y, v, rim, light: shown, turn: spread(x, y) / (rim ? 1 : 0.2 + 0.8 * shown) });
    }
    return list;
}

const pack = dots => {
    const out = new Int16Array(dots.length * 4);
    dots.forEach((dot, i) => { for (let k = 0; k < 4; k++) out[i * 4 + k] = Math.max(-1, Math.min(1, dot[k])) * 32767; });
    return out;
};
const setter = ({ w, h }) => {
    const scale = 1 / Math.max(w, h);
    return ({ x, y }) => [(x + 0.5 - w / 2) * scale, (h / 2 - y - 0.5) * scale];
};

/** How many dots a shape has on the shelf, and which part of its square it covers. */
export function extent({ w, h, light }) {
    let solid = 0;
    for (const v of light) if (v) solid++;
    return { solid, cover: solid / Math.max(w, h) ** 2 };
}

/** The side a thing shows on its shelf: x, y, z, light. */
export function face(shape) {
    const set = setter(shape);
    return pack(places(shape).sort((a, b) => a.turn - b.turn).map(p => [...set(p), 0, p.light]));
}

/** The thing for the hand: front and back, thick in the middle and round at the rim. */
export function solid(shape) {
    const { w, h, light } = shape;
    const set = setter(shape);
    // how far every place lies from the rim, in two sweeps
    const far = new Float32Array(w * h);
    const at = (x, y) => x < 0 || y < 0 || x >= w || y >= h ? 0 : far[y * w + x];
    const sweep = (x, y, s) => {
        const i = y * w + x;
        far[i] = light[i] ? Math.min(far[i] || Infinity, at(x - s, y) + 1, at(x, y - s) + 1, at(x - s, y - s) + 1.41, at(x + s, y - s) + 1.41) : 0;
    };
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) sweep(x, y, 1);
    for (let y = h - 1; y >= 0; y--) for (let x = w - 1; x >= 0; x--) sweep(x, y, -1);
    const round = Math.max(w, h) * 0.09;
    const list = places(shape).sort((a, b) => a.turn - b.turn).map(p => {
        const t = Math.min(1, (far[p.y * w + p.x] - 0.5) / round);
        return [p, DEPTH * Math.sqrt(1 - (1 - t) ** 2) + 0.012 * p.v * t];
    });
    return { front: pack(list.map(([p, z]) => [...set(p), z, p.light])), back: pack(list.map(([p, z]) => [...set(p), -z, p.light])) };
}
