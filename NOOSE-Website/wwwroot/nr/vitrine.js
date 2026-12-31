import { TAU, clamp, soft, product, stood, DOTS, build } from './karte.js';
import { thing } from './kammer-dinge.js';
import { unpack, trace, solid, extent } from './kammer-formen.js';

const [CLOSE, LEAN, LEANT] = [2.5, -0.26, -0.42];
const KEEP = 48;
const FRESH = 60_000;
const FINE = [[60, 420], [100, 800], [180, 1300], [Infinity, 1e6]];
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const plain = name => String(name).trim().toLowerCase();

/* ---------- pictures of the evidence room ---------- */
let sheet = { asked: -Infinity, tag: '', byName: new Map() };
let asking = null;
/** Shapes by the name of the item; without the right to see them the models stay. */
function shapesFrom(address) {
    if (!address || performance.now() - sheet.asked < FRESH) return asking ?? Promise.resolve(false);
    sheet.asked = performance.now();
    asking = (async () => {
        try {
            const answer = await fetch(address);
            const tag = answer.headers.get('etag') ?? '';
            if (!answer.ok || (tag && tag === sheet.tag)) return false;
            const byName = new Map();
            for (const [id, shape] of unpack(await answer.arrayBuffer())) if (shape.name) byName.set(plain(shape.name), { id, shape });
            sheet = { ...sheet, tag, byName };
            return true;
        } catch {
            return false;
        } finally {
            asking = null;
        }
    })();
    return asking;
}

/** The things on the stage as bodies one can turn, drawn like in the evidence room. */
export function vitrine({ stage, calm }) {
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const still = () => calm() || reduced.matches;
    let [canvas, gl, ink, broken] = [null, null, null, false];
    let [shape, slots, told, near] = [null, [], '', -1];
    let [width, height, density] = [0, 0, 1];
    let [request, last, slow, thin] = [0, 0, 0, 1];
    let [pull, dragged] = [null, false];
    // models and own shapes
    let [models, bodies] = [new Map(), new Map()];

    /* ---------- the card ---------- */
    function begin() {
        if (broken) return false;
        canvas = document.createElement('canvas');
        canvas.id = 'vitrine';
        gl = canvas.getContext('webgl', { alpha: true, antialias: false, premultipliedAlpha: true });
        try {
            if (!gl) throw new Error('no card');
            load();
        } catch {
            [canvas, gl, broken] = [null, null, true];
            return false;
        }
        on(canvas, 'webglcontextlost', event => { event.preventDefault(); cancelAnimationFrame(request); request = 0; ink = null; });
        on(canvas, 'webglcontextrestored', () => { load(); wake(); });
        stage.append(canvas);
        return true;
    }
    function load() {
        [models, bodies] = [new Map(), new Map()];
        ink = build(gl, DOTS, ['view', 'model', 'look', 'torch', 'mist']);
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
        gl.enableVertexAttribArray(0);
    }
    function store(data) {
        const buffer = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
        gl.bufferData(gl.ARRAY_BUFFER, data, gl.STATIC_DRAW);
        return buffer;
    }
    function model(kind) {
        if (!models.has(kind)) {
            const dots = thing(kind);
            models.set(kind, { buffer: store(dots), count: dots.length / 4 });
        }
        return models.get(kind);
    }
    function body(key, form) {
        const known = bodies.get(key);
        if (known) {
            bodies.delete(key);
            bodies.set(key, known);
            return known;
        }
        const { front, back } = solid(form);
        const made = { front: store(front), back: store(back), count: front.length / 4, cover: extent(form).cover };
        bodies.set(key, made);
        if (bodies.size > KEEP) {
            const [oldest, { front: a, back: b }] = bodies.entries().next().value;
            [a, b].forEach(side => gl.deleteBuffer(side));
            bodies.delete(oldest);
        }
        return made;
    }

    /* ---------- what stands there ---------- */
    /** Takes over the drawing of the stage; null clears it. */
    function zeige(next) {
        shape = next;
        near = -1;
        if (!next) {
            pull = null;
            if (!canvas) return;
            canvas.hidden = true;
            told = '';
            slots = [];
            cancelAnimationFrame(request);
            request = last = 0;
            return;
        }
        if (!canvas && !begin()) return;
        canvas.hidden = false;
        fit();
        const now = JSON.stringify(next.dinge.map(d => d.slice(0, 2)));
        if (now !== told) {
            told = now;
            slots = next.dinge.map(([name, kind], i) => ({ name, kind, turn: LEANT - 0.7, spin: LEANT, touched: false, light: 0, grow: 0, own: 0, key: null, wait: i * 0.045 }));
            canvas.setAttribute('data-dinge', slots.length);
            dress();
            const mine = slots;
            shapesFrom(stage.getAttribute('data-formen')).then(fresh => { if (fresh && mine === slots && ink) { dress(); wake(); } });
        }
        wake();
    }
    function dress() {
        for (const slot of slots) {
            const found = sheet.byName.get(plain(slot.name));
            if (!found) continue;
            slot.key = `${sheet.tag} ${found.id}`;
            slot.form = found.shape;
            if (slots.length === 1) sharpen(slot, found.id);
        }
        canvas.setAttribute('data-formen', slots.filter(s => s.key).length);
    }
    // finer than the sheet
    async function sharpen(slot, id) {
        const image = new Image();
        image.src = `${stage.getAttribute('data-formen').replace(/[^/]+$/, '')}${encodeURIComponent(id)}?w=384`;
        try {
            await image.decode();
            const form = trace(image);
            if (!form || !slots.includes(slot)) return;
            [slot.key, slot.form] = [`${slot.key} fein`, form];
            wake();
        } catch { /* the smaller one stays */ }
    }

    /* ---------- a picture ---------- */
    const front = i => shape.vorn.has(i) || near === i;
    const alone = () => slots.length === 1;
    function advance(dt) {
        const cut = still();
        let moving = false;
        const move = (from, to, speed) => {
            const next = cut || Math.abs(to - from) < 0.002 ? to : from + (to - from) * (1 - Math.exp(-speed * dt));
            if (next !== to) moving = true;
            return next;
        };
        const some = shape.vorn.size > 0 || near >= 0;
        slots.forEach((slot, i) => {
            if (slot.wait > 0 && !cut) { slot.wait -= dt; moving = true; return; }
            const ahead = front(i) || alone();
            const held = pull && (pull.at < 0 || pull.at === i);
            slot.light = move(slot.light, !some || alone() ? 1 : front(i) ? 1.15 : 0.42, 7);
            slot.grow = move(slot.grow, alone() ? 1 : front(i) ? 1.14 : some ? 0.92 : 1, 8);
            if (slot.key) slot.own = move(slot.own, 1, 4);
            const rest = slot.own > 0.5 ? LEAN : LEANT;
            if (ahead && !cut && !held) { slot.spin += dt * 0.55; moving = true; }
            else if (!ahead && !slot.touched) slot.spin = rest + Math.round((slot.spin - rest) / TAU) * TAU;
            const to = ahead && !slot.touched && !cut ? slot.spin - 0.3 * Math.sin(2 * slot.spin) : slot.spin;
            slot.turn = move(slot.turn, to, held ? 24 : 7);
        });
        return moving;
    }

    // y grows downwards
    const tilted = (x, y, tilt) => {
        const [c, s] = [Math.cos(tilt), Math.sin(tilt)];
        return new Float32Array([1, 0, 0, 0, 0, c, s, 0, 0, -s, c, 0, x, y, 0, 1]);
    };
    function paint() {
        gl.viewport(0, 0, canvas.width, canvas.height);
        gl.clearColor(0, 0, 0, 0);
        gl.clear(gl.COLOR_BUFFER_BIT);
        const far = Math.max(1100, height * 2);
        const view = new Float32Array([2 / width, 0, 0, 0, 0, -2 / height, 0, 0, 0, 0, -1 / far / 4, -1 / far, -1, 1, 0, 1]);
        gl.useProgram(ink.program);
        gl.uniformMatrix4fv(ink.view, false, view);
        gl.uniform4f(ink.torch, 0, 0, 0, 1);
        gl.uniform2f(ink.mist, 8, 9);
        const cells = shape.at(width, height);
        const order = slots.map((_, i) => i).sort((a, b) => slots[a].grow - slots[b].grow);
        for (const i of order) {
            const [slot, cell] = [slots[i], cells[i]];
            const light = slot.light * soft(clamp(slot.light / 0.42, 0, 1));
            if (!cell || light < 0.01) continue;
            const size = cell.size * slot.grow * (0.9 + 0.1 * Math.min(1, slot.light));
            const place = tilted(cell.x, cell.y - (slot.grow - 1) * cell.size * 0.3, 0.16);
            const frame = product(place, stood(0, 0, 0, slot.turn, size, -size, size));
            gl.uniformMatrix4fv(ink.model, false, frame);
            const use = (buffer, type) => {
                gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
                gl.vertexAttribPointer(0, 4, type, type === gl.SHORT, 0, 0);
            };
            if (slot.own < 1) {
                const { buffer, count } = model(slot.kind);
                use(buffer, gl.FLOAT);
                gl.uniform4f(ink.look, size * 0.0088 * density, light * (1 - slot.own), 1.15 * density, 4.2 * density);
                gl.drawArrays(gl.POINTS, 0, Math.min(count, Math.floor(FINE.find(([upTo]) => size < upTo)[1] * thin)));
            }
            if (slot.own <= 0 || !slot.form) continue;
            const own = body(slot.key, slot.form);
            const count = Math.min(own.count, Math.max(60, Math.floor(own.cover * (size / CLOSE) ** 2 * density * thin)));
            const apart = Math.sqrt(own.cover / count);
            const full = 1.12 - 0.24 * clamp(apart * size * density - 1.8, 0, 1);
            const facing = clamp(0.5 + 1.6 * Math.cos(slot.turn), 0, 1);
            for (const [side, lit] of [[own.back, 1 - facing], [own.front, facing]]) {
                use(side, gl.SHORT);
                gl.uniform4f(ink.look, apart * size * full * density, light * slot.own * (0.1 + 0.9 * lit), 1.15 * density, 7 * density);
                gl.drawArrays(gl.POINTS, 0, count);
            }
        }
    }
    function frame(now) {
        request = 0;
        if (!shape || !ink || !width || document.hidden) return void (last = 0);
        const passed = last ? now - last : 1000 / 60;
        slow = passed > 26 && passed < 400 ? slow + 1 : Math.max(0, slow - 1);
        // weak graphics card
        if (slow > 45 && thin === 1) {
            [thin, slow, width] = [0.6, 0, 0];
            fit();
        }
        const moving = advance(Math.min(0.05, passed / 1000));
        paint();
        // for tests
        canvas.toggleAttribute('data-ruht', !moving);
        if (moving) {
            last = now;
            request = requestAnimationFrame(frame);
        } else last = 0;
    }
    const wake = () => { if (shape && ink) request ||= requestAnimationFrame(frame); };
    function fit() {
        const [w, h] = [stage.clientWidth, stage.clientHeight];
        if (w === width && h === height) return;
        [width, height] = [w, h];
        density = Math.min(thin < 1 ? 1 : 2, devicePixelRatio || 1);
        [canvas.width, canvas.height] = [Math.round(w * density), Math.round(h * density)];
    }

    /* ---------- the hand ---------- */
    const under = event => {
        const box = stage.getBoundingClientRect();
        return shape.ding(event.clientX - box.left, event.clientY - box.top, box.width, box.height);
    };
    on(stage, 'pointerdown', event => {
        dragged = false;
        if (!shape || !canvas || !event.isPrimary || event.button > 0) return;
        const at = alone() ? 0 : under(event);
        pull = { at: at >= 0 ? at : near, x: event.clientX, y: event.clientY, id: event.pointerId };
    });
    on(window, 'pointermove', event => {
        if (!pull || event.pointerId !== pull.id) return;
        if (!dragged && Math.hypot(event.clientX - pull.x, event.clientY - pull.y) < 6) return;
        if (!dragged) stage.style.cursor = 'grabbing';
        dragged = true;
        slots.forEach((slot, i) => {
            if (pull.at >= 0 && pull.at !== i) return;
            // from where it stands
            if (!slot.touched) [slot.touched, slot.spin] = [true, slot.turn];
            slot.spin += (event.clientX - (pull.last ?? pull.x)) * 0.012;
        });
        pull.last = event.clientX;
        wake();
    }, { passive: true });
    const release = event => {
        if (!pull || event.pointerId !== pull.id) return;
        pull = null;
        if (dragged) stage.style.cursor = '';
        wake();
    };
    on(window, 'pointerup', release);
    on(window, 'pointercancel', release);
    on(stage, 'wheel', event => {
        // the page scrolls first
        if (!shape || !canvas || event.ctrlKey || document.documentElement.scrollHeight > innerHeight + 4) return;
        const at = alone() ? 0 : under(event);
        if (at < 0) return;
        event.preventDefault();
        const slot = slots[at];
        if (!slot.touched) [slot.touched, slot.spin] = [true, slot.turn];
        slot.spin += (Math.abs(event.deltaY) > Math.abs(event.deltaX) ? event.deltaY : event.deltaX) * 0.002;
        wake();
    }, { passive: false });
    on(document, 'visibilitychange', () => { if (!document.hidden) wake(); });

    return {
        zeige,
        /** The thing under the pointer steps forward. */
        naehe(i) {
            if (i === near) return;
            near = i;
            wake();
        },
        /** True while a thing is being turned. */
        get dreht() { return !!pull && dragged; },
        /** True once after a turn, so that its end is no click. */
        gedreht() {
            const was = dragged;
            dragged = false;
            return was;
        },
        ende() {
            end.abort();
            cancelAnimationFrame(request);
            gl?.getExtension('WEBGL_lose_context')?.loseContext();
            canvas?.remove();
            [shape, canvas, gl, ink] = [null, null, null, null];
        },
    };
}
