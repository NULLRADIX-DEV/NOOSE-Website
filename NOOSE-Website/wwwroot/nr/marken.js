// Marks on a photo: circle, arrow and rectangle out of round white dots, and the tools that draw them.
// Points are shares of the picture from 0 to 1; the picture itself is never touched.
const TAU = Math.PI * 2;
export const HOECHSTENS = 20;
const TEXTLAENGE = 60;
const NAMEN = { kreis: 'Kreis', pfeil: 'Pfeil', rechteck: 'Rechteck' };
// smallest extent, as the server checks it
const KLEINST = 0.012;
const SCHRITT = 0.01;
const HIDDEN = 'nr-ohne-marken';

const clamp = (value, low, high) => Math.min(high, Math.max(low, value));
const mix = (a, b, t) => a + (b - a) * t;

/* ---------- geometry ---------- */

// The dots of one mark in a picture of w by h; PhotoMarkGeometry.cs places them the same way.
export function punkte({ art, punkte: [ax, ay, bx, by] }, w, h, gap) {
    const [x1, y1, x2, y2] = [ax * w, ay * h, bx * w, by * h];
    const dots = [];
    if (art === 'rechteck') {
        const corners = [[x1, y1], [x2, y1], [x2, y2], [x1, y2]];
        corners.forEach(([x, y], i) => {
            const [nx, ny] = corners[(i + 1) % 4];
            const count = Math.max(1, Math.round(Math.hypot(nx - x, ny - y) / gap));
            for (let k = 0; k < count; k++) dots.push([mix(x, nx, k / count), mix(y, ny, k / count)]);
        });
        return dots;
    }
    if (art === 'kreis') {
        const [cx, cy, rx, ry] = [(x1 + x2) / 2, (y1 + y2) / 2, (x2 - x1) / 2, (y2 - y1) / 2];
        const at = angle => [cx + Math.cos(angle) * rx, cy + Math.sin(angle) * ry];
        // equal ways, not equal angles
        const steps = 360;
        const ways = [0];
        for (let i = 1; i <= steps; i++) {
            const [a, b] = [at(TAU * (i - 1) / steps), at(TAU * i / steps)];
            ways.push(ways[i - 1] + Math.hypot(b[0] - a[0], b[1] - a[1]));
        }
        const count = Math.max(8, Math.round(ways[steps] / gap));
        for (let k = 0, i = 0; k < count; k++) {
            const way = ways[steps] * k / count;
            while (ways[i + 1] < way) i++;
            const share = (way - ways[i]) / ((ways[i + 1] - ways[i]) || 1);
            dots.push(at(TAU * (i + share) / steps));
        }
        return dots;
    }
    const long = Math.hypot(x2 - x1, y2 - y1);
    const count = Math.max(2, Math.round(long / gap));
    for (let k = 0; k <= count; k++) dots.push([mix(x1, x2, k / count), mix(y1, y2, k / count)]);
    const back = Math.atan2(y1 - y2, x1 - x2);
    const head = Math.min(long * 0.5, gap * 5);
    const barbs = Math.max(2, Math.round(head / gap));
    for (const side of [-0.6, 0.6]) for (let k = 1; k <= barbs; k++) {
        dots.push([x2 + Math.cos(back + side) * head * k / barbs, y2 + Math.sin(back + side) * head * k / barbs]);
    }
    return dots;
}

const box = ([ax, ay, bx, by]) => [Math.min(ax, bx), Math.min(ay, by), Math.max(ax, bx), Math.max(ay, by)];

/** Moves a mark as a whole; it stops at the edge of the picture. */
export function verschoben(mark, dx, dy) {
    const [l, t, r, b] = box(mark.punkte);
    const [x, y] = [clamp(dx, -l, 1 - r), clamp(dy, -t, 1 - b)];
    return { ...mark, punkte: mark.punkte.map((value, i) => value + (i % 2 ? y : x)) };
}

/** Pulls one handle: an end of an arrow, or a corner, which never passes the one across. */
export function gezogen(mark, griff, x, y) {
    const [px, py] = [clamp(x, 0, 1), clamp(y, 0, 1)];
    const [ax, ay, bx, by] = mark.punkte;
    if (mark.art === 'pfeil') {
        const next = griff === 0 ? [px, py, bx, by] : [ax, ay, px, py];
        return Math.hypot(next[2] - next[0], next[3] - next[1]) < KLEINST * 2 ? mark : { ...mark, punkte: next };
    }
    const left = griff === 0 || griff === 3;
    const upper = griff < 2;
    return {
        ...mark, punkte: [
            left ? Math.min(px, bx - KLEINST) : ax, upper ? Math.min(py, by - KLEINST) : ay,
            left ? bx : Math.max(px, ax + KLEINST), upper ? by : Math.max(py, ay + KLEINST),
        ].map(value => clamp(value, 0, 1)),
    };
}

const griffe = ({ art, punkte: [ax, ay, bx, by] }) => art === 'pfeil' ? [[ax, ay], [bx, by]] : [[ax, ay], [bx, ay], [bx, by], [ax, by]];

/* ---------- shown or hidden, for this visit ---------- */

export function verborgen() {
    try {
        return sessionStorage.getItem(HIDDEN) === '1';
    } catch {
        return false;
    }
}
function verberge(hidden) {
    try {
        if (hidden) sessionStorage.setItem(HIDDEN, '1');
        else sessionStorage.removeItem(HIDDEN);
    } catch { /* private window */ }
    kennzeichne(hidden);
}
/** The small pictures of the lists follow a word on the page. */
export function kennzeichne(hidden = verborgen()) {
    document.documentElement.toggleAttribute('data-ohne-marken', hidden);
}

/* ---------- drawn onto the stage ---------- */

// words in rows that fit
function reihen(text, wide, measure) {
    const rows = [''];
    for (const word of String(text).split(/\s+/)) {
        const longer = rows.at(-1) ? `${rows.at(-1)} ${word}` : word;
        if (measure(longer) <= wide || !rows.at(-1)) rows[rows.length - 1] = longer;
        else rows.push(word);
    }
    return rows;
}

// below the mark, at the end of an arrow, inside the picture
function platz({ art, punkte: [ax, ay, bx, by] }, w, h, wide, high) {
    const down = art !== 'pfeil' || ay >= by;
    const [x, y] = art === 'pfeil' ? [ax * w, ay * h] : [(ax + bx) / 2 * w, by * h];
    const top = down ? y + 9 : y - 9 - high;
    const free = top + high > h - 3 ? (art === 'pfeil' ? y : ay * h) - 9 - high : top;
    return [clamp(x, wide / 2 + 4, Math.max(wide / 2 + 4, w - wide / 2 - 4)), clamp(free, 3, Math.max(3, h - high - 3))];
}

/** Draws the marks over a picture that fills x, y, w, h of a canvas; words stay in the part of it that is not cut away. */
export function malen(g, marks, x, y, w, h, light = 1, [l, t, r, d] = [x, y, x + w, y + h]) {
    if (!marks?.length || verborgen()) return;
    const [dot, gap] = [3.6, 8];
    g.save();
    g.globalAlpha = light;
    const dots = marks.flatMap(mark => punkte(mark, w, h, gap));
    for (const [colour, size] of [['rgba(12,12,13,0.85)', dot + 2.4], ['#fafafb', dot]]) {
        g.fillStyle = colour;
        g.beginPath();
        for (const [px, py] of dots) {
            g.moveTo(x + px + size / 2, y + py);
            g.arc(x + px, y + py, size / 2, 0, TAU);
        }
        g.fill();
    }
    g.font = '600 12px Inter, sans-serif';
    [g.textAlign, g.textBaseline, g.lineJoin] = ['center', 'top', 'round'];
    for (const mark of marks) if (mark.text) {
        const [ml, mt, mr, mb] = box(mark.punkte);
        if (x + mr * w < l || x + ml * w > r || y + mb * h < t || y + mt * h > d) continue;
        const rows = reihen(mark.text, Math.min(r - l - 16, 180), row => g.measureText(row).width);
        const wide = Math.max(...rows.map(row => g.measureText(row).width));
        const [px, py] = platz(mark, w, h, wide, rows.length * 15);
        const tx = clamp(x + px, l + wide / 2 + 8, r - wide / 2 - 8);
        const ty = clamp(y + py, t + 8, d - rows.length * 15 - 8);
        rows.forEach((row, i) => {
            [g.strokeStyle, g.lineWidth] = ['rgba(12,12,13,0.9)', 4];
            g.strokeText(row, tx, ty + i * 15);
            g.fillStyle = '#fafafb';
            g.fillText(row, tx, ty + i * 15);
        });
    }
    g.restore();
}

/** Prints once the photos of the page are there; a slow one does not hold it up for long. */
export async function drucken() {
    const photos = [...document.querySelectorAll('.druck-foto img')].map(photo => photo.decode().catch(() => { }));
    await Promise.race([Promise.all(photos), new Promise(done => setTimeout(done, 4000))]);
    window.print();
}

/* ---------- the full view ---------- */

const svg = (tag, attributes = {}) => {
    const element = document.createElementNS('http://www.w3.org/2000/svg', tag);
    for (const [name, value] of Object.entries(attributes)) element.setAttribute(name, value);
    return element;
};
// a dot is a line without length and round ends
const bahn = dots => dots.map(([x, y]) => `M${x.toFixed(1)} ${y.toFixed(1)}h.01`).join('');
const wortlaut = mark => `${NAMEN[mark.art]}${mark.text ? `, ${mark.text}` : ''}`;
const kopie = marks => marks.map(mark => ({ ...mark, punkte: [...mark.punkte] }));

/**
 * The layer over the large photo and its tools.
 * modus: 'ja' may save, 'probe' only tries, else the marks are only shown.
 * sichern: stores the marks of a photo, answers with marken and stand or with fehler.
 */
export function markierer(dialog, { modus = '', sichern, geaendert = () => { } }) {
    const $ = id => dialog.querySelector(`#${id}`);
    const [stelle, tools, start, eye, field, remove, back, save, quit, notice] =
        ['gross-bild', 'marken-werkzeug', 'marken-an', 'marken-aus', 'marke-text', 'marke-weg', 'marke-zurueck', 'marke-sichern', 'marke-abbruch', 'marken-hinweis'].map($);
    const end = new AbortController();
    const on = (target, type, handler) => target?.addEventListener(type, handler, { signal: end.signal });

    const layer = svg('svg', { class: 'marken' });
    let [shape, image] = [null, null];
    let [marks, chosen, tool, editing, busy] = [[], null, null, false, false];
    let [past, lastKey, lastAt] = [[], '', 0];
    let [drag, fresh] = [null, 0];
    const groups = new Map();

    const size = () => [image?.clientWidth || 1, image?.clientHeight || 1];
    const find = id => marks.find(mark => mark.id === id);
    const dirty = () => past.length > 0;
    const say = text => { if (notice) notice.textContent = text; };

    /* ---------- drawing the layer ---------- */

    function group(mark) {
        const known = groups.get(mark.id);
        if (known) return known;
        const g = svg('g', { 'data-marke': mark.id });
        g.append(svg('path', { class: 'fang' }), svg('path', { class: 'rand' }), svg('path', { class: 'licht' }), svg('text'));
        groups.set(mark.id, g);
        layer.append(g);
        return g;
    }

    function render() {
        const [w, h] = size();
        const [dot, gap] = w < 520 ? [4.2, 9] : [5.4, 11.5];
        layer.setAttribute('viewBox', `0 0 ${w} ${h}`);
        [layer.style.width, layer.style.height] = [`${w}px`, `${h}px`];
        layer.toggleAttribute('data-werkzeug', editing);
        layer.toggleAttribute('data-form', editing && !!tool);
        layer.toggleAttribute('hidden', !editing && (verborgen() || marks.length === 0));
        if (editing) layer.removeAttribute('role');
        else layer.setAttribute('role', 'img');
        layer.setAttribute('aria-label', editing ? 'Markierungen' : `Markiert: ${marks.map(wortlaut).join('; ')}`);
        for (const [id, g] of groups) if (!find(id)) {
            g.remove();
            groups.delete(id);
        }
        marks.forEach((mark, i) => {
            const g = group(mark);
            const active = editing && mark.id === chosen;
            const path = bahn(punkte(mark, w, h, gap));
            const [catcher, rim, lit, words] = g.children;
            const thick = dot + (active ? 1.4 : 0);
            rim.setAttribute('d', path);
            lit.setAttribute('d', path);
            rim.style.strokeWidth = thick + 3;
            lit.style.strokeWidth = thick;
            const [x1, y1, x2, y2] = mark.punkte.map((value, k) => value * (k % 2 ? h : w));
            catcher.setAttribute('d', mark.art === 'pfeil' ? `M${x1} ${y1}L${x2} ${y2}`
                : mark.art === 'rechteck' ? `M${x1} ${y1}H${x2}V${y2}H${x1}Z`
                    : `M${x1} ${(y1 + y2) / 2}a${(x2 - x1) / 2} ${(y2 - y1) / 2} 0 1 0 ${x2 - x1} 0a${(x2 - x1) / 2} ${(y2 - y1) / 2} 0 1 0 ${x1 - x2} 0Z`);
            label(words, mark, w, h);
            g.classList.toggle('gewaehlt', active);
            if (editing) {
                g.setAttribute('tabindex', '0');
                g.setAttribute('role', 'button');
                g.setAttribute('aria-pressed', active);
                g.setAttribute('aria-label', `${wortlaut(mark)}, ${i + 1} von ${marks.length}`);
            } else for (const name of ['tabindex', 'role', 'aria-pressed', 'aria-label']) g.removeAttribute(name);
        });
        handles(w, h);
        controls();
    }

    function label(words, mark, w, h) {
        words.replaceChildren();
        if (!mark.text) return;
        const probe = svg('tspan');
        words.append(probe);
        const rows = reihen(mark.text, Math.min(w - 12, 260), row => {
            probe.textContent = row;
            return probe.getComputedTextLength();
        });
        const wide = Math.max(...rows.map(row => { probe.textContent = row; return probe.getComputedTextLength(); }));
        const [x, y] = platz(mark, w, h, wide, rows.length * 18);
        words.replaceChildren(...rows.map((row, i) => {
            const span = svg('tspan', { x, y: y + 14 + i * 18 });
            span.textContent = row;
            return span;
        }));
    }

    function handles(w, h) {
        layer.querySelectorAll('.griff').forEach(handle => handle.remove());
        const mark = editing ? find(chosen) : null;
        if (!mark) return;
        griffe(mark).forEach(([x, y], i) => {
            const g = svg('g', { class: 'griff', 'data-griff': i, transform: `translate(${x * w} ${y * h})` });
            g.append(svg('circle', { r: 20, class: 'fang' }), svg('circle', { r: 6.5 }));
            layer.append(g);
        });
    }

    function controls() {
        const may = modus && shape?.foto && !shape.bild?.failed;
        dialog.toggleAttribute('data-markiert', editing);
        tools.hidden = !editing;
        start.hidden = editing || !may;
        eye.hidden = editing || marks.length === 0;
        eye.textContent = verborgen() ? 'Markierungen zeigen' : 'Markierungen ausblenden';
        for (const button of tools.querySelectorAll('[data-form]')) {
            button.setAttribute('aria-pressed', button.dataset.form === tool);
            button.disabled = marks.length >= HOECHSTENS;
        }
        const mark = find(chosen);
        field.disabled = remove.disabled = !mark;
        if (document.activeElement !== field) field.value = mark?.text ?? '';
        back.disabled = !dirty();
        save.hidden = modus === 'probe';
        save.disabled = busy || !dirty();
    }

    /* ---------- changing ---------- */

    // one step back per action, not per pixel
    function remember(key) {
        const now = performance.now();
        if (key !== lastKey || now - lastAt > 900) past.push({ marks: kopie(marks), chosen });
        [lastKey, lastAt] = [key, now];
        if (past.length > 100) past.shift();
    }
    function change(mark) {
        marks = marks.map(other => other.id === mark.id ? mark : other);
        render();
    }
    function choose(id, focus = false) {
        chosen = id;
        render();
        if (focus && id) groups.get(id)?.focus({ preventScroll: true });
    }
    const hint = () => marks.length >= HOECHSTENS ? `Mehr als ${HOECHSTENS} Markierungen gehen nicht.`
        : tool ? `Zieh auf dem Bild, wo ${{ kreis: 'der Kreis', pfeil: 'der Pfeil', rechteck: 'das Rechteck' }[tool]} hin soll.`
            : modus === 'probe' ? 'Hier kannst du es ausprobieren. Gespeichert wird nichts.' : 'Tipp eine Markierung an, um sie zu ändern.';

    function pick(form) {
        tool = form;
        chosen = null;
        say(hint());
        render();
    }
    function add(points) {
        const mark = { id: `neu${++fresh}`, art: tool, punkte: points, text: null };
        marks = [...marks, mark];
        chosen = mark.id;
        return mark;
    }
    function drop() {
        const at = marks.findIndex(mark => mark.id === chosen);
        if (at < 0) return;
        remember('weg');
        lastKey = '';
        marks = marks.filter(mark => mark.id !== chosen);
        choose((marks[at] ?? marks[at - 1])?.id ?? null, true);
        say(hint());
        if (!chosen) tools.querySelector('[data-form]')?.focus();
    }
    function undo() {
        const state = past.pop();
        if (!state) return;
        lastKey = '';
        marks = state.marks;
        chosen = find(state.chosen) ? state.chosen : null;
        say(hint());
        render();
    }

    /* ---------- the pointer ---------- */

    const share = event => {
        const { left, top, width, height } = layer.getBoundingClientRect();
        return [(event.clientX - left) / width, (event.clientY - top) / height];
    };
    on(layer, 'pointerdown', event => {
        if (!editing || busy || event.button > 0 || drag) return;
        event.preventDefault();
        if (document.activeElement === field) field.blur();
        const [x, y] = share(event);
        const handle = event.target.closest('[data-griff]');
        const id = event.target.closest('[data-marke]')?.getAttribute('data-marke');
        if (handle) drag = { kind: 'griff', griff: +handle.getAttribute('data-griff'), mark: find(chosen) };
        else if (id) {
            choose(id, true);
            drag = { kind: 'schieben', mark: find(id) };
        } else if (tool && marks.length < HOECHSTENS) drag = { kind: 'neu' };
        else return void choose(null);
        Object.assign(drag, { x, y, px: event.clientX, py: event.clientY, pointer: event.pointerId, moved: false });
        layer.setPointerCapture(event.pointerId);
    });
    on(layer, 'pointermove', event => {
        if (!drag || event.pointerId !== drag.pointer) return;
        // a tap trembles a little
        if (!drag.moved && Math.hypot(event.clientX - drag.px, event.clientY - drag.py) < 5) return;
        const [x, y] = share(event).map(value => clamp(value, 0, 1));
        if (!drag.moved) {
            drag.moved = true;
            lastKey = '';
            remember(drag.kind);
        }
        if (drag.kind === 'schieben') return change(verschoben(drag.mark, x - drag.x, y - drag.y));
        if (drag.kind === 'griff') return change(gezogen(drag.mark, drag.griff, x, y));
        const from = [clamp(drag.x, 0, 1), clamp(drag.y, 0, 1)];
        const points = tool === 'pfeil' ? [...from, x, y] : box([...from, x, y]);
        if (drag.id) change({ ...find(drag.id), punkte: points });
        else {
            drag.id = add(points).id;
            render();
        }
    });
    function lift(event) {
        if (!drag || event.pointerId !== drag.pointer) return;
        const { kind, moved, id } = drag;
        drag = null;
        lastKey = '';
        if (kind === 'neu' && !moved) return choose(null);
        const [w, h] = size();
        const mark = id && find(id);
        if (mark) {
            const [l, t, r, b] = box(mark.punkte);
            const small = mark.art === 'pfeil' ? Math.hypot((r - l) * w, (b - t) * h) < 16 : (r - l) * w < 12 || (b - t) * h < 12;
            if (small || event.type === 'pointercancel') return undo();
        }
        if (chosen) groups.get(chosen)?.focus({ preventScroll: true });
        say(marks.length >= HOECHSTENS ? hint() : '');
        render();
    }
    on(layer, 'pointerup', lift);
    on(layer, 'pointercancel', lift);
    on(layer, 'focusin', event => {
        const id = event.target.closest('[data-marke]')?.getAttribute('data-marke');
        if (editing && id && id !== chosen) choose(id);
    });

    /* ---------- the keys ---------- */

    const WAYS = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };
    /** True when the key belonged to the tools. */
    function taste(event) {
        if (!editing) return false;
        const { key, target } = event;
        if (key === 'Escape') {
            event.preventDefault();
            if (busy) return true;
            if (chosen) {
                choose(null);
                tools.querySelector('[data-form]')?.focus();
            } else if (dirty() && modus !== 'probe') {
                say('Noch nicht gespeichert.');
                save.focus();
            } else leave();
            return true;
        }
        if (target === field) return true;
        if ((event.ctrlKey || event.metaKey) && key.toLowerCase() === 'z') {
            event.preventDefault();
            undo();
            return true;
        }
        const mark = find(target.closest?.('[data-marke]')?.getAttribute('data-marke'));
        if (!mark || busy) return true;
        if (key === 'Delete' || key === 'Backspace') {
            event.preventDefault();
            drop();
        } else if (key === 'Enter') {
            event.preventDefault();
            field.focus();
        } else if (WAYS[key]) {
            event.preventDefault();
            const [dx, dy] = WAYS[key].map(way => way * SCHRITT);
            remember(`${event.shiftKey ? 'groesse' : 'lage'} ${mark.id}`);
            const [bx, by] = mark.punkte.slice(2);
            change(event.shiftKey ? gezogen(mark, mark.art === 'pfeil' ? 1 : 2, bx + dx, by + dy) : verschoben(mark, dx, dy));
        }
        return true;
    }

    /* ---------- in and out ---------- */

    function enter() {
        [editing, past, lastKey] = [true, [], ''];
        marks = kopie(marks);
        chosen = null;
        tool = marks.length ? null : 'kreis';
        say(hint());
        render();
        tools.querySelector('[data-form]')?.focus();
        geaendert();
    }
    function leave() {
        [editing, chosen, tool, past, busy, drag] = [false, null, null, [], false, null];
        marks = kopie(shape?.marken ?? []);
        say('');
        render();
        (start.hidden ? $('gross-zu') : start)?.focus();
        geaendert();
    }
    async function store() {
        if (busy || !dirty()) return;
        busy = true;
        say('Speichert …');
        controls();
        const [target, wide, high] = [shape, image.naturalWidth, image.naturalHeight];
        const sent = marks.map(({ id, art, punkte: points, text }) => ({ id: id.startsWith('neu') ? null : id, art, punkte: points, text: text?.trim() || null }));
        let answer;
        try {
            answer = await sichern(target, sent, wide / high);
        } catch {
            answer = { fehler: 'Das Speichern hat nicht geklappt.' };
        }
        busy = false;
        if (end.signal.aborted) return;
        if (answer.fehler) {
            say(answer.fehler);
            return controls();
        }
        [target.marken, target.stand] = [answer.marken ?? [], answer.stand];
        // the reader turned the page meanwhile
        if (target === shape) leave();
    }

    on(start, 'click', enter);
    on(eye, 'click', () => {
        verberge(!verborgen());
        render();
        geaendert();
    });
    on(tools, 'click', event => {
        const form = event.target.closest('[data-form]')?.dataset.form;
        if (!form || marks.length >= HOECHSTENS) return;
        // without a pointer the shape stands in the middle at once
        if (event.detail === 0) {
            tool = form;
            lastKey = '';
            remember('neu');
            const mark = add(form === 'pfeil' ? [0.35, 0.65, 0.5, 0.5] : [0.38, 0.38, 0.62, 0.62]);
            render();
            say('Liegt in der Mitte. Die Pfeiltasten schieben, mit Umschalt ändern sie die Größe.');
            return void groups.get(mark.id)?.focus({ preventScroll: true });
        }
        pick(tool === form ? null : form);
    });
    on(field, 'input', () => {
        const mark = find(chosen);
        if (!mark) return;
        remember(`text ${mark.id}`);
        change({ ...mark, text: field.value.slice(0, TEXTLAENGE) || null });
    });
    on(field, 'keydown', event => {
        if (event.key !== 'Enter') return;
        event.preventDefault();
        groups.get(chosen)?.focus({ preventScroll: true });
    });
    on(remove, 'click', drop);
    on(back, 'click', undo);
    on(save, 'click', store);
    on(quit, 'click', leave);
    // no way out over unsaved marks
    on(dialog, 'cancel', event => { if (editing) event.preventDefault(); });

    const resized = new ResizeObserver(() => { if (image?.isConnected) render(); });

    return {
        /** Another photo stands in the full view. */
        zeige(next, picture) {
            resized.disconnect();
            for (const g of groups.values()) g.remove();
            groups.clear();
            [shape, image] = [next, picture];
            [editing, chosen, tool, past, busy, drag] = [false, null, null, [], false, null];
            marks = kopie(shape.marken ?? []);
            stelle.append(layer);
            say('');
            resized.observe(image);
            on(image, 'load', render);
            render();
        },
        zeichnet: () => editing,
        taste,
        ende() {
            end.abort();
            resized.disconnect();
            layer.remove();
        },
    };
}
