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
import { DINGE } from './dinge-bild.js';
import { EINSTELLUNG } from './pult-bilder.js';
import { network } from './netz.js';
import { chamber } from './kammer.js';
import { kennzeichne, malen, markierer } from './marken.js';
import { decoder } from './titel.js';
import { library } from './buecherei.js';
import { vitrine } from './vitrine.js';

const KNOT = '{"kind":"knoten"}';
// label screen margin
const EDGE = 8;
// passing is not pointing
const LINGER = 220;

// same origin only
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

// keys that only pick
const PICKS = ['current', 'hell', 'offen', 'stunde', 'foto'];
/** True when two scenes are the same drawing with another part lit; only then a spot of it stands for a row. */
export function kin(one, other) {
    if (one === other) return true;
    try {
        const [a, b] = [one, other].map(json => JSON.parse(json));
        const [mine, theirs] = [a.data ?? {}, b.data ?? {}];
        return a.kind === b.kind && mine.bild === theirs.bild
            && Object.keys(mine).every(key => PICKS.includes(key) || !(key in theirs) || JSON.stringify(mine[key]) === JSON.stringify(theirs[key]));
    } catch {
        return false;
    }
}

// filtered lists count anew
function lights(json, i) {
    try {
        const { bild, hell, current = -1, von = 0 } = JSON.parse(json).data ?? {};
        return bild !== 'dinge' || !!hell || current < 0 || current + von === i;
    } catch {
        return false;
    }
}

// labels stay truthful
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
    ...DINGE,
};

function read(json) {
    const { kind, data = {}, labels = [] } = JSON.parse(json);
    return { shape: { ...data, kind, href: local(data.href), url: local(data.url) }, texts: labels };
}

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

function label({ side = '', text = '', value, href, action }, [x, y, wide], on) {
    const act = action === 'gross' ? action : null;
    const to = local(href);
    const element = document.createElement(act ? 'button' : to ? 'a' : 'span');
    element.className = `lab ${side}${on ? ' aktiv' : ''}`;
    [element.style.left, element.style.top] = [`${x}px`, `${y}px`];
    if (wide) element.style.maxWidth = `${wide}px`;
    if (act) [element.type, element.dataset.do] = ['button', act];
    if (to) element.setAttribute('href', to);
    if (act || to) element.tabIndex = -1;
    // no markup, XSS
    if (value) {
        const big = document.createElement('b');
        big.textContent = value;
        element.append(...(side.includes('wert') ? [big, text] : [text, big]));
    } else numbered(element, text);
    return element;
}

function settle(names, from, to, roof, middle, chosen) {
    const outside = ({ left, right }) => left < from || right > to;
    for (const name of names) {
        // above or below
        if (!outside(name.getBoundingClientRect())) continue;
        const up = parseFloat(name.style.top) < middle;
        name.className = name.className.replace(/ [lr](?= |$)/, up ? ' o' : ' u');
    }
    for (const name of names) {
        if (name.getBoundingClientRect().top >= roof) continue;
        name.className = name.className.replace(/ o(?= |$)/, ' u');
        const short = roof - name.getBoundingClientRect().top;
        if (short > 0) name.style.marginTop = `${short}px`;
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

/* ---------- following sheet ---------- */
const SHEET = 620;
const words = element => element.textContent.replace(/\s+/g, ' ').trim();
function parts(element) {
    if (element.matches('ul, ol')) return [...element.children].map(item => ({ element: item, text: words(item) }));
    const rows = element.matches('table, .ql-table-wrapper') ? [...element.querySelectorAll('tr')] : [];
    if (rows.length) return rows.map(row => ({ element: row, text: [...row.children].map(words).filter(Boolean).join(', ') }));
    return [{ element, text: words(element), head: element.matches('h1, h2, h3') }];
}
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

// no markup, XSS
function write(tag, text) {
    const element = document.createElement(tag);
    if (text) element.textContent = text;
    return element;
}

// keeps numbers whole
function numbered(element, text) {
    const parts = String(text).split(/((?:FIB|NOOSE)-[A-Z]+-\d{4}-\d{4})/);
    element.append(...parts.map((part, i) => {
        if (i % 2 === 0) return part;
        const number = write('span', part);
        number.className = 'nummer';
        return number;
    }).filter(Boolean));
    return element;
}

function linked(element, text, agents) {
    let rest = String(text);
    const known = [...agents].sort((a, b) => b[0].length - a[0].length);
    while (rest) {
        const [at, name, href] = known.map(([n, address]) => [find(rest, n), n, address]).filter(([i]) => i >= 0).sort((a, b) => a[0] - b[0])[0] ?? [-1];
        if (at < 0) break;
        const link = write('a', name);
        link.setAttribute('href', href);
        link.className = 'agent';
        numbered(element, rest.slice(0, at)).append(link);
        rest = rest.slice(at + name.length);
    }
    return numbered(element, rest);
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
    // server checks access
    const agents = Array.isArray(data.agents) ? data.agents.filter(([name, href]) => name && local(href)) : [];
    if (data.summary) box.append(linked(write('p'), data.summary, agents));
    if (data.more) {
        const more = linked(write('p'), data.more, agents);
        more.className = 'dazu';
        box.append(more);
    }
    if (data.hint) {
        const hint = write('p');
        hint.append(numbered(write('span'), data.hint));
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
    // documents reuse ids
    const $ = id => [...root.querySelectorAll(`#${id}`)].find(e => !e.closest('.dokument-html, .google-import')) ?? null;
    const headed = id => main.querySelector(`#${CSS.escape(id)}`);
    const [stage, labels, number, main, gross] = ['buehne', 'labels', 'zahl-gross', 'inhalt', 'gross'].map($);
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const calm = () => root.classList.contains('calm');
    const phone = matchMedia('(max-width: 56rem)');
    const swarm = schwarm($('schwarm'), stage, calm, malen);

    let [drawn, shown, wanted, gone] = [null, null, 0, false];
    // shown shape kind
    let asked = 'knoten';
    let [chapter, hovered, picked, pointed] = [null, null, null, -1];
    let stood = null;
    let painted = KNOT;
    let [queued, scrolled, clock] = [0, 0, null];
    let [page, pending, listed, still] = [null, false, false, calm()];
    let [title, titleText] = [null, ''];
    const cipher = decoder(calm);
    let [series, spot] = [[], 0];
    const glass = vitrine({ stage, calm });
    const net = network({ root, stage, labels, main, calm, phone });
    const room = chamber({ stage, labels, main, calm, phone });
    const marks = markierer(gross, { modus, sichern, geaendert: swarm.wake });
    kennzeichne();
    const books = library({ root, main, calm, phone });
    let told = '';
    let leaves = null;
    let typed = 0;
    let waiting = null;

    /* ---------- picture ---------- */
    function place() {
        names();
        swarm.frei([...labels.children].flatMap(name => {
            const { left, top, right, bottom, width } = name.getBoundingClientRect();
            return width && !drawn?.shape.net ? [[left, top, right, bottom]] : [];
        }));
    }

    function names() {
        if (!drawn) return;
        const { shape } = drawn;
        const { width, height, left: start, top: roof } = stage.getBoundingClientRect();
        if (shape.net) return;
        const [texts, where] = shape.worte && width ? shape.worte(width, height)
            : [shape.bild?.failed ? drawn.texts.filter(t => !t.action) : drawn.texts, null];
        if (!width || !texts.length) return void labels.replaceChildren();
        const places = where ?? (shape.orte ? shape.orte(width, height) : spots(shape, width, height));
        const narrow = shape.kind === 'netz' && phone.matches;
        labels.replaceChildren(...texts.map((text, i) => {
            const at = places[i] ?? [width / 2, height / 2];
            const side = narrow ? text.side.replace(/ [lr]$/, at[1] < height / 2 ? ' o' : ' u') : text.side;
            return label({ ...text, side }, at, i === shape.current);
        }));
        if (shape.kind === 'netz') return void settle([...labels.children], Math.max(EDGE, start), innerWidth - EDGE, roof, height / 2, shape.current);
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
        // no page scroll
        stage.style.touchAction = shape.net ? 'none' : shape.dinge ? 'pan-y' : '';
        glass.zeige(shape.dinge ? shape : null);
        number.hidden = !scene?.ring;
        if (scene?.ring) {
            number.textContent = scene.count;
            const [x, y, radius] = scene.ring;
            [number.style.left, number.style.top, number.style.fontSize] = [`${x}px`, `${y}px`, `${radius * 0.85}px`];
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

    function leaf() {
        const text = main.querySelector('[data-mitlesen]')?.querySelector('.ql-editor, .dokument-html');
        leaves ??= text ? sheets(text) : [];
        if (!leaves.length) return { text: '' };
        const line = innerHeight * (phone.matches ? 0.62 : 0.45);
        let at = leaves.findLastIndex(sheet => sheet.element.getBoundingClientRect().top <= line);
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
        [shown, painted] = [key, json];
        const token = ++wanted;
        const { shape, texts } = resolve(json, at);
        if (page) for (const [name, value] of Object.entries(page)) if (value) shape[name] = value;
        asked = shape.kind;
        if (shape.kind !== 'vorschau') return void apply(shape, texts);
        picture(shape, swarm.wake).then(bild => {
            if (token === wanted && !gone) apply({ ...shape, bild }, texts);
        });
    }

    function preview(row) {
        const json = row?.getAttribute('data-vorschau') ?? '';
        if (json === told) return;
        told = json;
        $('vorschau')?.replaceChildren(...summary(json));
    }

    function mark(box) {
        for (const link of root.querySelectorAll('#register a[data-k]')) {
            if (link.dataset.k === box?.dataset.k) link.setAttribute('aria-current', 'page');
            else link.removeAttribute('aria-current');
        }
        markHeading();
    }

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
        // the list opens where the reader is
        const fold = links[at].closest('details');
        if (!fold || fold.open) return;
        for (const other of new Set(links.map(link => link.closest('details')))) if (other) other.open = other === fold;
        links[at].scrollIntoView({ block: 'nearest' });
    }

    const searched = () => main.querySelector('.zeilen[data-suche], .zeilen[data-geladen]');

    function answer() {
        if (!waiting) return;
        const { field, text } = waiting;
        const list = searched();
        const stale = !field.isConnected || document.activeElement !== field || field.value !== text;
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
        glass.zeige(null);
        swarm.rest();
        labels.replaceChildren();
        swarm.frei([]);
        number.hidden = true;
    }

    /* ---------- pointed-at parts ---------- */
    function atChapter() {
        const all = [...main.querySelectorAll('.kapitel')];
        let at = all[0] ?? null;
        for (const box of all) if (box.getBoundingClientRect().top <= innerHeight * 0.45) at = box;
        if (scrollY > 0 && innerHeight + scrollY >= document.documentElement.scrollHeight - 4) at = all.at(-1) ?? null;
        return at;
    }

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
        void main.offsetHeight;
        main.classList.remove('still');
    }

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
            chapter = null;
            const row = rows.find(r => rowKey(r) === picked) ?? rows[0];
            select(row);
            return row;
        }
        stood = atChapter();
        if (hovered && !hovered.isConnected) hovered = null;
        chapter = hovered?.closest('.teil > .kapitel') ?? stood;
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
        // sections sharing a page
        if (box && box !== chapter && !box.parentElement.classList.contains('teil')) return;
        if (box) chapter = box;
        if (hovered !== item) release();
        hovered = item;
        item.classList.add('aktiv');
        preview(item);
        show(item);
    }

    /* ---------- heading ---------- */
    function heading() {
        const next = main.querySelector('h1');
        if (!pending || !next || (next === title && next.textContent === titleText)) return;
        [title, titleText, pending] = [next, next.textContent, false];
        cipher.show(next);
    }

    /* ---------- clock ---------- */
    function stopClock() {
        clock?.end();
        clock?.button.removeAttribute('data-partikel');
        clock = null;
    }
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
            cipher.end();
            swarm.wake();
        }
        watchClock();
        steady();
        mark(atChapter());
        net.read();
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
    function photo(element) {
        const url = local(element.getAttribute('data-gross'));
        return url ? { kind: 'vorschau', url, title: element.querySelector('.name')?.textContent } : pictured(resolve(element.getAttribute('data-szene')).shape, element);
    }
    // things keep their photo
    const pictured = (shape, element) => local(shape.foto)
        ? { kind: 'vorschau', url: shape.foto, title: shape.dinge.length === 1 ? shape.dinge[0][0] : element?.querySelector('.t')?.textContent } : shape;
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

    /* ---------- page events ---------- */
    on(root, 'pointerover', event => { if (event.pointerType !== 'touch') touched(event.target); });
    on(root, 'focusin', event => {
        if (event.target.matches(':focus-visible, input, textarea, select')) touched(event.target);
    });
    on(root, 'pointerout', event => {
        const inside = event.target.closest?.('.eintraege, .stufen, .faecher, .hausbaum');
        if (!inside || inside.contains(event.relatedTarget) || !hovered || event.pointerType === 'touch') return;
        // keeps them hoverable
        if (asked === 'vorschau' || asked === 'netz' || $('vorschau')?.querySelector('a')) return;
        // towards the picture
        if (stage.contains(event.relatedTarget) || event.clientX >= inside.getBoundingClientRect().right - 2) return;
        release();
        show(source());
    });
    on(root, 'click', event => {
        const target = event.target;
        const jump = target.closest('#register a[data-k], #inhalt a[data-k], #register a[data-h]');
        if (jump && !(event.ctrlKey || event.metaKey || event.shiftKey)) {
            const box = jump.dataset.h ? headed(jump.dataset.h)
                : main.querySelector(`.kapitel[data-k="${CSS.escape(jump.dataset.k)}"]`);
            // no history entry
            if (box) {
                event.preventDefault();
                box.scrollIntoView({ behavior: calm() ? 'instant' : 'smooth' });
            }
            return;
        }
        if (target.closest('[data-do="gross"]')) return openLarge(drawn?.shape);
        const opener = target.closest('[data-gross][data-szene]');
        if (opener) return openLarge(photo(opener));
        const image = target.closest('.lesen .dokument-html img');
        if (image && !image.closest('a')) {
            const all = [...main.querySelectorAll('.lesen .dokument-html img')].filter(other => !other.closest('a'));
            series = all.map(other => ({ kind: 'vorschau', url: other.src, title: other.closest('figure')?.querySelector('figcaption')?.textContent || other.alt || 'Bild' }));
            spot = all.indexOf(image);
            return large();
        }
        touched(target);
    });
    on(root, 'input', event => {
        if (!event.target.closest?.('[data-mitlesen]')) return;
        clearTimeout(typed);
        typed = setTimeout(schedule, 400);
    });
    /* ---------- the day slider ---------- */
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
        if (key === 'Enter') {
            if (!search || !(listed || searched())) return;
            event.preventDefault();
            waiting = { field: target, text: target.value };
            return answer();
        }
        if (!listed) return;
        const inList = !!target.closest?.('.zeilen');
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

    for (const type of ['input', 'focusout']) {
        on(root, type, event => { if (event.target === waiting?.field) waiting = null; });
    }

    on(window, 'scroll', () => {
        scrolled ||= requestAnimationFrame(() => {
            scrolled = 0;
            if (!listed) mark(atChapter());
            if (!stage.offsetWidth) return;
            if (listed) {
                if (!matchMedia('(hover: none), (max-width: 56rem)').matches) return;
                const row = scrollY < 8 ? main.querySelector('.zeile[data-szene]')
                    : [...main.querySelectorAll('.zeile[data-szene]')].find(r => r.getBoundingClientRect().bottom > innerHeight * 0.5);
                if (!row) return;
                select(row);
                return show(row);
            }
            if (atChapter() === stood) {
                if (drawn?.shape.folgt && !hovered) show(chapter);
                return;
            }
            release();
            show(source());
        });
    }, { passive: true });

    /* ---------- stage events ---------- */
    const inStage = event => {
        const box = stage.getBoundingClientRect();
        return [event.clientX - box.left, event.clientY - box.top, box.width, box.height];
    };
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
    let related = ['', '', false];
    // only its own rows
    function rowAt(i) {
        if (i < 0) return null;
        const row = (chapter ?? main).querySelector(`[data-i="${i}"]`);
        if (!row) return null;
        const json = row.getAttribute('data-szene') ?? chapter?.getAttribute('data-szene') ?? '';
        if (related[0] !== json || related[1] !== painted) related = [json, painted, kin(json, painted)];
        return related[2] && lights(json, i) ? row : null;
    }
    // the last one stays
    let lingers = 0;
    function point(i) {
        if (i === pointed) return;
        pointed = i;
        clearTimeout(lingers);
        if (rowAt(i)) lingers = setTimeout(() => rowAt(i)?.dispatchEvent(new PointerEvent('pointerover', { bubbles: true })), LINGER);
    }
    on(stage, 'pointermove', event => {
        const shape = drawn?.shape;
        if (glass.dreht) return point(-1);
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
            stage.style.cursor = rowAt(hit) ? 'pointer' : '';
            point(hit);
            if (shape.dinge) {
                const at = shape.ding(x, y, w, h);
                glass.naehe(at);
                if (at >= 0) stage.style.cursor = local(shape.foto) ? 'zoom-in' : stage.style.cursor || 'grab';
            }
        }
        if (drawn.shape.zeiger) hint(drawn.shape.zeiger(x, y, w, h));
    }, { passive: true });
    on(stage, 'pointerleave', () => {
        hint(null);
        point(-1);
        glass.naehe(-1);
    });
    on(stage, 'click', event => {
        const [x, y, w, h] = inStage(event);
        const shape = drawn?.shape;
        if (shape?.net || room.there || glass.gedreht()) return;
        if (shape?.foto && shape.ding(x, y, w, h) >= 0) return openLarge(pictured(shape));
        if (shape?.kind === 'vorschau' && drawn.scene?.innen(x, y)) {
            if (!shape.papier) return openLarge(shape);
            if (shape.href) return window.Blazor ? window.Blazor.navigateTo(shape.href) : location.assign(shape.href);
        }
        const hit = shape?.treffer?.(x, y, w, h) ?? -1;
        const row = event.pointerType === 'touch' ? null : rowAt(hit);
        if (row) row.click();
        else if (!calm()) swarm.stoss(event.clientX, event.clientY);
    });

    // skip own updates
    const observer = new MutationObserver(changes => {
        if (changes.some(c => !c.target.closest?.('.schleier'))) schedule();
    });
    observer.observe(main, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-szene', 'data-vorschau', 'data-suche', 'data-bestand', 'data-netz', 'data-kammer', 'data-stand', 'data-buch', 'data-p', 'data-treffer'] });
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
            clearTimeout(lingers);
            cancelAnimationFrame(queued);
            cancelAnimationFrame(scrolled);
            net.end();
            room.end();
            marks.ende();
            glass.ende();
            books.end();
            cipher.end();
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
    // dialogs share class
    const root = document.getElementById('buehne')?.closest('.nr');
    running = root ? stageFor(root, { modus, sichern: (photo, marks, ratio) => helper.invokeMethodAsync('SaveMarksAsync', photo.foto, photo.stand ?? null, ratio, marks) }) : { dispose() { } };
    return running;
}
