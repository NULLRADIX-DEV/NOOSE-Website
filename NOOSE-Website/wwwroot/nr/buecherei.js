// The library: a bookcase of dots whose books are the links of the page, and the flight that opens one of them.
// The picture lies behind the page and takes every place from it, so text, links and keys stay those of the page.
import { TAU, VOID, clamp, soft, product, DOTS, FACES, build } from './karte.js';
import { shelve, bookcase, scales, volume, flying, opened, SHEETS } from './regal-form.js';
import { reader } from './buch.js';

const LETTERS = '"Roboto Flex", system-ui, sans-serif';
const PAPER = [19 / 255, 19 / 255, 21 / 255];
// seconds from the board to the first page, and back
const [OUT, SHORT, HOME] = [1.15, 0.6, 0.55];
// the moment the cover starts to open; before it the page may still be on its way
const COVER = 0.56;

const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const part = (t, from, to) => clamp((t - from) / (to - from), 0, 1);
const lerp = (a, b, t) => a + (b - a) * t;

// turned about the upright axis, then tilted, then put in its place; the size comes first
const posed = (x, y, z, turn = 0, tilt = 0, roll = 0, sx = 1, sy = sx, sz = sx) => {
    const [cy, si, ct, st, cr, sr] = [Math.cos(turn), Math.sin(turn), Math.cos(tilt), Math.sin(tilt), Math.cos(roll), Math.sin(roll)];
    const about = (a, b, c) => {
        const [x1, z1] = [cy * a + si * c, -si * a + cy * c];
        const [y1, z2] = [ct * b - st * z1, st * b + ct * z1];
        return [cr * x1 - sr * y1, sr * x1 + cr * y1, z2];
    };
    const [u, v, w] = [about(sx, 0, 0), about(0, sy, 0), about(0, 0, sz)];
    return new Float32Array([...u, 0, ...v, 0, ...w, 0, x, y, z, 1]);
};
// a face of one by one between two directions
const pane = ([x, y, z], [ux, uy, uz], [vx, vy, vz]) => new Float32Array([ux, uy, uz, 0, vx, vy, vz, 0, 0, 0, 0, 0, x, y, z, 1]);

/** The library of the page: shelf, flight and the open book. */
export function library({ root, main, calm, phone }) {
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const still = () => calm() || reduced.matches;
    const book = reader({ main, still, changed: () => { fresh = true; wake(); } });

    let [canvas, gl, ink, sheet, quad] = [null, null, null, null, null];
    let [width, height, density] = [0, 0, 1];
    let [request, last, slow] = [0, 0, 0];
    // the shelf on show: its element, its places, its buffer
    let [box, plan, shelf, told] = [null, null, null, ''];
    let near = null;
    let hits = null;
    let [eye, lean] = [[0, 0], [0, 0]];
    // the book in the air: what flies, from where, which way, how far
    let flight = null;
    // the open book: dots, and whether the page moved below them
    let [rest, fresh, known] = [null, false, ''];
    let glow = 0;
    // the shelf remembers which book was out
    let outside = null;
    let broken = false;

    /* ---------- the card ---------- */
    function begin() {
        if (broken) return false;
        canvas = document.createElement('canvas');
        canvas.id = 'buecherei';
        canvas.ariaHidden = 'true';
        gl = canvas.getContext('webgl', { alpha: true, antialias: true, premultipliedAlpha: true, powerPreference: 'high-performance' });
        if (!gl) return failed();
        on(canvas, 'webglcontextlost', event => { event.preventDefault(); cancelAnimationFrame(request); [request, shelf, rest] = [0, null, null]; land(); });
        on(canvas, 'webglcontextrestored', () => { load(); told = known = ''; read(); });
        try { load(); } catch { return failed(); }
        root.prepend(canvas);
        return true;
    }
    function failed() {
        [canvas, gl, broken] = [null, null, true];
        return false;
    }
    function load() {
        ink = build(gl, DOTS, ['view', 'model', 'look', 'torch', 'mist']);
        sheet = build(gl, FACES, ['view', 'model', 'words', 'tone', 'written']);
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
        gl.enable(gl.DEPTH_TEST);
        gl.depthFunc(gl.LEQUAL);
        gl.enableVertexAttribArray(0);
        quad = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, quad);
        gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-0.5, -0.5, 0, 0, 0.5, -0.5, 1, 0, -0.5, 0.5, 0, 1, -0.5, 0.5, 0, 1, 0.5, -0.5, 1, 0, 0.5, 0.5, 1, 1]), gl.STATIC_DRAW);
    }
    // several drawings in one buffer, each by its first dot and its count
    function store(parts) {
        const all = new Float32Array(Object.values(parts).reduce((sum, data) => sum + data.length, 0));
        const places = {};
        let from = 0;
        for (const [key, data] of Object.entries(parts)) {
            all.set(data, from);
            places[key] = [from / 4, data.length / 4];
            from += data.length;
        }
        const buffer = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
        gl.bufferData(gl.ARRAY_BUFFER, all, gl.STATIC_DRAW);
        return { buffer, places };
    }
    function picture(drawing) {
        const texture = gl.createTexture();
        gl.bindTexture(gl.TEXTURE_2D, texture);
        gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, true);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, drawing);
        for (const [key, value] of [[gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, key, value);
        return texture;
    }
    const drop = held => {
        if (!held || !gl) return;
        gl.deleteBuffer(held.buffer);
        if (held.words) gl.deleteTexture(held.words);
        if (held.title) gl.deleteTexture(held.title);
    };
    const gap = () => phone.matches ? 2.7 : 3.3;

    /* ---------- names ---------- */
    const cut = (g, text, room) => {
        if (g.measureText(text).width <= room) return text;
        let short = text;
        while (short.length > 1 && g.measureText(`${short}…`).width > room) short = short.slice(0, -1).trimEnd();
        return `${short}…`;
    };
    const size = (g, text, room, from, to, weight) => {
        let px = from;
        do { g.font = `${weight} ${px}px ${LETTERS}`; px -= 1; } while (px >= to && g.measureText(text).width > room);
        return px + 1;
    };
    // a name on as many lines as the spine is wide, as large as it fits
    function lines(g, text, long, broad, from, to, weight) {
        const words = text.split(/\s+/);
        for (let px = from; ; px -= 1) {
            g.font = `${weight} ${px}px ${LETTERS}`;
            const set = [];
            for (const word of words) {
                const joined = set.length ? `${set.at(-1)} ${word}` : word;
                if (set.length && g.measureText(joined).width <= long) set[set.length - 1] = joined;
                else set.push(word);
            }
            const most = Math.max(1, Math.floor(broad / (px * 1.16)));
            if ((set.length <= most && set.every(line => g.measureText(line).width <= long)) || px <= to) {
                const shown = set.slice(0, most);
                if (set.length > most) shown[most - 1] = set.slice(most - 1).join(' ');
                return [px, shown.map(line => cut(g, line, long))];
            }
        }
    }
    const put = (g, [px, set], from) => set.forEach((line, i) => g.fillText(line, from, px * 0.05 - (i - (set.length - 1) / 2) * -px * 1.16));
    // a whole spine: the short name across where it fits, else along with the full name behind it
    function spineText(g, { t, h, key, name }) {
        g.textBaseline = 'middle';
        const body = [h * 0.238, h * 0.765];
        const plain = name && name.toLowerCase() !== key.toLowerCase() ? name : '';
        g.globalAlpha = 1;
        const across = size(g, key, t * 0.84, Math.min(40, t * 0.42), 15, 720);
        const below = body[0] + across * 1.45;
        // across only with its full name whole below it, else larger along the spine
        const under = plain && g.measureText(key).width <= t * 0.84 ? lines(g, plain, body[1] - below, t * 0.8, Math.floor(Math.min(24, t * 0.34)), 12, 480) : null;
        const fits = !!under && !under[1].some(line => line.endsWith('…'));
        g.font = `720 ${across}px ${LETTERS}`;
        g.save();
        if (fits) {
            g.textAlign = 'center';
            g.fillText(key, t / 2, body[0] + across * 0.55);
            body[0] = below;
        }
        g.textAlign = 'left';
        g.translate(t / 2, body[0]);
        g.rotate(Math.PI / 2);
        const long = body[1] - body[0];
        if (fits) {
            g.font = `480 ${under[0]}px ${LETTERS}`;
            g.globalAlpha = 0.86;
            put(g, under, 0);
        } else {
            const px = size(g, key, long, Math.min(38, t * 0.56), 10, 720);
            g.fillText(cut(g, key, long), 0, px * 0.05);
            const used = Math.min(long, g.measureText(key).width) + px * 0.55;
            if (plain && long - used > 48 && t > 25) {
                const behind = lines(g, plain, long - used, t * 0.84, Math.floor(clamp(t * 0.36, 11, 17)), 11, 460);
                g.globalAlpha = 0.8;
                if (!behind[1].some(line => line.endsWith('…'))) put(g, behind, used);
            }
        }
        g.restore();
    }
    // every spine has its own field in one picture
    function lettered(places) {
        const most = Math.min(4096, gl.getParameter(gl.MAX_TEXTURE_SIZE));
        let scale = density * 1.5;
        let fields;
        let tall;
        do {
            let [x, y, line] = [0, 0, 0];
            fields = [...places.keys()].sort((a, b) => places[b].h - places[a].h).map(i => {
                const [w, h] = [Math.ceil(places[i].t * scale) + 2, Math.ceil(places[i].h * scale) + 2];
                if (x + w > most) { y += line; x = line = 0; }
                const field = [i, x, y, w, h];
                x += w;
                line = Math.max(line, h);
                return field;
            });
            tall = y + line;
            scale *= 0.85;
        } while (tall > most);
        scale /= 0.85;
        const canvas = document.createElement('canvas');
        [canvas.width, canvas.height] = [most, tall];
        const g = canvas.getContext('2d');
        g.fillStyle = '#fff';
        const corners = [];
        for (const [i, x, y] of fields) {
            const place = places[i];
            g.save();
            g.beginPath();
            g.rect(x, y, place.t * scale, place.h * scale);
            g.clip();
            g.translate(x, y);
            g.scale(scale, scale);
            spineText(g, place);
            g.restore();
            const [l, t, r, b] = [x / most, y / tall, (x + place.t * scale) / most, (y + place.h * scale) / tall];
            corners[i] = [-0.5, -0.5, l, t, 0.5, -0.5, r, t, -0.5, 0.5, l, b, -0.5, 0.5, l, b, 0.5, -0.5, r, t, 0.5, 0.5, r, b];
        }
        return { words: picture(canvas), corners: new Float32Array(corners.flat()) };
    }
    function coverText({ key, name }, wide, high) {
        const canvas = document.createElement('canvas');
        const scale = Math.min(2, density * 1.25);
        [canvas.width, canvas.height] = [Math.ceil(wide * scale), Math.ceil(high * 0.4 * scale)];
        const g = canvas.getContext('2d');
        g.scale(scale, scale);
        g.fillStyle = '#fff';
        g.textAlign = 'center';
        g.textBaseline = 'middle';
        const px = size(g, key, wide * 0.7, 76, 20, 760);
        g.fillText(cut(g, key, wide * 0.74), wide / 2, high * 0.2);
        if (name && name.toLowerCase() !== key.toLowerCase()) {
            const small = size(g, name, wide * 0.7, 22, 13, 460);
            g.globalAlpha = 0.85;
            g.fillText(cut(g, name, wide * 0.74), wide / 2, high * 0.2 + px * 0.62 + small);
        }
        return picture(canvas);
    }

    /* ---------- the shelf of the page ---------- */
    const links = () => box ? [...box.querySelectorAll('a[data-buch]')] : [];
    function furnish(force) {
        const rows = links();
        const area = box.getBoundingClientRect();
        const books = rows.map(a => ({ key: a.dataset.buch, name: a.dataset.name ?? '', count: +a.dataset.zahl || 0, hits: a.dataset.treffer }));
        const now = JSON.stringify([books.map(({ key, name, count }) => [key, name, count]), area.width, area.height, density]);
        hits = books.some(b => b.hits !== undefined) ? new Set(books.filter(b => +b.hits > 0).map(b => b.key)) : null;
        if (now === told && !force) return;
        told = now;
        drop(shelf);
        shelf = null;
        if (!books.length || area.width < 60 || area.height < 60) { plan = null; return; }
        const before = plan;
        plan = shelve(books.map(b => [b.key, b.count]), area.width, area.height, phone.matches);
        plan.books = plan.places.map((place, i) => ({ ...place, name: books[i].name, out: before?.books?.[i]?.out ?? 0, light: before?.books?.[i]?.light ?? 1 }));
        const parts = { regal: bookcase(plan, gap()) };
        if (plan.scales) parts.waage = scales(plan.scales, gap() * 0.85);
        plan.books.forEach((b, i) => { parts[i] = volume(b, plan.deep, gap()); });
        shelf = store(parts);
        const text = lettered(plan.books);
        shelf.words = text.words;
        shelf.corners = gl.createBuffer();
        gl.bindBuffer(gl.ARRAY_BUFFER, shelf.corners);
        gl.bufferData(gl.ARRAY_BUFFER, text.corners, gl.STATIC_DRAW);
        // the links lie where their books stand
        rows.forEach((a, i) => {
            const b = plan.books[i];
            Object.assign(a.style, { left: `${b.x - b.t / 2}px`, top: `${b.y - b.h}px`, width: `${b.t}px`, height: `${b.h}px` });
        });
        box.setAttribute('data-da', '');
    }
    // a shelf that has left the page is drawn where it stood
    let stood = [0, 0];
    const origin = () => {
        if (box?.isConnected) { const r = box.getBoundingClientRect(); stood = [r.left, r.top]; }
        return stood;
    };

    /* ---------- the plate below the case ---------- */
    let said = '';
    function describe() {
        const plate = main.querySelector('.regal-schild');
        if (!plate) return;
        const link = near && links().find(a => a.dataset.buch === near);
        const now = link && !flight ? `${near} ${plate.parentElement.clientWidth} ${link.textContent}` : '';
        // written once, else the page would see a change and ask again
        if (said === now) return;
        said = now;
        plate.toggleAttribute('data-an', !!now);
        if (!now || !plan) return;
        plate.replaceChildren(...[...link.children].map(c => { const e = document.createElement(c.className === 'n' ? 'b' : 'span'); [e.className, e.textContent] = [c.className, c.textContent]; return e; }));
        const at = plan.books.find(b => b.key === near);
        if (!at || phone.matches) return;
        const room = plate.parentElement.clientWidth - plate.offsetWidth;
        plate.style.setProperty('--x', `${clamp(at.x - 28, 0, Math.max(0, room))}px`);
    }
    function point(key) {
        if (near === key || flight?.out) return;
        near = key;
        describe();
        wake();
    }

    /* ---------- the open book ---------- */
    function bind() {
        const at = book.rect();
        if (!at) return;
        const now = [Math.round(at.page), Math.round(at.high), at.pages, Math.round(at.margin), density].join();
        if (now === known) return;
        known = now;
        drop(rest);
        rest = store(opened(at, gap()));
    }

    /* ---------- the flight ---------- */
    // where the open book lies, or will lie once its page is here
    let lastPage = null;
    function goal() {
        const at = book.rect();
        if (at) return lastPage = at;
        if (lastPage && lastPage.window === `${innerWidth} ${innerHeight}`) return { ...lastPage };
        const area = main.getBoundingClientRect();
        const style = getComputedStyle(main);
        const [l, r] = [area.left + parseFloat(style.paddingLeft), area.right - parseFloat(style.paddingRight)];
        const top = parseFloat(style.paddingTop) + 64;
        const foot = innerHeight - (phone.matches ? 76 : 70);
        const pages = r - l > 848 ? 2 : 1;
        const page = pages === 2 ? Math.min(640, (r - l) / 2 - 24) : Math.min(640, r - l - 12);
        return { x: (l + r) / 2, y: (top + foot) / 2, page, high: foot - top, pages, margin: 14 };
    }
    // takes a book from its place, or lets a book of the open page open where it lies
    function fly(from, { way, key, name }) {
        const to = goal();
        const wide = to.page + to.margin;
        const high = to.high + to.margin * 2;
        const t = from ? clamp(from.t * high / from.h * 0.62, 26, 84) : 46;
        const seed = from?.seed ?? [...key].reduce((sum, sign) => Math.imul(sum, 31) + sign.codePointAt(0) | 0, 7);
        drop(flight?.body);
        const body = store(flying({ t, wide, high, seed }, gap() * 1.12));
        body.title = coverText({ key, name }, wide, high);
        flight = { key, name, from, to, body, t, wide, high, way, out: way !== 'heim', at: way === 'heim' ? 0.97 : from ? 0 : 0.5, since: 0 };
        if (flight.out) main.querySelector('.regalseite')?.setAttribute('data-geht', '');
        book.hide(true);
        near = null;
        wake();
    }
    function land() {
        if (!flight) return;
        const { out, key, body } = flight;
        drop(body);
        flight = null;
        outside = out ? key : null;
        if (out) { drop(shelf); [shelf, plan, box, told] = [null, null, null, '']; }
        book.hide(false);
        describe();
        wake();
    }
    /** Ends the flight at once; true when there was one. */
    function skip() {
        if (!flight) return false;
        if (flight.out && !book.there) { flight.hurry = true; return true; }
        land();
        return true;
    }

    // the whole movement as a function of one number, so it runs both ways and stops anywhere
    function pose(u) {
        const { from, t, wide, high, to } = flight;
        const [ox, oy] = origin();
        const pull = soft(part(u, 0, 0.24));
        const go = soft(part(u, 0.15, 0.68));
        const turn = soft(part(u, 0.18, 0.64));
        const open = soft(part(u, COVER, 0.98));
        const shift = soft(part(u, COVER - 0.03, 0.94));
        const arc = Math.sin(Math.PI * part(u, 0.12, 0.74));
        // a page alone lies in the middle, two pages open around their fold
        const fold = to.pages === 2 ? to.x - wide / 2 * (1 - shift) : to.x - to.page / 2;
        const start = from ? [ox + from.x, oy + from.y - from.h / 2] : [fold, to.y + 40];
        const small = from ? [from.t / t, from.h / high, plan ? plan.deep / wide : 0.4] : [1, 1, 1];
        const last = [1, (to.high + to.margin * 2) / high, (to.page + to.margin) / wide];
        const wait = flight.wait ?? 0;
        const deep = from ? wide * small[2] : 0;
        const x = lerp(start[0], fold, go) + arc * 20;
        const y = lerp(start[1], to.y, go) - arc * 34 + Math.sin(wait * 2.4) * 5 * (1 - open);
        const z = pull * (1 - go) * deep * 1.04 + arc * 130 - t / 2 * turn;
        const scale = small.map((s, i) => lerp(s, last[i], go));
        return {
            book: posed(x, y, z, -TAU / 4 * turn - arc * 0.32 * (1 - open), arc * 0.2, -arc * 0.075, ...scale),
            open, free: pull > 0.98, light: from ? 1 : part(u, 0.5, 0.6), dust: part(u, 0.8, 1),
        };
    }

    /* ---------- a picture ---------- */
    let view = null;
    function look() {
        // a window into the case: what lies at z = 0 keeps its pixel wherever the eye goes
        const far = flight ? 1500 : Math.max(900, height * 1.25);
        const [ex, ey] = [width / 2 + eye[0], (box && plan ? origin()[1] + plan.start + plan.high * 0.42 : height / 2) + eye[1]];
        const [a, b] = [1.069, -0.2069];
        view = new Float32Array([
            2 / width, 0, 0, 0,
            0, -2 / height, 0, 0,
            (1 - 2 * ex / width) / far, (2 * ey / height - 1) / far, -a / far, -1 / far,
            -1, 1, a + b, 1,
        ]);
    }

    const ease = (from, to, speed, dt) => Math.abs(to - from) < 0.003 ? to : from + (to - from) * (1 - Math.exp(-speed * dt));
    function advance(dt) {
        const now = still();
        let moving = false;
        const move = (from, to, speed) => {
            const next = now ? to : ease(from, to, speed, dt);
            if (next !== to) moving = true;
            return next;
        };
        if (flight) {
            moving = true;
            const { way, out } = flight;
            // the page may come out a little different from what was guessed
            const aim = goal();
            const near1 = flight.at > 0.9 ? 1 : 1 - Math.exp(-14 * dt);
            for (const key of ['x', 'y', 'page', 'high']) flight.to[key] = lerp(flight.to[key], aim[key], near1);
            flight.to.pages = aim.pages;
            const speed = way === 'flug' ? 1 / OUT : way === 'kurz' ? 0.5 / SHORT : -0.97 / HOME;
            flight.at += dt * speed * (flight.hurry ? 6 : 1);
            // the cover stays closed until its page is there
            if (out && !book.ready && flight.at > COVER) {
                flight.at = COVER;
                flight.wait = (flight.wait ?? 0) + dt;
                if (flight.wait > 8) { drop(flight.body); flight = null; leave(); return false; }
            }
            if (out && book.ready) book.show(part(flight.at, 0.84, 1));
            if (now || flight.at >= 1 || flight.at <= 0) land();
        }
        if (plan) {
            for (const b of plan.books) {
                b.out = move(b.out, near === b.key ? 1 : 0, 11);
                const found = !hits || hits.has(b.key);
                b.light = move(b.light, flight?.out ? 0 : !found ? 0.22 : near && near !== b.key ? 0.62 : 1, flight?.out ? 6 : 9);
            }
            glow = move(glow, flight?.out ? 0 : hits ? 0.5 : near ? 0.72 : 1, flight?.out ? 6 : 6);
        }
        eye = eye.map((v, i) => { const next = now ? 0 : ease(v / 60, lean[i] / 60, 5, dt) * 60; if (Math.abs(next - lean[i]) > 0.2 && !now) moving = true; return next; });
        return moving;
    }

    const NOTHING = posed(0, 0, 0);
    function paint() {
        look();
        gl.viewport(0, 0, canvas.width, canvas.height);
        gl.clearColor(0, 0, 0, 0);
        gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
        const at = flight ? pose(clamp(flight.at, 0, 1)) : null;

        const faces = words => {
            gl.useProgram(sheet.program);
            gl.uniformMatrix4fv(sheet.view, false, view);
            gl.uniform1f(sheet.written, words ? 1 : 0);
            if (!words) {
                gl.bindBuffer(gl.ARRAY_BUFFER, quad);
                gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
            }
        };
        const wall = (model, colour, strength = 1) => {
            gl.uniformMatrix4fv(sheet.model, false, model);
            gl.uniform4f(sheet.tone, ...colour, strength);
            gl.drawArrays(gl.TRIANGLES, 0, 6);
        };
        const dotted = buffer => {
            gl.useProgram(ink.program);
            gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
            gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
            gl.uniformMatrix4fv(ink.view, false, view);
            gl.uniform4f(ink.torch, 0, 0, 0, 1);
            gl.uniform2f(ink.mist, 1, 1.9);
        };
        const draw = ([first, count], model, light, size = 1.7, share = 1) => {
            if (light < 0.01 || share <= 0) return;
            gl.uniformMatrix4fv(ink.model, false, model);
            gl.uniform4f(ink.look, size * density, light, density, 4 * density);
            gl.drawArrays(gl.POINTS, first, Math.max(1, Math.floor(count * share)));
        };
        const lit = v => VOID.map(c => c + v);

        /* the case with its books */
        if (shelf && plan) {
            const [ox, oy] = origin();
            const here = posed(ox, oy, 0);
            const { left, wide, side, board, cornice, start, floors, deep } = plan;
            const [l, r] = [left + side, left + wide - side];
            const [head, foot] = [start + cornice, floors.at(-1)];
            const model = m => product(here, m);
            const own = (b, m) => product(here, product(posed(b.x, b.y, b.out * plan.h * 0.3, b.out * 0.16, -b.out * 0.05), m));
            const gone = b => flight?.from && flight.key === b.key;
            faces(false);
            gl.enable(gl.POLYGON_OFFSET_FILL);
            gl.polygonOffset(1.5, 3);
            const shade = glow;
            wall(model(pane([(l + r) / 2, (head + foot) / 2, -deep], [r - l, 0, 0], [0, foot - head, 0])), lit(0.008 * shade));
            for (const x of [l, r]) wall(model(pane([x, (head + foot) / 2, -deep / 2], [0, 0, deep], [0, foot - head, 0])), lit(0.014 * shade));
            for (const y of floors) {
                for (const h of [0, board]) wall(model(pane([(l + r) / 2, y + h, -deep / 2], [r - l, 0, 0], [0, 0, deep])), lit(0.02 * shade));
                wall(model(pane([(l + r) / 2, y + board / 2, 4], [r - l, 0, 0], [0, board, 0])), lit(0.045 * shade));
            }
            for (const b of plan.books) {
                if (gone(b)) continue;
                const v = b.light * (0.03 + 0.05 * b.out);
                wall(own(b, pane([0, -b.h / 2, 0], [b.t, 0, 0], [0, b.h, 0])), lit(v));
                for (const x of [-b.t / 2, b.t / 2]) wall(own(b, pane([x, -b.h / 2, -deep / 2], [0, 0, deep], [0, b.h, 0])), lit(v * 0.5));
                for (const y of [-b.h, 0]) wall(own(b, pane([0, y, -deep / 2], [b.t, 0, 0], [0, 0, deep])), lit(v * 0.7));
            }
            gl.disable(gl.POLYGON_OFFSET_FILL);
            gl.depthMask(false);
            faces(true);
            gl.uniform1i(sheet.words, 0);
            gl.bindTexture(gl.TEXTURE_2D, shelf.words);
            gl.bindBuffer(gl.ARRAY_BUFFER, shelf.corners);
            gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
            plan.books.forEach((b, i) => {
                if (gone(b)) return;
                gl.uniformMatrix4fv(sheet.model, false, own(b, pane([0, -b.h / 2, b.t * 0.1 + 1], [b.t, 0, 0], [0, b.h, 0])));
                gl.uniform4f(sheet.tone, 1, 1, 1, Math.min(1, b.light * 1.05));
                gl.drawArrays(gl.TRIANGLES, i * 6, 6);
            });
            dotted(shelf.buffer);
            draw(shelf.places.regal, here, 0.8 * glow);
            if (shelf.places.waage) draw(shelf.places.waage, here, 0.95 * glow);
            plan.books.forEach((b, i) => { if (!gone(b)) draw(shelf.places[i], own(b, NOTHING), b.light * (0.85 + 0.35 * b.out)); });
            gl.depthMask(true);
        }

        /* the open book below its page */
        const there = book.rect();
        // once it has left its place a book hides behind nothing
        if (at?.free) gl.clear(gl.DEPTH_BUFFER_BIT);
        if (rest && there) {
            const light = at ? at.dust : 1;
            const here = posed(there.x, there.y, 0);
            gl.depthMask(false);
            dotted(rest.buffer);
            draw(rest.places.staub, here, light);
            if (!at || light > 0.98) {
                draw(rest.places.einband, here, 0.95);
                const read = book.share();
                const sheets = share => Math.ceil(share * (SHEETS - 1)) / SHEETS;
                if (there.pages === 2) draw(rest.places.links, here, 1, 1.5, sheets(read));
                draw(rest.places.rechts, here, 1, 1.5, sheets(1 - read) || 1 / SHEETS);
            }
            gl.depthMask(true);
        }

        /* the book in the air */
        if (at) {
            const { body, t, wide, high } = flight;
            const { book: frame, open, light } = at;
            const own = m => product(frame, m);
            const hinge = (angle, x) => own(posed(x, 0, 0, TAU / 4 - angle));
            const front = hinge(open * Math.PI, t / 2);
            faces(false);
            gl.enable(gl.POLYGON_OFFSET_FILL);
            gl.polygonOffset(1.5, 3);
            const dark = lit(0.035);
            wall(own(pane([0, 0, 0], [t, 0, 0], [0, high, 0])), lit(0.05), light);
            wall(own(pane([-t / 2, 0, -wide / 2], [0, 0, wide], [0, high, 0])), dark, light);
            // the pages between the covers
            const inner = [t - 6, high - 18, wide - 9];
            wall(own(pane([t / 2 - 3, 0, -inner[2] / 2], [0, 0, inner[2]], [0, inner[1], 0])), PAPER, light);
            wall(own(pane([0, 0, -inner[2]], [inner[0], 0, 0], [0, inner[1], 0])), PAPER, light);
            for (const y of [-inner[1] / 2, inner[1] / 2]) wall(own(pane([0, y, -inner[2] / 2], [inner[0], 0, 0], [0, 0, inner[2]])), PAPER, light);
            wall(product(front, pane([wide / 2, 0, 0], [wide, 0, 0], [0, high, 0])), dark, light);
            // leaves follow the cover, each a little later
            const leaves = [0.16, 0.3, 0.44].map(late => soft(part(open, late, late + 0.5)));
            const sheets = leaves.map((turned, i) => hinge(turned * Math.PI * 0.985, t / 2 - 1.2 - i * 0.8));
            if (open > 0) sheets.forEach((m, i) => { if (leaves[i] > 0) wall(product(m, pane([(wide - 9) / 2, 0, 0], [wide - 9, 0, 0], [0, high - 18, 0])), PAPER, light); });
            gl.disable(gl.POLYGON_OFFSET_FILL);
            gl.depthMask(false);
            const mine = shelf && plan ? plan.books.findIndex(b => b.key === flight.key) : -1;
            if (mine >= 0 && open < 0.5) {
                faces(true);
                gl.bindTexture(gl.TEXTURE_2D, shelf.words);
                gl.bindBuffer(gl.ARRAY_BUFFER, shelf.corners);
                gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
                gl.uniformMatrix4fv(sheet.model, false, own(pane([0, 0, t * 0.1 + 1], [t, 0, 0], [0, high, 0])));
                gl.uniform4f(sheet.tone, 1, 1, 1, light);
                gl.drawArrays(gl.TRIANGLES, mine * 6, 6);
            }
            if (open < 0.5) {
                faces(true);
                gl.bindBuffer(gl.ARRAY_BUFFER, quad);
                gl.vertexAttribPointer(0, 4, gl.FLOAT, false, 0, 0);
                gl.bindTexture(gl.TEXTURE_2D, body.title);
                wall(product(front, pane([wide / 2, -high * 0.2, 1.5], [wide, 0, 0], [0, high * 0.4, 0])), [1, 1, 1], light);
            }
            dotted(body.buffer);
            draw(body.places.ruecken, frame, light, 1.8);
            draw(body.places.schnitt, frame, light * 0.9, 1.6);
            draw(body.places.rueckseite, own(posed(-t / 2, 0, 0, TAU / 4)), light * 0.8, 1.7);
            draw(open < 0.5 ? body.places.deckel : body.places.rueckseite, front, light, 1.8);
            if (open > 0) {
                const last = leaves[2] < 1 ? 1 : 0.6;
                sheets.forEach((m, i) => { if (leaves[i] > 0 && leaves[i] < 1) draw(body.places.blatt, m, light, 1.6); });
                draw(body.places.blatt, hinge(0, t / 2 - 3), light * 0.8 * last, 1.6);
            }
            gl.depthMask(true);
        }
    }

    function frame(now) {
        request = 0;
        if (!canvas || document.hidden) return void (last = 0);
        fit();
        if (!width) return;
        const passed = last ? now - last : 1000 / 60;
        // a weak card gets fewer pixels
        slow = passed > 26 && passed < 400 ? slow + 1 : Math.max(0, slow - 1);
        if (slow > 24 && density > 1) { slow = 0; size1(); }
        const moving = advance(Math.min(0.05, passed / 1000));
        if (!canvas) return;
        if (fresh) { fresh = false; bind(); }
        paint();
        // tells a test that the picture stands
        canvas.toggleAttribute('data-ruht', !moving);
        if (moving) {
            last = now;
            request = requestAnimationFrame(frame);
        } else last = 0;
    }
    const wake = () => { if (canvas) request ||= requestAnimationFrame(frame); };

    let coarse = false;
    const size1 = () => { coarse = true; width = 0; fit(); };
    function fit() {
        const [w, h] = [innerWidth, innerHeight];
        if (w === width && h === height) return;
        [width, height] = [w, h];
        density = coarse ? 1 : Math.min(2, devicePixelRatio || 1);
        [canvas.width, canvas.height] = [Math.round(w * density), Math.round(h * density)];
        fresh = true;
    }

    /* ---------- what the page says ---------- */
    function read() {
        const nextBox = main.querySelector('.regal');
        const nextBook = main.querySelector('.buch');
        if (!nextBox && !nextBook) {
            book.read(null);
            // a book in the air waits for its page
            if (flight?.out) return true;
            return leave();
        }
        if (!canvas && !begin()) {
            nextBox?.setAttribute('data-ohne', '');
            book.read(nextBook);
            book.hide(false);
            return true;
        }
        fit();
        if (nextBox) {
            const came = box !== nextBox;
            const from = book.there ? book.key : null;
            const title = book.name;
            book.read(null);
            known = '';
            drop(rest);
            rest = null;
            box = nextBox;
            if (flight?.out && came) { drop(flight.body); flight = null; }
            furnish(false);
            if (came) {
                [near, said] = [null, ''];
                [glow, lean] = [still() ? 1 : glow, [0, 0]];
                const place = plan?.books.find(b => b.key === from);
                if (place && !still()) {
                    fly(place, { way: 'heim', key: place.key, name: title });
                    for (const b of plan.books) b.light = 0;
                    glow = 0;
                }
                // back at the book one came from
                if (from) links().find(a => a.dataset.buch === from)?.focus({ preventScroll: true });
            }
            describe();
        } else {
            const first = !book.there;
            book.read(nextBook);
            if (book.there) {
                bind();
                if (first && !flight && !still() && outside !== book.key && !book.seen) fly(null, { way: 'kurz', key: book.key, name: book.name });
                else if (first && !flight) { outside = book.key; book.hide(false); }
                if (first && flight) book.hide(true);
                if (still() && flight) land();
            }
        }
        wake();
        return true;
    }

    /* ---------- hand and keys on the shelf ---------- */
    const bookOf = target => target instanceof Element ? target.closest('.regal a[data-buch]') : null;
    on(main, 'pointerover', event => { if (event.pointerType !== 'touch') { const a = bookOf(event.target); if (a) point(a.dataset.buch); } });
    on(main, 'pointerout', event => { const a = bookOf(event.target); if (a && !bookOf(event.relatedTarget)) point(null); });
    on(main, 'focusin', event => { const a = bookOf(event.target); if (a?.matches(':focus-visible')) point(a.dataset.buch); });
    on(main, 'focusout', event => { if (bookOf(event.target) && !bookOf(event.relatedTarget)) point(null); });
    on(window, 'pointermove', event => {
        if (!plan || event.pointerType === 'touch' || still()) return;
        lean = [(event.clientX / innerWidth - 0.5) * 130, (event.clientY / innerHeight - 0.5) * 70];
        wake();
    }, { passive: true });
    // the link itself opens the page; the book leaves its place meanwhile
    on(main, 'click', event => {
        const a = bookOf(event.target);
        if (!a || !plan || still() || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey || event.button) return;
        if (flight) return;
        const place = plan.books.find(b => b.key === a.dataset.buch);
        if (place) fly(place, { way: 'flug', key: place.key, name: place.name });
    });
    // whatever one does during the flight ends it
    let begun = 0;
    on(window, 'click', event => {
        if (!flight?.out || event.timeStamp - begun < 30) return;
        if (flight.at < 0.02 && flight.way === 'flug') { begun = event.timeStamp; return; }
        event.preventDefault();
        event.stopPropagation();
        skip();
    }, { capture: true });
    on(window, 'keydown', event => {
        if (event.defaultPrevented) return;
        if (flight?.out) {
            if (event.key === 'Escape' || event.key.startsWith('Arrow') || event.key === 'Enter' || event.key === ' ') {
                event.preventDefault();
                event.stopImmediatePropagation();
                skip();
            }
            return;
        }
        if (!plan || !box?.isConnected || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
        if (document.querySelector('.mud-dialog, dialog[open], .menu[open]')) return;
        const { target, key } = event;
        const a = bookOf(target);
        if (!a && target !== document.body && target !== main) return;
        const all = links();
        const at = all.indexOf(a);
        const here = plan.books[at];
        const beside = way => {
            const row = plan.books.map((b, i) => [b, i]).filter(([b]) => b.row === here.row + way);
            return row.length ? row.sort((p, q) => Math.abs(p[0].x - here.x) - Math.abs(q[0].x - here.x))[0][1] : at;
        };
        const next = !a ? (key.startsWith('Arrow') ? 0 : null)
            : { ArrowRight: at + 1, ArrowLeft: at - 1, ArrowDown: beside(1), ArrowUp: beside(-1), Home: 0, End: all.length - 1 }[key] ?? null;
        if (next === null) return;
        event.preventDefault();
        all[clamp(next, 0, all.length - 1)]?.focus({ preventScroll: true });
        point(all[clamp(next, 0, all.length - 1)]?.dataset.buch ?? null);
    }, { capture: true });
    on(document, 'visibilitychange', () => { if (!document.hidden) wake(); });
    on(window, 'scroll', wake, { passive: true });
    const resized = new ResizeObserver(() => { if (canvas && (box?.isConnected || book.there)) read(); });
    resized.observe(main);
    document.fonts?.load(`700 40px ${LETTERS}`).then(() => { if (plan && gl) { furnish(true); wake(); } }, () => { });

    function leave() {
        if (!canvas) return false;
        cancelAnimationFrame(request);
        request = 0;
        gl?.getExtension('WEBGL_lose_context')?.loseContext();
        canvas.remove();
        [canvas, gl, shelf, rest, plan, box, near, flight, outside] = [null, null, null, null, null, null, null, null, null];
        [told, known, width, height, glow] = ['', '', 0, 0, 0];
        return false;
    }

    return {
        read,
        /** True while a page of the library is on show. */
        get there() { return !!canvas || book.there; },
        end() {
            end.abort();
            resized.disconnect();
            leave();
            book.end();
        },
    };
}
