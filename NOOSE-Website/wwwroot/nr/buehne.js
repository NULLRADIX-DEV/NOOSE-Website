// The stage: reads data-szene from the page and drives swarm, labels, full screen view, heading and clock.
import { schwarm } from './schwarm.js';
import { sceneFor, spots } from './faden.js';
import { picture } from './vorschau.js';
import { uhr } from './uhr.js';
import * as lage from './lage-bilder.js';

const KNOT = '{"kind":"knoten"}';
const GLYPHS = 'ABCDEFGHKLMNPRSTUVXYZ0123456789/+()il1!|';

// same origin paths only
const local = address => typeof address === 'string' && /^\/(?![/\\])[^\u0000-\u001f\u007f]*$/.test(address) ? address : null;
const rowKey = row => row.getAttribute('data-id') ?? row.getAttribute('href');

let inventory = ['', []];
function records(typen) {
    const key = JSON.stringify(typen);
    if (inventory[0] !== key) inventory = [key, lage.akten(typen)];
    return inventory[1];
}
const STATISTICS = {
    bestand: s => lage.bestand(records(s.typen), s.ordnung, s.hell),
    verlauf: s => lage.verlauf(s.reihen, s.current),
    puls: s => lage.puls(s.werte, s.tag, s.datum),
    glas: s => lage.glas(s.antraege, s.current),
    ring: s => lage.ring(s.massnahmen, s.current),
    pflege: s => lage.pflege(records(s.typen), s.current),
};

function read(json) {
    const { kind, data = {}, labels = [] } = JSON.parse(json);
    return { shape: { ...data, kind, href: local(data.href), url: local(data.url) }, texts: labels };
}

// anything the scripts cannot draw becomes the question mark
function resolve(json) {
    try {
        const { shape, texts } = read(json);
        if (shape.kind === 'statistik') {
            const [drawing, , names] = STATISTICS[shape.bild](shape);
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

// text only, never markup
function write(tag, text) {
    const element = document.createElement(tag);
    if (text) element.textContent = text;
    return element;
}

function summary(json) {
    let data = null;
    try {
        data = JSON.parse(json);
    } catch { /* no preview */ }
    if (!data) return [];
    const box = write('div');
    if (data.summary) box.append(write('p', data.summary));
    if (data.hint) {
        const hint = write('p', data.hint);
        hint.className = 'hinweis';
        box.append(hint);
    }
    if (data.facts?.length) {
        const list = write('dl');
        for (const [name, value] of data.facts) {
            const pair = write('div');
            pair.append(write('dt', name), write('dd', value));
            list.append(pair);
        }
        box.append(list);
    }
    return [box];
}

function stageFor(root) {
    const $ = id => root.querySelector(`#${id}`);
    const [stage, labels, number, main, gross] = ['buehne', 'labels', 'zahl-gross', 'inhalt', 'gross'].map($);
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const calm = () => root.classList.contains('calm');
    const phone = matchMedia('(max-width: 56rem)');
    const swarm = schwarm($('schwarm'), stage, calm);

    let [drawn, shown, wanted, gone] = [null, null, 0, false];
    let [chapter, hovered, picked, pointed] = [null, null, null, -1];
    let [queued, scrolled, clock] = [0, 0, null];
    let [page, pending, listed, still] = [null, false, false, calm()];
    let [title, titleText, decoding, cover] = [null, '', 0, null];
    let [series, spot] = [[], 0];
    let told = '';
    // Enter pressed before its rows were there
    let waiting = null;

    /* ---------- picture ---------- */
    function place() {
        if (!drawn) return;
        const { shape } = drawn;
        const texts = shape.bild?.failed ? drawn.texts.filter(t => !t.action) : drawn.texts;
        const { width, height } = stage.getBoundingClientRect();
        if (!width || !texts.length) return void labels.replaceChildren();
        const where = shape.orte ? shape.orte(width, height) : spots(shape, width, height);
        const narrow = shape.kind === 'netz' && phone.matches;
        labels.replaceChildren(...texts.map((text, i) => {
            const at = where[i] ?? [width / 2, height / 2];
            // no room left and right on phones
            const side = narrow ? text.side.replace(/ [lr]$/, at[1] < height / 2 ? ' o' : ' u') : text.side;
            return label({ ...text, side }, at, i === shape.current);
        }));
    }

    function apply(shape, texts) {
        const scene = swarm.show(shape);
        drawn = { shape, texts, scene };
        stage.style.cursor = '';
        number.hidden = !scene?.ring;
        if (scene?.ring) {
            number.textContent = scene.count;
            [number.style.left, number.style.top, number.style.fontSize] = [`${scene.ring[0]}px`, `${scene.ring[1]}px`, `${scene.ring[2] * 0.85}px`];
        }
        place();
    }

    function show(element) {
        const json = element?.getAttribute('data-szene') ?? KNOT;
        if (json === shown || !stage.offsetWidth) return;
        shown = json;
        const token = ++wanted;
        const { shape, texts } = resolve(json);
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
        [shown, drawn] = [null, null];
        wanted++;
        swarm.rest();
        labels.replaceChildren();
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
            const row = rows.find(r => rowKey(r) === picked) ?? rows[0];
            select(row);
            return row;
        }
        preview(null);
        chapter = atChapter();
        if (hovered && !hovered.isConnected) hovered = null;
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
        mark(atChapter());
        if (stage.offsetWidth) {
            show(source());
            heading();
        } else rest();
        answer();
    }
    const schedule = () => { queued ||= requestAnimationFrame(sync); };

    /* ---------- full screen ---------- */
    function photos() {
        const found = new Map();
        for (const element of main.querySelectorAll('[data-szene]')) {
            const { shape } = resolve(element.getAttribute('data-szene'));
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
        [$('gross-titel').textContent, $('gross-zeile').textContent] = [name ?? 'Foto', note ?? ''];
        $('gross-vor').hidden = $('gross-nach').hidden = series.length < 2;
        [$('gross-vor').disabled, $('gross-nach').disabled] = [spot === 0, spot === series.length - 1];
    }
    function openLarge(shape) {
        if (shape?.kind !== 'vorschau' || !shape.url || shape.bild?.failed) return;
        series = photos();
        spot = series.findIndex(p => p.url === shape.url);
        if (spot < 0) [series, spot] = [[shape], 0];
        showLarge();
        gross.showModal();
        $('gross-zu').focus();
    }
    const step = by => {
        if (!series[spot + by]) return;
        spot += by;
        showLarge();
    };
    on($('gross-vor'), 'click', () => step(-1));
    on($('gross-nach'), 'click', () => step(1));
    on($('gross-zu'), 'click', () => gross.close());
    on($('gross-bild'), 'click', () => gross.close());
    on(gross, 'keydown', event => step({ ArrowLeft: -1, ArrowRight: 1 }[event.key] ?? 0));

    /* ---------- events of the page ---------- */
    on(root, 'pointerover', event => { if (event.pointerType !== 'touch') touched(event.target); });
    on(root, 'focusin', event => {
        if (event.target.matches(':focus-visible, input, textarea, select')) touched(event.target);
    });
    on(root, 'pointerout', event => {
        const inside = event.target.closest?.('.eintraege, .stufen, .faecher');
        if (!inside || inside.contains(event.relatedTarget) || !hovered || event.pointerType === 'touch') return;
        // photos and sheets stay, else the pointer never reaches them
        if (resolve(shown ?? KNOT).shape.kind === 'vorschau') return;
        release();
        show(source());
    });
    on(root, 'click', event => {
        const target = event.target;
        const jump = target.closest('#register a[data-k]');
        if (jump && !(event.ctrlKey || event.metaKey || event.shiftKey)) {
            const box = main.querySelector(`.kapitel[data-k="${CSS.escape(jump.dataset.k)}"]`);
            // scroll without a history entry
            if (box) {
                event.preventDefault();
                box.scrollIntoView({ behavior: calm() ? 'instant' : 'smooth' });
            }
            return;
        }
        if (target.closest('[data-do="gross"]')) return openLarge(drawn?.shape);
        const opener = target.closest('[data-gross][data-szene]');
        if (opener) return openLarge(resolve(opener.getAttribute('data-szene')).shape);
        touched(target);
    });
    /* ---------- keys in lists ---------- */
    on(window, 'keydown', event => {
        if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
        if (gross.open || document.querySelector('.mud-dialog')) return;
        const { target, key } = event;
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
        if (!search && !inList && target !== document.body && target !== main) return;
        const rows = [...main.querySelectorAll('.zeile[data-szene]')];
        const at = rows.findIndex(row => rowKey(row) === picked);
        // the field keeps its caret keys, the page its ends
        const to = {
            ArrowDown: at + 1,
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
            if (atChapter() === chapter) return;
            release();
            show(source());
        });
    }, { passive: true });

    /* ---------- events of the stage ---------- */
    const inStage = event => {
        const box = stage.getBoundingClientRect();
        return [event.clientX - box.left, event.clientY - box.top, box.width, box.height];
    };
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
        if (!shape?.tag && !shape?.treffer && shape?.kind !== 'vorschau') return;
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
        if (!shape.treffer) return;
        const hit = shape.treffer(x, y, w, h);
        stage.style.cursor = hit >= 0 ? 'pointer' : '';
        point(hit);
    }, { passive: true });
    on(stage, 'pointerleave', () => point(-1));
    on(stage, 'click', event => {
        const [x, y, w, h] = inStage(event);
        const shape = drawn?.shape;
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
    observer.observe(main, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-szene', 'data-vorschau', 'data-suche'] });
    // chapter names may arrive later
    const side = $('register');
    if (side) observer.observe(side, { childList: true, subtree: true });
    observer.observe(root, { attributes: true, attributeFilter: ['class', 'data-breit', 'data-view'] });
    const resized = new ResizeObserver(() => {
        if (drawn && stage.offsetWidth) apply(drawn.shape, drawn.texts);
        else schedule();
    });
    resized.observe(stage);
    on(phone, 'change', schedule);
    on(window, 'popstate', schedule);
    schedule();

    return {
        dispose() {
            if (gone) return;
            gone = true;
            end.abort();
            observer.disconnect();
            resized.disconnect();
            cancelAnimationFrame(queued);
            cancelAnimationFrame(scrolled);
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
export function start() {
    running?.dispose();
    // dialogs carry the scope class too
    const root = document.getElementById('buehne')?.closest('.nr');
    running = root ? stageFor(root) : { dispose() { } };
    return running;
}
