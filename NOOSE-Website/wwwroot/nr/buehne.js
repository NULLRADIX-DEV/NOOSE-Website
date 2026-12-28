// The stage: reads data-szene from the page and drives swarm, labels, full screen view, heading and clock.
import { schwarm } from './schwarm.js';
import { sceneFor, spots } from './faden.js';
import { picture } from './vorschau.js';
import { uhr } from './uhr.js';
import * as lage from './lage-bilder.js';
import { BILDER } from './analyse-bilder.js';
import { DIENST } from './dienst-bilder.js';
import { PERSONAL } from './personal-bilder.js';
import { PRUEFUNG } from './pruef-bilder.js';
import { SUCHE } from './such-bilder.js';
import { FIBI } from './fibi-bilder.js';
import { GELD } from './geld-bilder.js';
import { LEITUNG } from './leitung-bilder.js';
import { NACHSCHLAGEN } from './nachschlage-bilder.js';
import { VERWALTUNG } from './verwaltung-bilder.js';
import { EIGENES } from './eigenes-bilder.js';
import { EINSTELLUNG } from './pult-bilder.js';
import { network } from './netz.js';
import { chamber } from './kammer.js';
import { kennzeichne, markierer } from './marken.js';
import { library } from './buecherei.js';

const KNOT = '{"kind":"knoten"}';
// room between a label and the edge of the screen
const EDGE = 8;
const GLYPHS = 'ABCDEFGHKLMNPRSTUVXYZ0123456789/+()il1!|';

// same origin paths only
const local = address => typeof address === 'string' && /^\/(?![/\\])[^\u0000-\u001f\u007f]*$/.test(address) ? address : null;
const rowKey = row => row.getAttribute('data-id') ?? row.getAttribute('href');

// cube parsed once
let inventory = ['', [], []];
function stock(json) {
    if (inventory[0] !== json) {
        const cells = JSON.parse(json);
        inventory = [json, lage.akten(cells), cells];
    }
    const [, records, cells] = inventory;
    // records, not particles
    const count = (key, id) => lage.zahl(cells.reduce((sum, c) => c[key] === id ? sum + (c.echt ?? c.zahl) : sum, 0));
    return { records, count };
}

// labels say true figures
const relabel = ([shape, name, texts], label) => [shape, name, texts.map(label)];
const STATISTICS = {
    bestand: (s, at) => {
        const { records, count } = stock(at.cube);
        const groups = lage.ORDNUNGEN[s.ordnung].gruppen;
        return relabel(lage.bestand(records, s.ordnung, s.hell), (t, i) => ({ ...t, value: count(s.ordnung, groups[i][0]) }));
    },
    pflege: (s, at) => {
        const { records, count } = stock(at.cube);
        return relabel(lage.pflege(records, s.current), t => ({ ...t, value: count('alter', String(s.current < 0 ? 2 : s.current)) }));
    },
    verlauf: s => relabel(lage.verlauf(s.reihen, s.current), t => t.side === 'r wert gross' ? { ...t, value: String(s.reihen[s.current].stand) } : t),
    puls: (s, at) => {
        const day = at.day ?? s.tag;
        return relabel(lage.puls(s.werte, day, s.daten[day]), t => ({ ...t, value: lage.zahl(s.echt[day]) }));
    },
    glas: (s, at) => {
        const total = s.current < 0 ? s.echt.reduce((a, b) => a + b, 0) : s.echt[s.current];
        const text = s.current < 0 ? (total === 1 ? 'offener Antrag' : 'offene Anträge') : s.antraege[s.current][0];
        return relabel(lage.glas(s.antraege, s.current), t => ({ ...t, value: lage.zahl(total), text }));
    },
    ring: s => relabel(lage.ring(s.massnahmen, s.current), t => s.current < 0 && t.value === '1' ? { ...t, text: 'Maßnahme' } : t),
    netz: (s, at) => [at.shape ?? { kind: 'knoten' }, 'netz', []],
    ...BILDER,
    ...DIENST,
    ...PERSONAL,
    ...PRUEFUNG,
    ...SUCHE,
    ...FIBI,
    ...GELD,
    ...LEITUNG,
    ...NACHSCHLAGEN,
    ...VERWALTUNG,
    ...EIGENES,
    ...EINSTELLUNG,
};

function read(json) {
    const { kind, data = {}, labels = [] } = JSON.parse(json);
    return { shape: { ...data, kind, href: local(data.href), url: local(data.url) }, texts: labels };
}

// knots of a long path around the chosen entry
const WINDOW = 8;
function trail(chosen, dates) {
    const from = Math.max(0, Math.min(chosen - WINDOW / 2, dates.length - WINDOW));
    const shown = dates.slice(from, from + WINDOW);
    if (!shown.length) return { shape: { kind: 'frage' }, texts: [] };
    return {
        shape: { kind: 'weg', steps: shown.length, current: chosen - from, color: 'sage' },
        texts: shown.map((date, i) => ({ side: `neben still ${i % 2 ? 'u' : 'o'}`, text: i === chosen - from ? String(date) : String(date).replace(/ \d\d:\d\d$/, '') })),
    };
}

// anything the scripts cannot draw becomes the question mark
function resolve(json, at = { cube: '[]' }) {
    try {
        const { shape, texts } = read(json);
        if (shape.kind === 'pfad') return trail(shape.at ?? 0, JSON.parse(at.path ?? '[]'));
        if (shape.kind === 'statistik') {
            const [drawing, , names] = STATISTICS[shape.bild](shape, at);
            return { shape: drawing, texts: names };
        }
        if (shape.kind !== 'vorschau') sceneFor(shape, 100, 100);
        return { shape, texts };
    } catch {
        return { shape: { kind: 'frage' }, texts: [] };
    }
}

function label({ side = '', text = '', value, href, action }, [x, y], on) {
    const act = action === 'gross' ? action : null;
    const to = local(href);
    const element = document.createElement(act ? 'button' : to ? 'a' : 'span');
    element.className = `lab ${side}${on ? ' aktiv' : ''}`;
    [element.style.left, element.style.top] = [`${x}px`, `${y}px`];
    if (act) [element.type, element.dataset.do] = ['button', act];
    if (to) element.setAttribute('href', to);
    if (act || to) element.tabIndex = -1;
    // text only, never markup
    if (value) {
        const big = document.createElement('b');
        big.textContent = value;
        element.append(...(side.includes('wert') ? [big, text] : [text, big]));
    } else element.textContent = text;
    return element;
}

// names around the network stay on the stage and off each other, the chosen one goes first
function settle(names, from, to, middle, chosen) {
    const outside = ({ left, right }) => left < from || right > to;
    for (const name of names) {
        // no room beside its knot: above or below
        if (!outside(name.getBoundingClientRect())) continue;
        const up = parseFloat(name.style.top) < middle;
        name.className = name.className.replace(/ [lr](?= |$)/, up ? ' o' : ' u');
    }
    const kept = [];
    for (const name of [...names].sort((a, b) => (b === names[chosen]) - (a === names[chosen]))) {
        const { left, right, top, bottom } = name.getBoundingClientRect();
        if (left === right) continue;
        const by = right > to ? to - right : left < from ? from - left : 0;
        if (by) name.style.marginLeft = `${by}px`;
        const box = { left: left + by, right: right + by, top, bottom };
        if (kept.some(other => box.left < other.right && other.left < box.right && box.top < other.bottom && other.top < box.bottom))
            name.classList.add('still');
        else kept.push(box);
    }
}

/* ---------- a sheet that follows its text ---------- */
// words one sheet has room for
const SHEET = 620;
const words = element => element.textContent.replace(/\s+/g, ' ').trim();
// paragraphs, points and table rows in reading order
function parts(element) {
    if (element.matches('ul, ol')) return [...element.children].map(item => ({ element: item, text: words(item) }));
    const rows = element.matches('table, .ql-table-wrapper') ? [...element.querySelectorAll('tr')] : [];
    if (rows.length) return rows.map(row => ({ element: row, text: [...row.children].map(words).filter(Boolean).join(', ') }));
    return [{ element, text: words(element), head: element.matches('h1, h2, h3') }];
}
// a heading or a full sheet begins the next one
function sheets(root) {
    const all = [];
    for (const part of [...root.children].flatMap(parts)) {
        if (!part.text) continue;
        const last = all.at(-1);
        if (!last || (last.text.length && (part.head || last.long + part.text.length > SHEET)))
            all.push({ element: part.element, title: part.head ? part.text : last?.title ?? '', text: [], long: 0 });
        else if (part.head) last.title = part.text;
        if (part.head) continue;
        all.at(-1).text.push(part.text);
        all.at(-1).long += part.text.length;
    }
    return all;
}

// text only, never markup
function write(tag, text) {
    const element = document.createElement(tag);
    if (text) element.textContent = text;
    return element;
}

// a text with its names as links, whole words only
function linked(element, text, agents) {
    let rest = String(text);
    const known = [...agents].sort((a, b) => b[0].length - a[0].length);
    while (rest) {
        const [at, name, href] = known.map(([n, address]) => [find(rest, n), n, address]).filter(([i]) => i >= 0).sort((a, b) => a[0] - b[0])[0] ?? [-1];
        if (at < 0) break;
        const link = write('a', name);
        link.setAttribute('href', href);
        link.className = 'agent';
        element.append(rest.slice(0, at), link);
        rest = rest.slice(at + name.length);
    }
    element.append(rest);
    return element;
}
function find(text, name) {
    const letter = sign => sign !== undefined && /[\p{L}\p{N}]/u.test(sign);
    for (let at = text.indexOf(name); at >= 0; at = text.indexOf(name, at + 1))
        if (!letter(text[at - 1]) && !letter(text[at + name.length])) return at;
    return -1;
}

function summary(json) {
    let data = null;
    try {
        data = JSON.parse(json);
    } catch { /* no preview */ }
    if (!data) return [];
    const box = write('div');
    // names of agents lead to their files, sent only to who may open them
    const agents = Array.isArray(data.agents) ? data.agents.filter(([name, href]) => name && local(href)) : [];
    if (data.summary) box.append(linked(write('p'), data.summary, agents));
    if (data.more) {
        const more = linked(write('p'), data.more, agents);
        more.className = 'dazu';
        box.append(more);
    }
    if (data.hint) {
        const hint = write('p', data.hint);
        hint.className = 'hinweis';
        box.append(hint);
    }
    if (data.facts?.length) {
        const list = write('dl');
        for (const [name, value] of data.facts) {
            const pair = write('div');
            pair.append(write('dt', name), linked(write('dd'), value, agents));
            list.append(pair);
        }
        box.append(list);
    }
    return [box];
}

function stageFor(root, { modus, sichern } = {}) {
    // a heading inside a document may carry the same id
    const $ = id => [...root.querySelectorAll(`#${id}`)].find(e => !e.closest('.dokument-html, .google-import')) ?? null;
    const headed = id => main.querySelector(`#${CSS.escape(id)}`);
    const [stage, labels, number, main, gross] = ['buehne', 'labels', 'zahl-gross', 'inhalt', 'gross'].map($);
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const calm = () => root.classList.contains('calm');
    const phone = matchMedia('(max-width: 56rem)');
    const swarm = schwarm($('schwarm'), stage, calm);

    let [drawn, shown, wanted, gone] = [null, null, 0, false];
    // shown shape kind
    let asked = 'knoten';
    let [chapter, hovered, picked, pointed] = [null, null, null, -1];
    let [queued, scrolled, clock] = [0, 0, null];
    let [page, pending, listed, still] = [null, false, false, calm()];
    let [title, titleText, decoding, cover] = [null, '', 0, null];
    let [series, spot] = [[], 0];
    const net = network({ root, stage, labels, main, swarm, calm, phone });
    const room = chamber({ stage, labels, main, calm, phone });
    const marks = markierer(gross, { modus, sichern, geaendert: swarm.wake });
    kennzeichne();
    const books = library({ root, main, calm, phone });
    let told = '';
    // the sheets of the text on this page, read once
    let leaves = null;
    let typed = 0;
    // Enter pressed before its rows were there
    let waiting = null;

    /* ---------- picture ---------- */
    function place() {
        names();
        // the swarm leaves the names free
        swarm.frei([...labels.children].flatMap(name => {
            const { left, top, right, bottom, width } = name.getBoundingClientRect();
            return width && !drawn?.shape.net ? [[left, top, right, bottom]] : [];
        }));
    }

    function names() {
        if (!drawn) return;
        const { shape } = drawn;
        const { width, height, left: start } = stage.getBoundingClientRect();
        // the network names its records itself
        if (shape.net) return;
        // a drawing whose words depend on the room it has
        const [texts, where] = shape.worte && width ? shape.worte(width, height)
            : [shape.bild?.failed ? drawn.texts.filter(t => !t.action) : drawn.texts, null];
        if (!width || !texts.length) return void labels.replaceChildren();
        const places = where ?? (shape.orte ? shape.orte(width, height) : spots(shape, width, height));
        const narrow = shape.kind === 'netz' && phone.matches;
        labels.replaceChildren(...texts.map((text, i) => {
            const at = places[i] ?? [width / 2, height / 2];
            // no room left and right on phones
            const side = narrow ? text.side.replace(/ [lr]$/, at[1] < height / 2 ? ' o' : ' u') : text.side;
            return label({ ...text, side }, at, i === shape.current);
        }));
        if (shape.kind === 'netz') return void settle([...labels.children], Math.max(EDGE, start), innerWidth - EDGE, height / 2, shape.current);
        // a long name at the edge moves in instead of being cut
        const moves = [...labels.children].map(element => {
            const { left, right } = element.getBoundingClientRect();
            return left === right ? 0 : right > innerWidth - EDGE ? innerWidth - EDGE - right : left < EDGE ? EDGE - left : 0;
        });
        moves.forEach((by, i) => { if (by) labels.children[i].style.marginLeft = `${by}px`; });
    }

    function apply(shape, texts, snap = false) {
        const scene = swarm.show(shape, snap);
        drawn = { shape, texts, scene };
        stage.style.cursor = '';
        // fingers move the network, not the page
        stage.style.touchAction = shape.net ? 'none' : '';
        number.hidden = !scene?.ring;
        if (scene?.ring) {
            number.textContent = scene.count;
            const [x, y, radius] = scene.ring;
            [number.style.left, number.style.top, number.style.fontSize] = [`${x}px`, `${y}px`, `${radius * 0.85}px`];
            // a longer figure gets smaller and stays inside its ring
            const wide = number.offsetWidth;
            if (wide > radius * 1.55) number.style.fontSize = `${radius * 0.85 * radius * 1.55 / wide}px`;
        }
        place();
    }

    // statistics inputs
    function context() {
        const slider = main.querySelector('.regler');
        return { cube: main.querySelector('[data-bestand]')?.getAttribute('data-bestand') ?? '[]', day: slider ? +slider.value : null };
    }

    // the sheet at the reading line
    function leaf() {
        const text = main.querySelector('[data-mitlesen]')?.querySelector('.ql-editor, .dokument-html');
        leaves ??= text ? sheets(text) : [];
        if (!leaves.length) return { text: '' };
        const line = innerHeight * (phone.matches ? 0.62 : 0.45);
        let at = leaves.findLastIndex(sheet => sheet.element.getBoundingClientRect().top <= line);
        // the very bottom counts as the last one
        if (scrollY > 0 && innerHeight + scrollY >= document.documentElement.scrollHeight - 4) at = leaves.length - 1;
        at = Math.max(0, at);
        const { title, text: lines } = leaves[at];
        return at ? { title, meta: `Blatt ${at + 1} von ${leaves.length}`, text: lines.join('\n'), turned: at % 2 === 1 }
            : { text: [title, ...lines].filter(Boolean).join('\n') };
    }

    function show(element) {
        if (room.there) return;
        const json = element?.getAttribute('data-szene') ?? KNOT;
        const page = json.includes('"folgt"') ? leaf() : null;
        const at = net.there ? { net: net.read(), shape: net.shape } : json.includes('"statistik"') ? context()
            : json.includes('"pfad"') ? { path: main.querySelector('[data-pfad]')?.getAttribute('data-pfad') ?? '[]' } : undefined;
        const key = page ? `${json}\n${page.meta}\n${page.title}\n${page.text}` : at ? `${json}\n${at.day}\n${at.cube}\n${at.path}\n${at.net}` : json;
        if (key === shown || !stage.offsetWidth) return;
        shown = key;
        const token = ++wanted;
        const { shape, texts } = resolve(json, at);
        if (page) for (const [name, value] of Object.entries(page)) if (value) shape[name] = value;
        asked = shape.kind;
        if (shape.kind !== 'vorschau') return void apply(shape, texts);
        picture(shape, swarm.wake).then(bild => {
            if (token === wanted && !gone) apply({ ...shape, bild }, texts);
        });
    }

    // the chosen row's short version
    function preview(row) {
        const json = row?.getAttribute('data-vorschau') ?? '';
        if (json === told) return;
        told = json;
        $('vorschau')?.replaceChildren(...summary(json));
    }

    // the side list follows the chapter
    function mark(box) {
        for (const link of root.querySelectorAll('#register a[data-k]')) {
            if (link.dataset.k === box?.dataset.k) link.setAttribute('aria-current', 'page');
            else link.removeAttribute('aria-current');
        }
        markHeading();
    }

    // and the heading being read
    function markHeading() {
        const links = [...root.querySelectorAll('#register a[data-h]')];
        if (!links.length) return;
        const heads = links.map(link => headed(link.dataset.h));
        let at = 0;
        heads.forEach((head, i) => { if (head && head.getBoundingClientRect().top <= innerHeight * 0.45) at = i; });
        if (scrollY > 0 && innerHeight + scrollY >= document.documentElement.scrollHeight - 4) at = links.length - 1;
        links.forEach((link, i) => {
            if (i === at) link.setAttribute('aria-current', 'location');
            else link.removeAttribute('aria-current');
        });
    }

    // a list that says which search its rows answer
    const searched = () => main.querySelector('.zeilen[data-suche], .zeilen[data-geladen]');

    // opens a row once the rows belong to the field's text
    function answer() {
        if (!waiting) return;
        const { field, text } = waiting;
        const list = searched();
        const stale = !field.isConnected || document.activeElement !== field || field.value !== text;
        // a failed load ends the wait
        if (stale || list?.querySelector('[role="alert"]')) {
            waiting = null;
            return;
        }
        if (list && list.getAttribute('data-suche') !== text.trim()) return;
        waiting = null;
        const rows = [...main.querySelectorAll('.zeile[data-szene]')];
        (rows.find(row => rowKey(row) === picked) ?? rows[0])?.click();
    }

    function rest() {
        preview(null);
        if (shown === null) return;
        [shown, asked, drawn] = [null, 'knoten', null];
        wanted++;
        swarm.rest();
        labels.replaceChildren();
        swarm.frei([]);
        number.hidden = true;
    }

    /* ---------- what the page points at ---------- */
    function atChapter() {
        const all = [...main.querySelectorAll('.kapitel')];
        let at = all[0] ?? null;
        for (const box of all) if (box.getBoundingClientRect().top <= innerHeight * 0.45) at = box;
        // the very bottom counts as the last one
        if (scrollY > 0 && innerHeight + scrollY >= document.documentElement.scrollHeight - 4) at = all.at(-1) ?? null;
        return at;
    }

    // names that wrap at their widest keep their width, else the lines break anew under the pointer
    const measured = new WeakMap();
    function steady() {
        const names = [...main.querySelectorAll('.zeile .name, .eintrag .t, .gruppe .t')]
            .map(element => [element, `${element.clientWidth}\n${element.textContent}`])
            .filter(([element, state]) => measured.get(element) !== state);
        if (!names.length) return;
        main.classList.add('still', 'messen');
        for (const [element] of names) element.classList.remove('fest');
        const wraps = names.map(([element]) => element.offsetHeight > parseFloat(getComputedStyle(element).lineHeight) * 1.5);
        names.forEach(([element, state], i) => {
            element.classList.toggle('fest', wraps[i]);
            measured.set(element, state);
        });
        main.classList.remove('messen');
        // settled before it may move again
        void main.offsetHeight;
        main.classList.remove('still');
    }

    // the chosen row grows, its neighbours follow
    function select(row) {
        const all = [...main.querySelectorAll('.zeile')];
        const at = all.indexOf(row);
        all.forEach((other, i) => {
            other.classList.toggle('aktiv', i === at);
            other.style.setProperty('--n', [1, 0.42, 0.14][Math.abs(i - at)] ?? 0);
        });
        picked = rowKey(row);
        preview(row);
    }

    function release() {
        hovered?.classList.remove('aktiv');
        hovered = null;
    }

    function source() {
        const rows = [...main.querySelectorAll('.zeile[data-szene]')];
        listed = rows.length > 0;
        if (listed) {
            // a chapter of the page before
            chapter = null;
            const row = rows.find(r => rowKey(r) === picked) ?? rows[0];
            select(row);
            return row;
        }
        chapter = atChapter();
        if (hovered && !hovered.isConnected) hovered = null;
        preview(hovered ?? chapter);
        return hovered ?? (chapter?.hasAttribute('data-szene') ? chapter : null);
    }

    function touched(target) {
        const row = target.closest?.('.zeile[data-szene]');
        if (row) {
            select(row);
            return show(row);
        }
        const item = target.closest?.('[data-i][data-szene]');
        if (!item || !main.contains(item)) return;
        const box = item.closest('.kapitel');
        if (box && box !== chapter) return;
        if (hovered !== item) release();
        hovered = item;
        item.classList.add('aktiv');
        preview(item);
        show(item);
    }

    /* ---------- heading ---------- */
    // The real text stays invisible and keeps its room, the changing characters sit on the final letters.
    function uncover() {
        cancelAnimationFrame(decoding);
        cover?.();
        cover = null;
    }
    function decode(element) {
        uncover();
        const node = [...element.childNodes].find(n => n.nodeType === Node.TEXT_NODE && n.data.trim());
        if (calm() || !node) return;
        const base = element.getBoundingClientRect();
        const range = document.createRange();
        const layer = document.createElement('span');
        [layer.className, layer.ariaHidden] = ['schleier', 'true'];
        element.append(layer);
        // only glyphs that fit the gap, else they overlap
        const widths = [...GLYPHS].map(glyph => {
            const probe = document.createElement('span');
            probe.textContent = glyph;
            layer.append(probe);
            return [glyph, probe];
        }).map(([glyph, probe]) => [glyph, probe.getBoundingClientRect().width]);
        layer.replaceChildren();
        const fitting = slot => {
            const near = widths.filter(([, w]) => w <= slot * 1.06 && w >= slot * 0.6);
            return (near.length ? near : [[...widths].sort((a, b) => a[1] - b[1])[0]]).map(([glyph]) => glyph);
        };
        const cells = [...node.data].flatMap((char, i) => {
            if (/\s/.test(char)) return [];
            range.setStart(node, i);
            range.setEnd(node, i + 1);
            const box = range.getBoundingClientRect();
            const cell = document.createElement('span');
            cell.style.cssText = `left:${box.left - base.left}px;top:${box.top - base.top}px;width:${box.width}px;height:${box.height}px;line-height:${box.height}px`;
            layer.append(cell);
            return [{ cell, char, set: fitting(box.width) }];
        });
        element.classList.add('verschluesselt');
        cover = () => {
            layer.remove();
            element.classList.remove('verschluesselt');
        };
        const begin = performance.now();
        (function step(now) {
            const done = Math.min(1, (now - begin) / 520);
            cells.forEach(({ cell, char, set }, i) => { cell.textContent = i < done * cells.length ? char : set[Math.floor(Math.random() * set.length)]; });
            if (done < 1) decoding = requestAnimationFrame(step);
            else uncover();
        })(begin);
    }

    function heading() {
        const next = main.querySelector('h1');
        if (!pending || !next || (next === title && next.textContent === titleText)) return;
        [title, titleText, pending] = [next, next.textContent, false];
        decode(next);
    }

    /* ---------- clock ---------- */
    function stopClock() {
        clock?.end();
        clock?.button.removeAttribute('data-partikel');
        clock = null;
    }
    // without it the shell writes plain digits
    function watchClock() {
        const button = $('uhr');
        const wished = !!button && !phone.matches && !calm();
        if (clock && (!wished || clock.button !== button)) stopClock();
        if (!wished || clock) return;
        button.setAttribute('data-partikel', '');
        button.textContent = '';
        clock = { button, ...uhr(button, $('uhr-feld'), swarm, calm) };
    }

    /* ---------- page changes ---------- */
    function sync() {
        queued = 0;
        leaves = null;
        const query = new URLSearchParams(location.search);
        const next = [location.pathname, query.get('tab'), query.get('dok')].join();
        if (next !== page) {
            release();
            if (page !== null && drawn && !calm()) swarm.hit(listed ? 1 : 0.55);
            [page, pending, waiting] = [next, true, null];
            if (gross.open) gross.close();
        }
        if (still !== calm()) {
            still = calm();
            uncover();
            swarm.wake();
        }
        watchClock();
        steady();
        mark(atChapter());
        net.read();
        // the evidence room draws itself
        const inRoom = room.read();
        books.read();
        if (stage.offsetWidth && inRoom) {
            rest();
            heading();
        } else if (stage.offsetWidth) {
            show(source());
            heading();
        } else rest();
        answer();
    }
    const schedule = () => { queued ||= requestAnimationFrame(sync); };

    /* ---------- full screen ---------- */
    // a row may name a picture its sheet does not show
    function photo(element) {
        const url = local(element.getAttribute('data-gross'));
        return url ? { kind: 'vorschau', url, title: element.querySelector('.name')?.textContent } : resolve(element.getAttribute('data-szene')).shape;
    }
    function photos() {
        const found = new Map();
        for (const element of main.querySelectorAll('[data-szene]')) {
            const shape = photo(element);
            if (shape.kind === 'vorschau' && !shape.papier && shape.url) found.set(shape.url, shape);
        }
        return [...found.values()];
    }
    function showLarge() {
        const { url, title: name, note } = series[spot];
        const image = new Image();
        image.alt = name ?? 'Foto';
        image.onerror = () => { $('gross-zeile').textContent = 'Bild nicht verfügbar'; };
        image.src = url;
        $('gross-bild').replaceChildren(image);
        marks.zeige(series[spot], image);
        [$('gross-titel').textContent, $('gross-zeile').textContent] = [name ?? 'Foto', note ?? ''];
        $('gross-vor').hidden = $('gross-nach').hidden = series.length < 2;
        [$('gross-vor').disabled, $('gross-nach').disabled] = [spot === 0, spot === series.length - 1];
    }
    function openLarge(shape) {
        if (shape?.kind !== 'vorschau' || !shape.url || shape.bild?.failed) return;
        series = photos();
        spot = series.findIndex(p => p.url === shape.url);
        if (spot < 0) [series, spot] = [[shape], 0];
        large();
    }
    function large() {
        showLarge();
        gross.showModal();
        $('gross-zu').focus();
    }
    const step = by => {
        if (marks.zeichnet() || !series[spot + by]) return;
        spot += by;
        showLarge();
    };
    on($('gross-vor'), 'click', () => step(-1));
    on($('gross-nach'), 'click', () => step(1));
    on($('gross-zu'), 'click', () => gross.close());
    on($('gross-bild'), 'click', () => { if (!marks.zeichnet()) gross.close(); });
    on(gross, 'keydown', event => { if (!marks.taste(event)) step({ ArrowLeft: -1, ArrowRight: 1 }[event.key] ?? 0); });

    /* ---------- events of the page ---------- */
    on(root, 'pointerover', event => { if (event.pointerType !== 'touch') touched(event.target); });
    on(root, 'focusin', event => {
        if (event.target.matches(':focus-visible, input, textarea, select')) touched(event.target);
    });
    on(root, 'pointerout', event => {
        const inside = event.target.closest?.('.eintraege, .stufen, .faecher, .hausbaum');
        if (!inside || inside.contains(event.relatedTarget) || !hovered || event.pointerType === 'touch') return;
        // photos, sheets, names in the web and links in the preview stay, else the pointer never reaches them
        if (asked === 'vorschau' || asked === 'netz' || $('vorschau')?.querySelector('a')) return;
        release();
        show(source());
    });
    on(root, 'click', event => {
        const target = event.target;
        const jump = target.closest('#register a[data-k], #inhalt a[data-k], #register a[data-h]');
        if (jump && !(event.ctrlKey || event.metaKey || event.shiftKey)) {
            const box = jump.dataset.h ? headed(jump.dataset.h)
                : main.querySelector(`.kapitel[data-k="${CSS.escape(jump.dataset.k)}"]`);
            // scroll without a history entry
            if (box) {
                event.preventDefault();
                box.scrollIntoView({ behavior: calm() ? 'instant' : 'smooth' });
            }
            return;
        }
        if (target.closest('[data-do="gross"]')) return openLarge(drawn?.shape);
        const opener = target.closest('[data-gross][data-szene]');
        if (opener) return openLarge(photo(opener));
        // a picture inside a text
        const image = target.closest('.lesen .dokument-html img');
        if (image && !image.closest('a')) {
            const all = [...main.querySelectorAll('.lesen .dokument-html img')].filter(other => !other.closest('a'));
            series = all.map(other => ({ kind: 'vorschau', url: other.src, title: other.closest('figure')?.querySelector('figcaption')?.textContent || other.alt || 'Bild' }));
            spot = all.indexOf(image);
            return large();
        }
        touched(target);
    });
    // the sheet waits for a pause in the typing
    on(root, 'input', event => {
        if (!event.target.closest?.('[data-mitlesen]')) return;
        clearTimeout(typed);
        typed = setTimeout(schedule, 400);
    });
    /* ---------- the day slider ---------- */
    // no round trip, and the words of the days are read once
    let days = ['', []];
    on(root, 'input', event => {
        const slider = event.target.closest?.('.regler');
        const box = slider?.closest('.kapitel');
        const json = slider?.dataset.tage ?? '[]';
        if (days[0] !== json) days = [json, JSON.parse(json)];
        const [count, line, day] = days[1][+slider?.value] ?? [];
        if (!box || line === undefined) return;
        const text = box.querySelector('.tageswert');
        // keep the nodes
        text.querySelector('b').firstChild.data = count;
        text.querySelector('span').firstChild.data = line;
        slider.setAttribute('aria-valuetext', day);
        show(box);
    });

    /* ---------- keys in lists ---------- */
    on(window, 'keydown', event => {
        if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return;
        if (gross.open || document.querySelector('.mud-dialog')) return;
        const { target, key } = event;
        if (event.shiftKey) return;
        const search = target.id === 'q';
        // on a row the link does it
        if (key === 'Enter') {
            if (!search || !(listed || searched())) return;
            event.preventDefault();
            waiting = { field: target, text: target.value };
            return answer();
        }
        if (!listed) return;
        const inList = !!target.closest?.('.zeilen');
        // a field that asks on Enter only: down into the hits, back with Escape
        const asks = main.querySelector('[data-suchfeld]');
        const asking = !!asks && target === asks;
        if (!search && !asking && !inList && target !== document.body && target !== main) return;
        const rows = [...main.querySelectorAll('.zeile[data-szene]')];
        const at = rows.findIndex(row => rowKey(row) === picked);
        if (asks && inList && (key === 'Escape' || (key === 'ArrowUp' && at === 0))) {
            event.preventDefault();
            asks.focus();
            return;
        }
        if (asking && key !== 'ArrowDown') return;
        // the field keeps its caret keys, the page its ends
        const to = {
            ArrowDown: asking ? Math.max(0, at) : at + 1,
            ArrowUp: at - 1,
            ArrowRight: search ? null : at + 1,
            ArrowLeft: search ? null : at - 1,
            Home: inList ? 0 : null,
            End: inList ? rows.length - 1 : null,
        }[key] ?? null;
        const row = to === null ? null : rows[Math.max(0, Math.min(rows.length - 1, to))];
        if (!row) return;
        event.preventDefault();
        if (!search) row.focus({ preventScroll: true });
        select(row);
        show(row);
        row.scrollIntoView({ block: 'nearest', behavior: calm() ? 'instant' : 'smooth' });
    });

    // new text or leaving the field drops the wait
    for (const type of ['input', 'focusout']) {
        on(root, type, event => { if (event.target === waiting?.field) waiting = null; });
    }

    on(window, 'scroll', () => {
        scrolled ||= requestAnimationFrame(() => {
            scrolled = 0;
            if (!listed) mark(atChapter());
            if (!stage.offsetWidth) return;
            if (listed) {
                // without a mouse, scrolling picks the row
                if (!matchMedia('(hover: none), (max-width: 56rem)').matches) return;
                const row = scrollY < 8 ? main.querySelector('.zeile[data-szene]')
                    : [...main.querySelectorAll('.zeile[data-szene]')].find(r => r.getBoundingClientRect().bottom > innerHeight * 0.5);
                if (!row) return;
                select(row);
                return show(row);
            }
            if (atChapter() === chapter) {
                if (drawn?.shape.folgt && !hovered) show(chapter);
                return;
            }
            release();
            show(source());
        });
    }, { passive: true });

    /* ---------- events of the stage ---------- */
    const inStage = event => {
        const box = stage.getBoundingClientRect();
        return [event.clientX - box.left, event.clientY - box.top, box.width, box.height];
    };
    // the exact figure under the pointer
    let tip = null;
    function hint(found) {
        tip?.remove();
        tip = null;
        if (!found) return;
        const [x, y, value, text] = found;
        tip = label({ side: 'o wert tipp', value, text }, [x, y]);
        labels.append(tip);
        const { left, right } = tip.getBoundingClientRect();
        const by = right > innerWidth - EDGE ? innerWidth - EDGE - right : left < EDGE ? EDGE - left : 0;
        if (by) tip.style.marginLeft = `${by}px`;
    }
    // the same events as on the row, so text and picture agree
    function point(i) {
        if (i === pointed) return;
        const at = i >= 0 ? i : pointed;
        const row = (chapter ?? main).querySelector(`[data-i="${at}"]`);
        pointed = i;
        row?.dispatchEvent(new PointerEvent(i >= 0 ? 'pointerover' : 'pointerout', { bubbles: true }));
    }
    on(stage, 'pointermove', event => {
        const shape = drawn?.shape;
        if (!shape?.tag && !shape?.treffer && !shape?.zeiger && shape?.kind !== 'vorschau') return;
        const [x, y, w, h] = inStage(event);
        if (shape.tag) {
            const slider = main.querySelector('.regler');
            const day = shape.tag(x, w);
            if (slider && +slider.value !== day) {
                slider.value = day;
                slider.dispatchEvent(new Event('input', { bubbles: true }));
            }
        }
        if (shape.kind === 'vorschau') {
            const inside = drawn.scene?.innen(x, y);
            stage.style.cursor = !inside ? '' : shape.href ? 'pointer' : shape.url && !shape.bild?.failed ? 'zoom-in' : '';
        }
        if (shape.treffer) {
            const hit = shape.treffer(x, y, w, h);
            stage.style.cursor = hit >= 0 ? 'pointer' : '';
            point(hit);
        }
        // the row may have changed the picture
        if (drawn.shape.zeiger) hint(drawn.shape.zeiger(x, y, w, h));
    }, { passive: true });
    on(stage, 'pointerleave', () => {
        hint(null);
        point(-1);
    });
    on(stage, 'click', event => {
        const [x, y, w, h] = inStage(event);
        const shape = drawn?.shape;
        if (shape?.net || room.there) return;
        if (shape?.kind === 'vorschau' && drawn.scene?.innen(x, y)) {
            if (!shape.papier) return openLarge(shape);
            if (shape.href) return window.Blazor ? window.Blazor.navigateTo(shape.href) : location.assign(shape.href);
        }
        const hit = shape?.treffer?.(x, y, w, h) ?? -1;
        if (hit >= 0 && event.pointerType !== 'touch') (chapter ?? main).querySelector(`[data-i="${hit}"]`)?.click();
        else if (!calm()) swarm.stoss(event.clientX, event.clientY);
    });

    // cell updates of the heading are ours
    const observer = new MutationObserver(changes => {
        if (changes.some(c => !c.target.closest?.('.schleier'))) schedule();
    });
    observer.observe(main, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-szene', 'data-vorschau', 'data-suche', 'data-bestand', 'data-netz', 'data-kammer', 'data-stand', 'data-buch', 'data-p', 'data-treffer'] });
    // chapter names may arrive later
    const side = $('register');
    if (side) observer.observe(side, { childList: true, subtree: true });
    observer.observe(root, { attributes: true, attributeFilter: ['class', 'data-breit', 'data-gross', 'data-view'] });
    const resized = new ResizeObserver(() => {
        if (drawn && stage.offsetWidth) apply(drawn.shape, drawn.texts);
        else schedule();
    });
    resized.observe(stage);
    on(phone, 'change', schedule);
    on(window, 'resize', schedule);
    on(window, 'popstate', schedule);
    schedule();

    return {
        dispose() {
            if (gone) return;
            gone = true;
            end.abort();
            observer.disconnect();
            resized.disconnect();
            clearTimeout(typed);
            cancelAnimationFrame(queued);
            cancelAnimationFrame(scrolled);
            net.end();
            room.end();
            marks.ende();
            books.end();
            uncover();
            if (gross.open) gross.close();
            stopClock();
            swarm.end();
            labels.replaceChildren();
            preview(null);
        },
    };
}

let running = null;
/** Exactly one stage, swarm and clock per tab. */
export function start(helper, modus) {
    running?.dispose();
    // dialogs carry the scope class too
    const root = document.getElementById('buehne')?.closest('.nr');
    running = root ? stageFor(root, { modus, sichern: (photo, marks, ratio) => helper.invokeMethodAsync('SaveMarksAsync', photo.foto, photo.stand ?? null, ratio, marks) }) : { dispose() { } };
    return running;
}
