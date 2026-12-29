// The public pages: one picture beside the section being read, the rows of the header, the menu and the clock.
// Every page reads without this file; it only adds the drawing and saves clicks.
import { schwarm } from './schwarm.js';
import { sceneFor, spots } from './faden.js';
import { picture } from './vorschau.js';
import { uhr } from './uhr.js';
import { decoder } from './titel.js';
import { ZEICHEN } from './amt-bilder.js';

// room between a label and the edge of the screen
const EDGE = 8;
// the figure of the page before, so the swarm moves on instead of starting anew
const BEFORE = 'amt-bild';

// same origin paths only
const local = address => typeof address === 'string' && /^\/(?![/\\])[^\u0000-\u001f\u007f]*$/.test(address) ? address : null;

// anything that cannot be drawn becomes the question mark
function resolve(json) {
    try {
        const { kind, data = {}, labels = [] } = JSON.parse(json);
        const shape = { ...data, kind, href: local(data.href), url: local(data.url) };
        if (kind === 'statistik') return { shape: ZEICHEN[shape.bild](shape), texts: labels };
        if (kind !== 'vorschau') sceneFor(shape, 100, 100);
        return { shape, texts: labels };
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
        element.append(big, text);
    } else element.textContent = text;
    return element;
}

function page(root) {
    const $ = id => root.querySelector(`#${id}`);
    const [stage, labels, number, main, gross] = ['buehne', 'labels', 'zahl-gross', 'inhalt', 'gross'].map($);
    const end = new AbortController();
    const on = (target, type, handler, options) => target?.addEventListener(type, handler, { signal: end.signal, ...options });
    const still = matchMedia('(prefers-reduced-motion: reduce)');
    const phone = matchMedia('(max-width: 56rem)');
    const calm = () => still.matches;
    root.classList.toggle('calm', calm());
    const swarm = schwarm($('schwarm'), stage, calm);
    const title = decoder(calm);
    let [shown, wanted, drawn, clock, gone] = [null, 0, null, null, false];
    let [hovered, chapter, queued, renewed, said] = [null, null, 0, false, null];

    /* ---------- picture ---------- */
    function names() {
        const { width, height } = stage.getBoundingClientRect();
        if (!drawn || !width) return;
        const { shape, texts } = drawn;
        const places = spots(shape.kind === 'statistik' ? { kind: 'knoten' } : shape, width, height);
        const shownTexts = shape.bild?.failed ? texts.filter(t => !t.action) : texts;
        labels.replaceChildren(...shownTexts.map((text, i) => label(text, places[i] ?? [width / 2, height / 2], i === shape.current)));
        // a name at the edge moves in instead of being cut
        for (const name of labels.children) {
            const { left, right } = name.getBoundingClientRect();
            const by = left === right ? 0 : right > innerWidth - EDGE ? innerWidth - EDGE - right : left < EDGE ? EDGE - left : 0;
            if (by) name.style.marginLeft = `${by}px`;
        }
        swarm.frei([...labels.children].map(name => name.getBoundingClientRect()).filter(box => box.width).map(({ left, top, right, bottom }) => [left, top, right, bottom]));
    }

    function apply(shape, texts) {
        const scene = swarm.show(shape);
        drawn = { shape, texts, scene };
        number.hidden = !scene?.ring;
        if (scene?.ring) {
            const [x, y, radius] = scene.ring;
            number.textContent = scene.count;
            [number.style.left, number.style.top, number.style.fontSize] = [`${x}px`, `${y}px`, `${radius * 0.85}px`];
            // a longer figure gets smaller and stays inside its ring
            const wide = number.offsetWidth;
            if (wide > radius * 1.55) number.style.fontSize = `${radius * 0.85 * radius * 1.55 / wide}px`;
        }
        names();
    }

    function show(element) {
        const json = element?.getAttribute('data-szene') ?? '{"kind":"statistik","data":{"bild":"schriftzug"}}';
        if (json === shown || !stage.offsetWidth) return;
        shown = json;
        const token = ++wanted;
        const { shape, texts } = resolve(json);
        if (shape.kind !== 'vorschau') return void apply(shape, texts);
        picture(shape, swarm.wake).then(bild => {
            if (token === wanted && !gone) apply({ ...shape, bild }, texts);
        });
    }

    /* ---------- what the page points at ---------- */
    function atChapter() {
        const all = [...main.querySelectorAll('.kapitel')];
        const bottom = scrollY > 0 && innerHeight + scrollY >= document.documentElement.scrollHeight - 4;
        // the very bottom counts as the last one
        return bottom ? all.at(-1) : all.findLast(box => box.getBoundingClientRect().top <= innerHeight * 0.45) ?? all[0] ?? null;
    }
    function choose(item) {
        if (item === hovered) return;
        hovered?.classList.remove('aktiv');
        hovered = item;
        item?.classList.add('aktiv');
    }
    function touched(target) {
        const item = target.closest?.('[data-i][data-szene]');
        if (!item || !main.contains(item)) return;
        choose(item);
        show(item);
    }
    // without a mouse, scrolling picks the row under the picture
    function passing() {
        if (!chapter || scrollY < 8 || !matchMedia('(hover: none), (max-width: 56rem)').matches) return null;
        const line = innerHeight * 0.55;
        return [...chapter.querySelectorAll('.eintrag[data-i][data-szene]')].find(row => {
            const { top, bottom } = row.getBoundingClientRect();
            return top <= line && bottom > line;
        }) ?? null;
    }
    function follow() {
        queued = 0;
        // the circuit took away what was pointed at
        if (hovered && !hovered.isConnected) hovered = null;
        const next = atChapter();
        const moved = next !== chapter;
        chapter = next;
        const row = passing();
        if (row) choose(row);
        else if (moved) choose(null);
        if (moved || row || renewed) show(hovered ?? chapter);
        if (renewed) head();
        renewed = false;
    }
    // a new question is deciphered once
    function head() {
        const heading = main.querySelector('h1');
        if (heading === said) return;
        said = heading;
        if (heading) title.show(heading);
    }
    // a page with a circuit changes in place
    const swapped = new MutationObserver(() => {
        renewed = true;
        queued ||= requestAnimationFrame(follow);
    });

    on(main, 'pointerover', event => { if (event.pointerType !== 'touch') touched(event.target); });
    on(main, 'focusin', event => { if (event.target.matches(':focus-visible, input, textarea')) touched(event.target); });
    on(main, 'pointerout', event => {
        const inside = event.target.closest?.('.eintraege, .werte');
        // a photo or a sheet stays, else the pointer never reaches it
        if (!inside || inside.contains(event.relatedTarget) || !hovered || event.pointerType === 'touch' || drawn?.shape.kind === 'vorschau') return;
        choose(null);
        show(chapter);
    });
    on(window, 'scroll', () => { queued ||= requestAnimationFrame(follow); }, { passive: true });

    /* ---------- the photo on the whole screen ---------- */
    function large() {
        const { url, title: name, bild } = drawn?.shape ?? {};
        if (!url || bild?.failed) return;
        const image = new Image();
        [image.alt, image.src] = [name ?? 'Foto', url];
        $('gross-bild').replaceChildren(image);
        $('gross-titel').textContent = name ?? 'Foto';
        gross.showModal();
        $('gross-zu').focus();
    }
    on(labels, 'click', event => { if (event.target.closest('[data-do="gross"]')) large(); });
    on($('gross-zu'), 'click', () => gross.close());
    on($('gross-bild'), 'click', () => gross.close());
    const inside = event => {
        const { left, top } = stage.getBoundingClientRect();
        return drawn?.shape.kind === 'vorschau' && drawn.scene?.innen(event.clientX - left, event.clientY - top);
    };
    on(stage, 'pointermove', event => {
        const { href, url, bild } = drawn?.shape ?? {};
        stage.style.cursor = !inside(event) ? '' : href ? 'pointer' : url && !bild?.failed ? 'zoom-in' : '';
    }, { passive: true });
    on(stage, 'click', event => {
        if (inside(event)) {
            if (drawn.shape.href) return location.assign(drawn.shape.href);
            if (drawn.shape.url) return large();
        }
        if (!calm()) swarm.stoss(event.clientX, event.clientY);
    });

    /* ---------- header: an area opens its row in place ---------- */
    const nav = $('nav');
    const groups = nav ? [...nav.querySelectorAll('[data-reihe]')] : [];
    const home = groups.find(group => !group.hidden)?.dataset.reihe ?? null;
    function open(area) {
        for (const group of groups) group.hidden = group.dataset.reihe !== area;
        for (const link of nav.querySelectorAll('[data-bereich]')) {
            link.classList.toggle('an', link.dataset.bereich === area);
            link.setAttribute('aria-expanded', String(link.dataset.bereich === area));
        }
        nav.toggleAttribute('data-offen', area !== home);
    }
    for (const link of nav?.querySelectorAll('[data-bereich]') ?? []) {
        link.setAttribute('role', 'button');
        link.setAttribute('aria-expanded', String(link.dataset.bereich === home));
        on(link, 'click', event => {
            // a second click or a new tab follows the link
            if (event.ctrlKey || event.metaKey || event.shiftKey || link.getAttribute('aria-expanded') === 'true') return;
            event.preventDefault();
            open(link.dataset.bereich);
        });
    }
    on(nav, 'keydown', event => { if (event.key === 'Escape') open(home); });
    const menu = root.querySelector('details[data-werk="menue"]');
    on(document, 'keydown', event => { if (event.key === 'Escape' && menu?.open) menu.open = false; });
    // the account section stands on this page
    on(menu, 'click', event => { if (event.target.closest('a')) menu.open = false; });

    /* ---------- clock ---------- */
    function watch() {
        const button = $('uhr');
        const wished = !!button && !phone.matches && !calm();
        if (clock && !wished) {
            clock.end();
            button?.removeAttribute('data-partikel');
            clock = null;
        } else if (!clock && wished) {
            button.setAttribute('data-partikel', '');
            button.textContent = '';
            clock = uhr(button, $('uhr-feld'), swarm, calm);
        }
    }

    const resized = new ResizeObserver(() => {
        if (!stage.offsetWidth) return;
        if (drawn) return void apply(drawn.shape, drawn.texts);
        renewed = true;
        follow();
    });
    on(phone, 'change', watch);
    on(still, 'change', () => {
        root.classList.toggle('calm', calm());
        watch();
        swarm.wake();
    });
    on(window, 'pagehide', () => {
        try {
            if (shown && drawn?.shape.kind !== 'vorschau') sessionStorage.setItem(BEFORE, shown);
            else sessionStorage.removeItem(BEFORE);
        } catch { /* without then */ }
    });

    let before = null;
    try { before = sessionStorage.getItem(BEFORE); } catch { /* without then */ }
    chapter = atChapter();
    Promise.race([document.fonts.load('900 330px "Roboto Flex"').catch(() => { }), new Promise(done => setTimeout(done, 600))]).then(() => {
        if (gone) return;
        if (before && !calm() && stage.offsetWidth) {
            const { shape } = resolve(before);
            swarm.show(shape);
            swarm.show(shape, true);
        }
        show(hovered ?? chapter);
        resized.observe(stage);
        watch();
        head();
        swapped.observe(main, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-szene'] });
    });

    return () => {
        gone = true;
        end.abort();
        resized.disconnect();
        swapped.disconnect();
        cancelAnimationFrame(queued);
        title.end();
        clock?.end();
        swarm.end();
        if (gross.open) gross.close();
    };
}

// a form page is drawn a second time when its circuit starts
let running = [null, null];
function adopt() {
    const root = document.getElementById('buehne')?.closest('.nr[data-amt]') ?? null;
    const stage = root?.querySelector('#buehne') ?? null;
    if (stage === running[0]) return;
    running[1]?.();
    running = [stage, stage ? page(root) : null];
}
let asked = 0;
new MutationObserver(() => { asked ||= requestAnimationFrame(() => { asked = 0; adopt(); }); }).observe(document.body, { childList: true, subtree: true });
adopt();
