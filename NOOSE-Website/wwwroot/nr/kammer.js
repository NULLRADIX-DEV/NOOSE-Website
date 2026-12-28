// The evidence room one walks through: cabinets, doors and things made of dots, drawn by the graphics card.
// The page hands over shelves and what is chosen in attributes; a click in the picture presses the link of the page,
// so the picture can do nothing the list of names beside it cannot.
import { thing } from './kammer-dinge.js';
import { unpack, trace, face, solid, extent } from './kammer-formen.js';
import { rotunda, cabinet, door, plinth, place, cell, gridFor, BOARD, PLACES, WIDE, HIGH, DEEP } from './kammer-raum.js';

const TAU = Math.PI * 2;
const VOID = [12 / 255, 12 / 255, 13 / 255];
const FOV = 0.92;
const OPEN = 1.95;
// names under the things need this many pixels, amounts beside them some more
const [NAME, AMOUNT] = [70, 100];
// dots of a thing by its size on the screen
const FINE = [[26, 110], [48, 260], [90, 620], [170, 1100], [Infinity, 1e6]];
// a thing in its own shape: pixels from dot to dot in the hand, and how it stands on the shelf
const [CLOSE, LEAN] = [2.7, -0.26];

const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
// a small one needs its dots closer to be told from others
const spacing = pixels => 1.05 + 0.35 * clamp((pixels - 20) / 50, 0, 1);
const soft = t => t < 0.5 ? 4 * t * t * t : 1 - (-2 * t + 2) ** 3 / 2;

/* ---------- sums with matrices, column by column ---------- */
const product = (a, b) => {
    const out = new Float32Array(16);
    for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) out[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k];
    return out;
};
const lens = (fov, aspect, near, far) => {
    const f = 1 / Math.tan(fov / 2);
    return new Float32Array([f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (far + near) / (near - far), -1, 0, 0, 2 * far * near / (near - far), 0]);
};
const minus = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const unit = a => { const l = Math.hypot(...a) || 1; return a.map(v => v / l); };
const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
const facing = (eye, look) => {
    const z = unit(minus(eye, look));
    const x = unit(cross([0, 1, 0], z));
    const y = cross(z, x);
    return new Float32Array([x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot(x, eye), -dot(y, eye), -dot(z, eye), 1]);
};
// turned about the upright axis, then scaled
const stood = (x, y, z, turn = 0, sx = 1, sy = sx, sz = sx) => {
    const [c, s] = [Math.cos(turn), Math.sin(turn)];
    return new Float32Array([c * sx, 0, -s * sx, 0, 0, sy, 0, 0, s * sz, 0, c * sz, 0, x, y, z, 1]);
};

/* ---------- the two programs ---------- */
const DOTS = [`
attribute vec4 a;
uniform mat4 view, model;
uniform vec4 look; // size, light, smallest, largest
uniform vec4 torch; // place, strength, side ratio
uniform vec2 mist;
varying float light, size;
void main() {
    vec4 p = view * model * vec4(a.xyz, 1.0);
    gl_Position = p;
    float s = look.x / p.w;
    size = clamp(s, look.z, look.w);
    vec2 d = (p.xy / p.w - torch.xy) * vec2(torch.w, 1.0);
    float near = exp(-dot(d, d) * 9.0) * torch.z;
    light = a.w * look.y * mix(1.0, 0.45, smoothstep(mist.x, mist.y, p.w)) * (1.0 + near) * min(1.0, 0.35 + 0.65 * s / look.z);
    gl_PointSize = size + 1.0;
}`, `
precision mediump float;
varying float light, size;
void main() {
    float r = length(gl_PointCoord - 0.5) * (size + 1.0);
    float a = clamp(light, 0.0, 1.0) * clamp(size * 0.5 + 0.5 - r, 0.0, 1.0);
    gl_FragColor = vec4(vec3(0.98, 0.98, 0.984) * a, a);
}`];
const FACES = [`
attribute vec4 a; // place across and up, place in the picture
uniform mat4 view, model;
varying vec2 at;
void main() { gl_Position = view * model * vec4(a.xy, 0.0, 1.0); at = a.zw; }`, `
precision mediump float;
uniform sampler2D words;
uniform vec4 tone; // colour, or light of the words in the last place
uniform float written;
varying vec2 at;
void main() {
    if (written > 0.5) { float a = texture2D(words, at).a * tone.a; gl_FragColor = vec4(vec3(0.98, 0.98, 0.984) * a, a); }
    else gl_FragColor = vec4(tone.rgb * tone.a, tone.a);
}`];

function build(gl, [vertex, fragment], names) {
    const program = gl.createProgram();
    for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
        const shader = gl.createShader(type);
        gl.shaderSource(shader, source);
        gl.compileShader(shader);
        gl.attachShader(program, shader);
    }
    gl.bindAttribLocation(program, 0, 'a');
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error('no program');
    return { program, ...Object.fromEntries(names.map(name => [name, gl.getUniformLocation(program, name)])) };
}

/* ---------- the names on the cabinets ---------- */
const ATLAS = 2048;
const [ACROSS, DOWN] = [4, 20];
const FIELD = [Math.floor(ATLAS / ACROSS), Math.floor(ATLAS / DOWN)];
const LETTERS = '"Roboto Flex", system-ui, sans-serif';
function written(boards) {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = ATLAS;
    const g = canvas.getContext('2d');
    g.fillStyle = '#fff';
    g.textBaseline = 'alphabetic';
    boards.slice(0, ACROSS * DOWN).forEach(([name, count], i) => {
        const [x, y] = [(i % ACROSS) * FIELD[0] + 8, Math.floor(i / ACROSS) * FIELD[1] + 72];
        g.font = `420 58px ${LETTERS}`;
        const last = g.measureText(count).width;
        g.globalAlpha = 0.72;
        g.fillText(count, x + FIELD[0] - 16 - last, y);
        const room = FIELD[0] - 40 - last;
        let text = name;
        let size = 68;
        const set = () => { g.font = `680 ${size}px ${LETTERS}`; return g.measureText(text).width; };
        while (set() > room && size > 44) size -= 3;
        while (set() > room && text.length > 3) text = `${text.replace(/…$/, '').slice(0, -1).trimEnd()}…`;
        g.globalAlpha = 1;
        g.fillText(text, x, y);
    });
    return canvas;
}

/** The room of the page; the page names its state in attributes, the picture presses the page's links. */
export function chamber({ stage, labels, main, calm, phone }) {
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const still = () => calm() || reduced.matches;

    let [canvas, gl, ink, sheet] = [null, null, null, null];
    let [stock, buffer, plates, words] = [null, null, null, null];
    // the shapes of the server, where their dots lie, which are still to be set, and the bodies of the thing in the hand
    let [shapes, sign, slots, dots, todo, bodies] = [null, '', new Map(), null, [], []];
    let carving = 0;
    let [source, told, room] = ['', '', null];
    // what is open, and what the pointer is on
    let [shelf, held, hits, seeking] = [null, null, null, false];
    let [near, byKey, level] = [null, null, ''];
    // camera: where it is, where it goes, how the hand turned it
    let eye = { at: [0, 2, 9], look: [0, 1.5, 0] };
    let flight = null;
    let [hand, wish] = [{ yaw: 0, pitch: 0, step: 0 }, { yaw: 0, pitch: 0, step: 0 }];
    let [along, slide] = [0, 0];
    let [sway, lean] = [[0, 0], [0, 0]];
    let [turned, glow] = [0, 0];
    let [pull, dragged] = [null, false];
    let [request, last, slow, thin, arrived] = [0, 0, 0, 1, false];
    const torch = { x: 0, y: 0, on: 0, goal: 0 };
    let [width, height, density] = [0, 0, 1];
    let view = null;

    /* ---------- the card ---------- */
    function begin() {
        canvas = document.createElement('canvas');
        canvas.id = 'kammer';
        stage.append(canvas);
        gl = canvas.getContext('webgl', { alpha: true, antialias: false, premultipliedAlpha: true, powerPreference: 'high-performance' });
        if (!gl) return false;
        on(canvas, 'webglcontextlost', event => { event.preventDefault(); cancelAnimationFrame(request); request = 0; stock = null; });
        on(canvas, 'webglcontextrestored', () => { load(); furnish(); lay(); reshape(); wake(); });
        try { load(); } catch { return false; }
        // a finger turns the room sideways and scrolls the page up and down
        stage.style.touchAction = 'pan-y';
        return true;
    }

    function load() {
        ink = build(gl, DOTS, ['view', 'model', 'look', 'torch', 'mist']);
        sheet = build(gl, FACES, ['view', 'model', 'words', 'tone', 'written']);
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
        gl.enable(gl.DEPTH_TEST);
        gl.depthFunc(gl.LEQUAL);
        gl.enableVertexAttribArray(0);
        [buffer, plates, words, dots, bodies] = [null, null, null, null, []];
    }

    // every drawing lies in one buffer, by first dot and count
    function furnish() {
        if (!room) return;
        const kinds = [...new Set(room.shelves.flatMap(s => s.things.map(t => t.kind)).concat(room.extra?.kind ?? []))];
        const parts = [['raum', room.plan.room], ...[0, 1, 2].map(grid => [`schrank ${grid}`, cabinet(grid)]), ['tuer', door()], ['sockel', plinth()], ...kinds.map(kind => [`ding ${kind}`, thing(kind)])];
        const all = new Float32Array(parts.reduce((sum, [, data]) => sum + data.length, 0));
        stock = new Map();
        let from = 0;
        for (const [name, data] of parts) {
            all.set(data, from);
            stock.set(name, [from / 4, data.length / 4]);
            from += data.length;
        }
        buffer ??= gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
        gl.bufferData(gl.ARRAY_BUFFER, all, gl.STATIC_DRAW);
        const quads = [[-0.5, -0.5, 0.5, 0.5, 0, 1, 1, 0]];
        room.bays.forEach((_, i) => {
            const [x, y] = [(i % ACROSS) * FIELD[0] / ATLAS, Math.floor(i / ACROSS) * FIELD[1] / ATLAS];
            quads.push([-0.5, -0.5, 0.5, 0.5, x, y + FIELD[1] / ATLAS, x + FIELD[0] / ATLAS, y]);
        });
        const faces = quads.flatMap(([l, b, r, t, u, v, s, w]) => [l, b, u, v, r, b, s, v, l, t, u, w, l, t, u, w, r, b, s, v, r, t, s, w]);
        plates ??= gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, plates);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(faces), gl.STATIC_DRAW);
        letter();
        document.fonts?.load(`680 40px ${LETTERS}`).then(() => { if (room && gl && !end.signal.aborted) { letter(); wake(); } }, () => { });
    }

    function letter() {
        const drawing = written(room.bays.map(bay => bay.board));
        words ??= gl.createTexture();
        gl.bindTexture(gl.TEXTURE_2D, words);
        gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, true);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, drawing);
        gl.generateMipmap(gl.TEXTURE_2D);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
        gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
        const sharp = gl.getExtension('EXT_texture_filter_anisotropic');
        if (sharp) gl.texParameterf(gl.TEXTURE_2D, sharp.TEXTURE_MAX_ANISOTROPY_EXT, Math.min(8, gl.getParameter(sharp.MAX_TEXTURE_MAX_ANISOTROPY_EXT)));
    }

    /* ---------- what the page says ---------- */
    function arrange(json) {
        const data = JSON.parse(json);
        const shelves = data.regale.map(({ k, n, z, f, mehr = 0, d }) => ({
            key: k, name: n, count: z, size: f, more: mehr, grid: gridFor(d.length),
            things: d.map(([id, name, kind, amount], i) => ({ id, name, kind, amount, nth: i % PLACES, bay: Math.floor(i / PLACES), light: 0.6, lift: 0, own: slots.get(id)?.set ? 1 : 0 })),
        }));
        const plan = plans(shelves.map(s => s.size));
        const bays = [];
        shelves.forEach(s => {
            s.first = bays.length;
            for (let k = 0; k < s.size; k++) {
                const at = plan.bays[bays.length];
                bays.push({
                    ...at, shelf: s, k, open: 0, light: 0.7, frame: stood(at.x, at.y, at.z, at.turn),
                    front: front(at.turn), side: side(at.turn),
                    board: [s.name, k ? `${k + 1}/${s.size}` : `${s.count}`],
                    things: s.things.filter(t => t.bay === k),
                });
            }
        });
        return { shelves, plan, bays, extra: null };
    }

    // as many storeys as show the cabinets largest in this window
    function plans(sizes) {
        const most = Math.max(1, Math.min(4, sizes.length));
        return Array.from({ length: most }, (_, k) => rotunda(sizes, k + 1)).map(plan => {
            const seen = overview(plan);
            const back = Math.max(...plan.bays.map(bay => Math.hypot(bay.x - seen.at[0], bay.y + 1.5 - seen.at[1], bay.z - seen.at[2])));
            return [back, Object.assign(plan, { seen })];
        }).sort((a, b) => a[0] - b[0])[0][1];
    }

    const front = turn => [Math.sin(turn), 0, Math.cos(turn)];
    const side = turn => [Math.cos(turn), 0, -Math.sin(turn)];
    const spot = (bay, [x, y, z]) => [bay.x + bay.side[0] * x + bay.front[0] * z, bay.y + y, bay.z + bay.side[2] * x + bay.front[2] * z];
    const find = id => {
        for (const s of room.shelves) {
            const t = s.things.find(other => other.id === id);
            if (t) return [s, t];
        }
        return null;
    };

    function read() {
        const box = main.querySelector('[data-kammer]');
        const json = box?.getAttribute('data-kammer') ?? '';
        if (!json) return leave();
        if (!canvas && !begin()) return fallBack(box);
        if (room) measure();
        else fit();
        // a stage without room has no picture yet
        if (!width) return true;
        if (json !== source) {
            source = json;
            told = '';
            put();
            ask(box.getAttribute('data-formen'));
        }
        const state = box.getAttribute('data-stand') ?? '{}';
        if (state !== told) {
            told = state;
            settle(JSON.parse(state), arrived ? 'flug' : 'ankunft');
        }
        focusAfter(box);
        return true;
    }

    function put() {
        const before = room;
        room = arrange(source);
        // doors stay as they were
        if (before) for (const bay of room.bays) {
            const old = before.bays.find(o => o.shelf.key === bay.shelf.key && o.k === bay.k);
            if (old) [bay.open, bay.light] = [old.open, old.light];
        }
        furnish();
    }

    // the page shows its list when there is no picture to be had
    function fallBack(box) {
        canvas?.remove();
        [canvas, gl] = [null, null];
        const to = box.getAttribute('data-ersatz');
        if (to && window.Blazor?.navigateTo) window.Blazor.navigateTo(to, { replaceHistoryEntry: true });
        return false;
    }

    function settle({ regal = null, ding = null, treffer = null, extra = null }, way) {
        const was = shelf;
        shelf = room.shelves.find(s => s.key === regal) ?? null;
        hits = treffer ? new Set(treffer) : null;
        const chosen = ding ? find(ding) : null;
        held = chosen ? { thing: chosen[1], bay: room.bays[chosen[0].first + chosen[1].bay], out: held?.thing.id === ding ? held.out : 0 } : null;
        // one that found no place any more comes from the last cabinet of its shelf
        if (ding && !held && shelf && extra) {
            const [id, name, kind, amount] = extra;
            held = { thing: { id, name, kind, amount, nth: PLACES - 1, light: 1, lift: 0, own: slots.get(id)?.set ? 1 : 0 }, bay: room.bays[shelf.first + shelf.size - 1], out: 0, loose: true };
            if (!stock.has(`ding ${kind}`)) { room.extra = held.thing; furnish(); }
        }
        if (held) along = slide = held.bay.k;
        else if (shelf?.key !== was?.key) along = slide = 0;
        seeking = !!treffer && !shelf;
        near = null;
        hint();
        stage.style.cursor = '';
        turned = -0.5;
        reshape();
        [wish.yaw, wish.pitch, wish.step] = [0, 0, 0];
        go(way);
    }

    /* ---------- things in the shape of their pictures ---------- */
    // one answer for the whole stock; until it is there, and without it, the symbols stand
    async function ask(address) {
        if (!address) return;
        try {
            const answer = await fetch(address);
            const tag = answer.headers.get('etag') ?? '';
            if (!answer.ok || (shapes && tag && tag === sign)) return;
            const sent = unpack(await answer.arrayBuffer());
            if (!room || end.signal.aborted) return;
            [shapes, sign] = [sent, tag];
            lay();
            // a shape from the picture itself is the better one
            if (!bodies.length) reshape();
            wake();
        } catch { /* the symbols stay */ }
    }

    // a place for the dots of every shape; what one looks at is set first
    function lay() {
        [slots, todo] = [new Map(), []];
        if (!shapes || !gl) return;
        let from = 0;
        for (const [id, shape] of shapes) {
            const { solid: count, cover } = extent(shape);
            slots.set(id, { id, shape, from, count, cover, set: false });
            from += count;
        }
        if (dots) gl.deleteBuffer(dots);
        dots = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, dots);
        gl.bufferData(gl.ARRAY_BUFFER, Math.max(1, from) * 8, gl.STATIC_DRAW);
        for (const t of room.bays.flatMap(bay => bay.things)) t.own = 0;
        const first = new Set(shelf?.things.map(t => t.id));
        todo = [...slots.values()].sort((a, b) => first.has(a.id) - first.has(b.id));
        canvas.removeAttribute('data-formen');
    }

    // a few at a time, so that no picture waits
    function set() {
        if (!todo.length) return false;
        const until = performance.now() + 5;
        gl.bindBuffer(gl.ARRAY_BUFFER, dots);
        while (todo.length && performance.now() < until) {
            const slot = todo.pop();
            gl.bufferSubData(gl.ARRAY_BUFFER, slot.from * 8, face(slot.shape));
            slot.set = true;
        }
        // tells a test how many things show their own shape
        if (!todo.length) canvas.setAttribute('data-formen', slots.size);
        return true;
    }

    // the thing in the hand has a front and a back: from the small shape at once, from its picture as soon as that is loaded
    function reshape() {
        for (const { front, back } of bodies) [front, back].forEach(side => gl.deleteBuffer(side));
        bodies = [];
        const mine = ++carving;
        if (!held || !gl) return;
        const add = (shape, shown) => {
            const load = data => {
                const side = gl.createBuffer();
                gl.bindBuffer(gl.ARRAY_BUFFER, side);
                gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW);
                return side;
            };
            const { front, back } = solid(shape);
            bodies.push({ front: load(front), back: load(back), count: front.length / 4, cover: extent(shape).cover, shown });
            wake();
        };
        const sent = shapes?.get(held.thing.id);
        if (sent) add(sent, held.out < 0.05 && held.thing.own > 0.9 || still() ? 1 : 0);
        const image = main.querySelector('img[data-ding-bild]');
        if (!image) return;
        const carve = () => {
            if (mine !== carving || !gl) return;
            let shape = null;
            try { shape = trace(image); } catch { /* the smaller one stays */ }
            if (shape) add(shape, still() ? 1 : 0);
        };
        if (image.complete && image.naturalWidth) carve();
        else on(image, 'load', carve, { once: true });
    }

    /* ---------- camera ---------- */
    const ratio = () => width / Math.max(1, height);
    // so far back that the whole room stands in the picture
    function overview(plan) {
        const corners = plan.bays.map(bay => ({ ...bay, front: front(bay.turn), side: side(bay.turn) }))
            .flatMap(bay => [-WIDE / 2, WIDE / 2].flatMap(x => [0, HIGH + 0.1].map(y => spot(bay, [x, y, 0]))));
        const glass = lens(FOV, ratio(), 0.1, 200);
        let look = plan.look;
        if (!corners.length) return { at: [0, plan.rise, plan.back + 6], look };
        let far = plan.back;
        // the way back and the height of the view, in turns
        for (let round = 0; round < 4; round++) {
            let [low, high] = [plan.back, 90];
            for (let i = 0; i < 22; i++) {
                const middle = (low + high) / 2;
                const seen = product(glass, facing([0, plan.rise, middle], look));
                const fits = corners.every(c => { const [x, y, w] = through(seen, c); return w > 0.4 && Math.abs(x) < 0.95 && Math.abs(y) < 0.93; });
                if (fits) high = middle;
                else low = middle;
            }
            far = high;
            const heights = corners.map(c => through(product(glass, facing([0, plan.rise, far], look)), c)[1]);
            const off = (Math.max(...heights) + Math.min(...heights)) / 2;
            look = [look[0], look[1] + (off - 0.04) * (far - look[2]) * Math.tan(FOV / 2), look[2]];
        }
        return { at: [0, plan.rise, far], look };
    }
    function before(k) {
        const from = room.bays[shelf.first + Math.floor(k)];
        const to = room.bays[shelf.first + Math.min(shelf.size - 1, Math.ceil(k))];
        const t = k - Math.floor(k);
        // room for the name board above and the doors beside
        const far = Math.max((HIGH + 0.2) / 2 / Math.tan(FOV / 2), (WIDE + 0.24) / 2 / Math.tan(FOV / 2) / ratio()) * 1.03;
        const stand = bay => [spot(bay, [0, HIGH / 2 + 0.06, far]), spot(bay, [0, HIGH / 2 + 0.02, 0])];
        const [[a, b], [c, d]] = [stand(from), stand(to)];
        return { at: mix(a, c, t), look: mix(b, d, t) };
    }
    const HELD = [0, 1.5, 1.15];
    function closeUp() {
        const middle = spot(held.bay, HELD);
        const far = 0.72 / Math.tan(FOV / 2) / Math.min(1, ratio());
        return { at: spot(held.bay, [0, HELD[1] + 0.22, HELD[2] + far]), look: [middle[0], middle[1] - 0.04, middle[2]] };
    }
    function goal() {
        if (held) return closeUp();
        if (shelf) return before(along);
        if (seeking && hits.size) {
            const [s, t] = [...hits].map(find).find(Boolean) ?? [];
            if (s) {
                const bay = room.bays[s.first + t.bay];
                const whole = room.plan.seen;
                const front = spot(bay, [0, 1.6, 5.2]);
                return { at: mix(whole.at, front, 0.72), look: mix(whole.look, spot(bay, [0, 1.5, 0]), 0.9) };
            }
        }
        return room.plan.seen;
    }
    // by air, on arrival from the entrance, or at once
    function go(way) {
        const to = goal();
        if (way !== 'flug' || still()) {
            const enter = way === 'ankunft' && !still();
            eye = enter ? { at: [to.at[0] * 0.4, to.at[1] + 0.8, to.at[2] + 7], look: to.look } : to;
            flight = enter ? { from: eye, to, passed: 0, time: 1.7 } : null;
            if (!enter) [hand.yaw, hand.pitch, hand.step] = [0, 0, 0];
            arrived = true;
        } else {
            const way = Math.hypot(...minus(to.at, eye.at));
            flight = { from: eye, to, passed: 0, time: clamp(0.55 + way * 0.07, 0.7, 1.5) };
        }
        names();
        wake();
    }

    const through = (m, [x, y, z]) => {
        const w = m[3] * x + m[7] * y + m[11] * z + m[15];
        return [(m[0] * x + m[4] * y + m[8] * z + m[12]) / w, (m[1] * x + m[5] * y + m[9] * z + m[13]) / w, w];
    };
    const onScreen = point => {
        const [x, y, w] = through(view, point);
        return [(x + 1) / 2 * width, (1 - y) / 2 * height, w];
    };

    function camera() {
        let { at, look } = eye;
        // the hand: turning the head, stepping in
        const ahead = minus(look, at);
        const far = Math.hypot(...ahead);
        const yaw = Math.atan2(ahead[0], -ahead[2]) + hand.yaw + sway[0];
        const pitch = clamp(Math.asin(ahead[1] / far) + hand.pitch + sway[1], -0.9, 0.9);
        at = [at[0] + Math.sin(yaw) * hand.step, at[1], at[2] - Math.cos(yaw) * hand.step];
        const to = [at[0] + Math.sin(yaw) * Math.cos(pitch) * far, at[1] + Math.sin(pitch) * far, at[2] - Math.cos(yaw) * Math.cos(pitch) * far];
        view = product(lens(FOV, ratio(), 0.08, 90), facing(at, to));
        return at;
    }

    /* ---------- a picture ---------- */
    // eases a value and says whether it still moves
    const ease = (from, to, speed, dt) => Math.abs(to - from) < 0.002 ? to : from + (to - from) * (1 - Math.exp(-speed * dt));

    function advance(dt) {
        const cut0 = still();
        let moving = false;
        const move = (from, to, speed) => {
            const next = cut0 ? to : ease(from, to, speed, dt);
            if (next !== to) moving = true;
            return next;
        };
        if (flight) {
            flight.passed += dt;
            const t = Math.min(1, flight.passed / flight.time);
            eye = { at: mix(flight.from.at, flight.to.at, soft(t)), look: mix(flight.from.look, flight.to.look, soft(Math.min(1, t * 1.15))) };
            if (t >= 1) { flight = null; names(); }
            moving = true;
        }
        for (const key of ['yaw', 'pitch', 'step']) hand[key] = move(hand[key], wish[key], 7);
        if (shelf && !held && slide !== along) {
            along = move(along, slide, 6);
            if (!flight) eye = before(along);
            if (along === slide) names();
        }
        sway = sway.map((v, i) => move(v, held || phone.matches ? 0 : lean[i], 3));
        torch.on = move(torch.on, torch.goal, 5);
        for (const bay of room.bays) {
            const mine = bay.shelf === shelf;
            const found = !hits || bay.things.some(t => hits.has(t.id));
            const pointed = near && near.shelf === bay.shelf;
            bay.open = move(bay.open, mine || (!shelf && pointed) || (hits && found && !shelf) ? 1 : 0, 5.5);
            const light = held ? (held.bay === bay ? 0.16 : 0.05) : shelf ? (mine ? 1 : 0.24) : hits ? (found ? 1 : 0.18) : pointed ? 1 : near ? 0.5 : 0.8;
            bay.light = move(bay.light, light, 6);
            for (const t of bay.things) {
                const lit = held ? (held.thing === t ? 0 : 0.07) : hits && !hits.has(t.id) ? 0.12 : t.amount === 0 ? 0.3
                    : mine ? (near?.thing === t ? 1.3 : near?.thing ? 0.62 : 0.95) : shelf ? 0.2 : pointed || hits ? 1.2 : near ? 0.5 : 0.95;
                t.light = move(t.light, lit, 7);
                t.lift = move(t.lift, near?.thing === t && !held ? 1 : 0, 9);
                t.own = move(t.own, slots.get(t.id)?.set ? 1 : 0, 4);
            }
        }
        glow = move(glow, held ? 0.12 : shelf ? 0.35 : hits ? 0.45 : 1, 5);
        if (held) {
            held.out = move(held.out, 1, 3.4);
            for (const own of bodies) own.shown = move(own.shown, 1, 3);
            // turns as long as one looks at it
            if (!cut0) { turned += dt * 0.55; moving = true; }
        }
        return moving;
    }

    function paint() {
        const at = camera();
        const far = Math.hypot(...minus(at, room.plan.look)) + room.plan.tall;
        gl.viewport(0, 0, canvas.width, canvas.height);
        gl.clearColor(0, 0, 0, 0);
        gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);

        /* faces: what lies behind a cabinet stays hidden */
        gl.useProgram(sheet.program);
        gl.bindBuffer(gl.ARRAY_BUFFER, plates);
        gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
        gl.uniformMatrix4fv(sheet.view, false, view);
        gl.uniform1f(sheet.written, 0);
        gl.enable(gl.POLYGON_OFFSET_FILL);
        gl.polygonOffset(2, 4);
        const wall = (bay, x, y, z, w, h, turn, tone) => {
            gl.uniformMatrix4fv(sheet.model, false, product(bay.frame, stood(x, y, z, turn, w, h, 1)));
            gl.uniform4f(sheet.tone, ...tone, 1);
            gl.drawArrays(gl.TRIANGLES, 0, 6);
        };
        for (const bay of room.bays) {
            const lit = v => VOID.map(c => c + v * bay.light);
            wall(bay, 0, HIGH / 2, -DEEP, WIDE, HIGH, 0, lit(0.012 + 0.03 * bay.open));
            for (const s of [-1, 1]) wall(bay, s * WIDE / 2, HIGH / 2, -DEEP / 2, DEEP, HIGH, TAU / 4, lit(0.004));
            wall(bay, 0, (BOARD.low + BOARD.high) / 2, -0.012, WIDE, BOARD.high - BOARD.low + 0.04, 0, lit(0.035));
        }
        gl.disable(gl.POLYGON_OFFSET_FILL);
        gl.depthMask(false);
        gl.uniform1f(sheet.written, 1);
        gl.uniform1i(sheet.words, 0);
        gl.bindTexture(gl.TEXTURE_2D, words);
        const tall = BOARD.wide * FIELD[1] / FIELD[0];
        room.bays.forEach((bay, i) => {
            gl.uniformMatrix4fv(sheet.model, false, product(bay.frame, stood(0, (BOARD.low + BOARD.high) / 2, 0.004, 0, BOARD.wide, tall, 1)));
            gl.uniform4f(sheet.tone, 1, 1, 1, Math.min(1, bay.light * 1.25) * (bay.k ? 0.6 : 1));
            gl.drawArrays(gl.TRIANGLES, 6 + i * 6, 6);
        });

        /* dots */
        gl.useProgram(ink.program);
        gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
        gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
        gl.uniformMatrix4fv(ink.view, false, view);
        gl.uniform4f(ink.torch, torch.x, torch.y, torch.on * 0.9, ratio());
        gl.uniform2f(ink.mist, far * 0.35, far * 1.15);
        const scale = height * density / 2 / Math.tan(FOV / 2);
        const own = [];
        const [small, large] = [1.15 * density, 4.2 * density];
        const draw = (name, frame, light, size = 0.014, share = 1) => {
            const [first, count] = stock.get(name);
            gl.uniformMatrix4fv(ink.model, false, frame);
            gl.uniform4f(ink.look, size * scale, light, small, large);
            gl.drawArrays(gl.POINTS, first, Math.max(1, Math.floor(count * share)));
        };
        const nothing = stood(0, 0, 0);
        draw('raum', nothing, 1.15 * glow, 0.018);
        for (const bay of room.bays) {
            draw(`schrank ${bay.shelf.grid}`, bay.frame, bay.light, 0.013);
            const swing = bay.open * OPEN;
            const mesh = bay.light * (1 - 0.72 * bay.open);
            if (mesh > 0.03) {
                draw('tuer', product(bay.frame, stood(-WIDE / 2 + 0.02, 0, 0.012, -swing)), mesh, 0.012);
                draw('tuer', product(bay.frame, stood(WIDE / 2 - 0.02, 0, 0.012, Math.PI + swing, 1, 1, -1)), mesh, 0.012);
            }
        }
        for (const bay of room.bays) {
            const [, , away] = onScreen(spot(bay, [0, 1.4, 0]));
            if (away < 0.3) continue;
            const { grid } = bay.shelf;
            const pixels = place(0, grid)[3] * height / 2 / Math.tan(FOV / 2) / away;
            const most = FINE.find(([upTo]) => pixels < upTo)[1] * thin;
            for (const t of bay.things) {
                if (t.light < 0.02) continue;
                const [x, y, z, big] = place(t.nth, grid);
                const grown = big * (1 + 0.16 * t.lift);
                const at = turn => product(bay.frame, stood(x, y + 0.02 * t.lift, z + 0.2 * t.lift, turn, grown));
                const swung = still() ? 0 : t.lift;
                if (t.own > 0) own.push([t, at(LEAN * (1 - swung)), grown, pixels * grown / big]);
                if (t.own === 1) continue;
                const [, count] = stock.get(`ding ${t.kind}`);
                const light = t.light * (1 - t.own);
                draw(`ding ${t.kind}`, at(-0.42 + 0.5 * swung), light, 0.0075, Math.min(1, most / count));
                // more than one: a second one stands behind
                if (t.amount > 1 && pixels > 34) draw(`ding ${t.kind}`, product(bay.frame, stood(x + 0.03, y, z - 0.14, -0.42 + 0.5 * swung, big)), light * 0.28, 0.0075, Math.min(1, most / count * 0.5));
            }
        }
        // as many dots as the size on the screen can keep apart, each as large as its distance to the next
        const shaped = (slot, frame, big, pixels, light, gap) => {
            const count = Math.min(slot.count, Math.max(24, Math.floor(slot.cover * (pixels / gap) ** 2 * density * thin)));
            const apart = Math.sqrt(slot.cover / count);
            // dots that stand close touch each other, or they would beat against the pixels
            const full = 1.12 - 0.24 * clamp(apart * pixels * density - 1.8, 0, 1);
            gl.uniformMatrix4fv(ink.model, false, frame);
            gl.uniform4f(ink.look, apart * big * full * scale, light, small, 7 * density);
            gl.drawArrays(gl.POINTS, slot.from ?? 0, count);
        };
        const use = (side, type = gl.SHORT) => {
            gl.bindBuffer(gl.ARRAY_BUFFER, side);
            gl.vertexAttribPointer(0, 4, type, true, 0, 0);
        };
        if (own.length) {
            use(dots);
            for (const [t, frame, big, pixels] of own) shaped(slots.get(t.id), frame, big, pixels, t.light * t.own, spacing(pixels));
        }
        if (held) {
            const out = soft(clamp(held.out, 0, 1));
            const [px, py, pz, from] = place(held.thing.nth, held.bay.shelf.grid);
            const [x, y, z] = mix([px, py, pz], HELD, out);
            const size = from + (0.86 - from) * out;
            const lean = bodies.length ? LEAN : -0.42;
            // slow where it shows its face, quick where it is thin
            const turn = lean + (turned - 0.3 * Math.sin(2 * turned) - lean) * out;
            const frame = product(held.bay.frame, stood(x, y, z, turn, size));
            use(buffer, gl.FLOAT);
            draw('sockel', product(held.bay.frame, stood(0, HELD[1] - 0.5, HELD[2], turn * 0.5)), 0.9 * out, 0.0085);
            const rest = 1 - (bodies[0]?.shown ?? 0);
            if (rest > 0) draw(`ding ${held.thing.kind}`, frame, rest, 0.0075);
            const [, , away] = onScreen(spot(held.bay, [x, y, z]));
            const pixels = size * height / 2 / Math.tan(FOV / 2) / away;
            // the side turned away shines through a little
            const facing = clamp(0.5 + 1.6 * Math.cos(turn), 0, 1);
            bodies.forEach((body, i) => {
                const light = body.shown * (1 - (bodies[i + 1]?.shown ?? 0));
                if (light <= 0) return;
                for (const [side, lit] of [[body.back, 1 - facing], [body.front, facing]]) {
                    use(side);
                    shaped(body, frame, size, pixels, light * (0.1 + 0.9 * lit), CLOSE);
                }
            });
        }
        gl.depthMask(true);
    }

    function frame(now) {
        request = 0;
        if (!room || !stock || document.hidden || !width) return void (last = 0);
        const passed = last ? now - last : 1000 / 60;
        // a weak card draws fewer and larger pixels
        slow = passed > 26 && passed < 400 ? slow + 1 : Math.max(0, slow - 1);
        if (slow > 45 && (thin > 0.5 || density > 1)) {
            [thin, slow] = [0.5, 0];
            size(1);
        }
        const setting = set();
        const moving = advance(Math.min(0.05, passed / 1000)) || setting;
        paint();
        // tells a test that the picture stands
        canvas.toggleAttribute('data-ruht', !moving);
        if (moving) {
            last = now;
            request = requestAnimationFrame(frame);
        } else last = 0;
    }
    const wake = () => { request ||= requestAnimationFrame(frame); };

    function size(most = 2) {
        density = Math.min(thin < 1 ? 1 : most, devicePixelRatio || 1);
        const [w, h] = [Math.round(width * density), Math.round(height * density)];
        if (canvas.width !== w || canvas.height !== h) [canvas.width, canvas.height] = [w, h];
    }
    // the canvas follows its stage; true when it changed
    function fit() {
        const box = canvas.getBoundingClientRect();
        if (box.width === width && box.height === height) return false;
        [width, height] = [box.width, box.height];
        if (width) size();
        return true;
    }
    function measure() {
        if (!canvas || !fit() || !width || !room) return;
        put();
        settle(JSON.parse(told), 'sofort');
    }

    /* ---------- names in the picture ---------- */
    let tags = [];
    let tip = null;
    const tag = (text, amount, [x, y], kind) => {
        const element = document.createElement('span');
        element.className = `lab fach ${kind}`;
        const name = document.createElement('span');
        name.textContent = text;
        element.append(name);
        if (amount !== null) {
            const count = document.createElement('b');
            count.textContent = amount;
            element.append(count);
        }
        [element.style.left, element.style.top] = [`${x}px`, `${y}px`];
        return element;
    };
    function names() {
        tags.forEach(t => t.remove());
        tags = [];
        if (!shelf || held || flight || along !== slide) return;
        [hand.yaw, hand.pitch] = [0, 0];
        camera();
        const bay = room.bays[shelf.first + Math.round(along)];
        const [left] = onScreen(spot(bay, [0, 1, 0]));
        const [right] = onScreen(spot(bay, [cell(0, shelf.grid)[2], 1, 0]));
        const across = right - left;
        if (across < NAME) return;
        for (const t of bay.things) {
            const [x, y, , h] = cell(t.nth, shelf.grid);
            const element = tag(t.name, t.amount === 1 || across < AMOUNT ? null : `${t.amount}`, onScreen(spot(bay, [x, y - h / 2, -0.02])), hits && !hits.has(t.id) ? 'matt' : '');
            element.style.width = `${across - 8}px`;
            tags.push(element);
        }
        if (shelf.more && bay.k === shelf.size - 1) tags.push(tag(`und ${shelf.more} weitere`, null, onScreen(spot(bay, [0, 0.04, 0])), 'mehr'));
        labels.append(...tags);
    }
    function hint() {
        tip?.remove();
        tip = null;
        if (!near?.thing || held || !view) return;
        const bay = room.bays[near.shelf.first + near.thing.bay];
        const [x, y, , big] = place(near.thing.nth, near.shelf.grid);
        const amount = near.thing.amount;
        tip = tag(near.thing.name, amount === 0 ? 'leer' : `${amount} Stück`, onScreen(spot(bay, [x, y + big * 0.62, 0.05])), 'tipp');
        labels.append(tip);
        const { left, right } = tip.getBoundingClientRect();
        const by = right > innerWidth - 8 ? innerWidth - 8 - right : left < 8 ? 8 - left : 0;
        if (by) tip.style.marginLeft = `${by}px`;
    }

    /* ---------- pointing ---------- */
    const within = (corners, x, y) => corners.every(([ax, ay], i) => {
        const [bx, by] = corners[(i + 1) % corners.length];
        return (bx - ax) * (y - ay) - (by - ay) * (x - ax) >= 0;
    });
    const outline = (bay, x, y, w, h, z = 0) => [[-1, 1], [1, 1], [1, -1], [-1, -1]].map(([s, t]) => onScreen(spot(bay, [x + s * w / 2, y + t * h / 2, z])));
    // the thing in the hand with a little room around it
    const onHeld = (x, y) => within(outline(held.bay, HELD[0], HELD[1], 1.15, 1.05, HELD[2]), x, y);
    function under(x, y) {
        if (!view || held) return null;
        const seen = room.bays.map(bay => [bay, outline(bay, 0, HIGH / 2, WIDE, HIGH)])
            .filter(([, corners]) => corners.every(c => c[2] > 0.1) && within(corners, x, y))
            .sort((a, b) => a[1][0][2] - b[1][0][2])[0]?.[0];
        if (!seen) return null;
        if (seen.shelf !== shelf) return { shelf: seen.shelf, thing: null };
        const found = seen.things.find(t => { const [cx, cy, w, h] = cell(t.nth, shelf.grid); return within(outline(seen, cx, cy, w, h, -0.06), x, y); });
        return { shelf, thing: found ?? null };
    }
    const same = (a, b) => a?.shelf === b?.shelf && a?.thing === b?.thing;
    // the name beside the picture and the thing in it light up together
    function point(to, fromList = false) {
        if (same(near, to)) return;
        near = to;
        for (const row of main.querySelectorAll('[data-regal], [data-ding]')) {
            const mine = near?.thing ? row.dataset.ding === near.thing.id : !!near && row.dataset.regal === near.shelf.key;
            row.classList.toggle('aktiv', mine);
            if (mine && !fromList) row.scrollIntoView({ block: 'nearest' });
        }
        stage.style.cursor = near && !(near.shelf === shelf && !near.thing) ? 'pointer' : '';
        hint();
        wake();
    }
    function fromRow(row) {
        if (!room || pull) return;
        const { regal, ding } = row.dataset;
        if (ding) {
            const found = find(ding);
            if (!found) return point(null, true);
            // the cabinet it stands in comes into the picture
            if (found[0] === shelf && !held && slide !== found[1].bay) { slide = found[1].bay; names(); wake(); }
            return point({ shelf: found[0], thing: found[1] }, true);
        }
        const s = room.shelves.find(other => other.key === regal);
        point(s ? { shelf: s, thing: null } : null, true);
    }

    const rowOf = ({ shelf: s, thing: t }) => [...main.querySelectorAll(t ? '[data-ding]' : '[data-regal]')]
        .find(row => t ? row.dataset.ding === t.id : row.dataset.regal === s.key);
    function open(to) {
        if (!to || (to.shelf === shelf && !to.thing)) return;
        rowOf(to)?.click();
    }

    const inStage = event => {
        const box = stage.getBoundingClientRect();
        return [event.clientX - box.left, event.clientY - box.top];
    };
    on(stage, 'pointerdown', event => {
        if (!room || !event.isPrimary) return;
        [pull, dragged] = [{ x: event.clientX, y: event.clientY, yaw: wish.yaw, pitch: wish.pitch, slide }, false];
    });
    on(window, 'pointermove', event => {
        if (!room || !event.isPrimary) return;
        if (pull) {
            const [dx, dy] = [event.clientX - pull.x, event.clientY - pull.y];
            if (Math.hypot(dx, dy) > 6 && !dragged) { dragged = true; point(null); stage.style.cursor = 'grabbing'; }
            if (!dragged) return;
            if (held) turned += event.movementX * 0.012;
            else if (shelf) slide = clamp(pull.slide - dx / width * 1.6, 0, shelf.size - 1);
            else [wish.yaw, wish.pitch] = [clamp(pull.yaw - dx / width * 1.3, -1.1, 1.1), clamp(pull.pitch + dy / height * 0.9, -0.3, 0.5)];
            return void wake();
        }
        if (event.pointerType === 'touch' || !stage.contains(event.target)) return;
        const [x, y] = inStage(event);
        [torch.x, torch.y, torch.goal] = [x / width * 2 - 1, 1 - y / height * 2, 1];
        lean = [(x / width - 0.5) * (shelf ? 0.03 : 0.09), (0.5 - y / height) * (shelf ? 0.02 : 0.05)];
        point(under(x, y));
        if (held && view) stage.style.cursor = onHeld(x, y) ? '' : 'zoom-out';
        wake();
    }, { passive: true });
    const release = () => {
        if (!pull) return;
        pull = null;
        stage.style.cursor = '';
        if (dragged && shelf && !held) { slide = Math.round(slide); wake(); }
    };
    on(window, 'pointerup', release);
    on(window, 'pointercancel', release);
    on(stage, 'pointerleave', () => {
        if (!room) return;
        [torch.goal, lean] = [0, [0, 0]];
        point(null);
        wake();
    });
    on(stage, 'click', event => {
        if (!room || dragged) return void (dragged = false);
        // a finger points and opens at once
        const [x, y] = inStage(event);
        // beside the thing in the hand: back to its shelf
        if (held) return void (view && !onHeld(x, y) && main.querySelector('[data-kammer-zurueck]')?.click());
        open(under(x, y));
    });
    let wheeled = 0;
    on(stage, 'wheel', event => {
        if (!room || event.ctrlKey) return;
        event.preventDefault();
        const by = Math.abs(event.deltaY) > Math.abs(event.deltaX) ? event.deltaY : event.deltaX;
        if (held) turned += by * 0.002;
        else if (shelf) {
            // one cabinet per turn of the wheel
            if (shelf.size < 2 || event.timeStamp - wheeled < 260) return;
            wheeled = event.timeStamp;
            slide = clamp(Math.round(slide) + Math.sign(by), 0, shelf.size - 1);
            names();
        } else wish.step = clamp(wish.step - by * 0.006, 0, eye.at[2] * 0.8);
        wake();
    }, { passive: false });

    /* ---------- the names beside the picture ---------- */
    on(main, 'pointerover', event => {
        const row = event.pointerType !== 'touch' && event.target.closest?.('[data-regal], [data-ding]');
        if (row) fromRow(row);
    });
    on(main, 'pointerout', event => {
        const row = event.target.closest?.('[data-regal], [data-ding]');
        if (room && row && !row.contains(event.relatedTarget)) point(null, true);
    });
    on(main, 'focusin', event => {
        const row = event.target.closest?.('[data-regal], [data-ding]');
        if (row && event.target.matches(':focus-visible')) fromRow(row);
    });
    // a click by key leaves the hand on the keys
    on(main, 'click', event => {
        const link = event.target.closest?.('[data-regal], [data-ding], [data-kammer-zurueck]');
        if (room && link) byKey = event.detail === 0 && link === document.activeElement ? { from: link.dataset.ding ?? link.dataset.regal ?? held?.thing.id ?? shelf?.key } : null;
    }, { capture: true });
    function focusAfter(box) {
        const now = `${shelf?.key ?? ''}\n${held?.thing.id ?? ''}`;
        if (now === level) return;
        level = now;
        if (!byKey) return;
        const { from } = byKey;
        byKey = null;
        const rows = [...box.querySelectorAll('[data-regal], [data-ding]')];
        (rows.find(row => (row.dataset.ding ?? row.dataset.regal) === from) ?? (held ? box.querySelector('[data-kammer-zurueck]') : rows[0]))?.focus({ preventScroll: true });
    }
    on(window, 'keydown', event => {
        if (!room || event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
        if (document.querySelector('.mud-dialog, dialog[open], .menu[open]')) return;
        const { target, key } = event;
        const box = main.querySelector('[data-kammer]');
        const back = box.querySelector('[data-kammer-zurueck]');
        if (key === 'Escape' && back && (target === document.body || target === main || box.contains(target))) {
            // a filled search field empties itself first
            if (target.matches('input') && target.value) return;
            event.preventDefault();
            back.focus({ preventScroll: true });
            return void back.click();
        }
        const row = target.closest?.('[data-regal], [data-ding]');
        const search = target.id === 'q';
        if (!row && !search && target !== document.body && target !== main) return;
        const by = { ArrowDown: 1, ArrowRight: search ? 0 : 1, ArrowUp: search ? 0 : -1, ArrowLeft: search ? 0 : -1 }[key] ?? 0;
        const rows = [...box.querySelectorAll('[data-regal], [data-ding]')];
        const at = rows.indexOf(row);
        const next = key === 'Home' && row ? rows[0] : key === 'End' && row ? rows.at(-1) : by ? rows[row ? clamp(at + by, 0, rows.length - 1) : 0] : null;
        if (!next) return;
        event.preventDefault();
        next.focus({ preventScroll: true });
        next.scrollIntoView({ block: 'nearest' });
        fromRow(next);
    });

    on(document, 'visibilitychange', () => { if (!document.hidden && room) wake(); });
    const resized = new ResizeObserver(measure);
    resized.observe(stage);

    function leave() {
        if (!canvas) return false;
        cancelAnimationFrame(request);
        request = 0;
        tags.forEach(t => t.remove());
        tip?.remove();
        [tags, tip, near] = [[], null, null];
        gl?.getExtension('WEBGL_lose_context')?.loseContext();
        canvas.remove();
        [canvas, gl, stock, buffer, plates, words, room, view] = [null, null, null, null, null, null, null, null];
        [shapes, sign, slots, dots, todo, bodies] = [null, '', new Map(), null, [], []];
        [source, told, shelf, held, hits, level, byKey, arrived] = ['', '', null, null, null, '', null, false];
        [width, height] = [0, 0];
        [stage.style.cursor, stage.style.touchAction] = ['', ''];
        return false;
    }

    return {
        read,
        /** True while the page shows the room. */
        get there() { return !!room; },
        end() {
            end.abort();
            resized.disconnect();
            leave();
        },
    };
}
