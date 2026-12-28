// The open book. The browser cuts one flowing text into pages (columns of a fixed height), so every word stays real text in
// its order: it can be selected, found, read out and followed. This file turns the pages, keeps the address and searches.
const TURN = 640;
// strips of a turning leaf, so it bends
const STRIPS = 8;
// a leap: the time of one leaf, and from one to the next
const [LEAF, AFTER] = [440, 85];
const WHEEL = 420;
const MOST = 2000;
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const soft = t => t < 0.5 ? 4 * t * t * t : 1 - (-2 * t + 2) ** 3 / 2;
const make = (tag, name, text) => {
    const element = document.createElement(tag);
    if (name) element.className = name;
    if (text) element.textContent = text;
    return element;
};

/** The texts of an element in a row, with a break between its blocks, so a search never joins two of them. */
function words(element) {
    const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT, node => node.parentElement.closest('button') ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT);
    const pieces = [];
    let [text, block] = ['', null];
    while (walker.nextNode()) {
        const node = walker.currentNode;
        if (!node.data) continue;
        const mine = node.parentElement.closest('p, li, td, th, h1, h2, h3, h4, h5, h6, blockquote, pre, header, div');
        if (block && mine !== block) text += '\n';
        block = mine;
        pieces.push([text.length, node]);
        text += node.data;
    }
    return { text, pieces };
}
function spot({ pieces }, at) {
    let [low, high] = [0, pieces.length - 1];
    while (low < high) {
        const middle = Math.ceil((low + high) / 2);
        if (pieces[middle][0] <= at) low = middle;
        else high = middle - 1;
    }
    const [from, node] = pieces[low];
    return [node, clamp(at - from, 0, node.length)];
}
function stretch(list, from, to) {
    const range = document.createRange();
    range.setStart(...spot(list, from));
    range.setEnd(...spot(list, to));
    return range;
}

/** Pages, turning, address, keys and search of the open book. */
export function reader({ main, still, changed }) {
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });

    let [box, view, flow, leaves] = [null, null, null, null];
    // page width, room between two pages, height, pages side by side, pages in all
    let [wide, steg, high, side, total] = [0, 0, 0, 1, 0];
    // paragraphs in order: element, id, page and height of their start
    let [blocks, paras, entries] = [[], [], []];
    let [at, own, dirty, ready] = [0, '', false, false];
    // what the reader is at, kept when the window changes: paragraph (or none) and place in its text
    let place = { p: null, ab: 0 };
    let turning = null;
    let measured = '';
    let marks = { needle: '', hits: [], here: -1 };
    const flowed = new MutationObserver(() => { dirty = true; });

    const step = () => wide + steg;
    const spread = page => page - page % side;
    const texts = new WeakMap();
    const textOf = element => {
        if (!texts.has(element)) texts.set(element, words(element));
        return texts.get(element);
    };

    /* ---------- cutting into pages ---------- */
    const pageOf = rect => Math.floor((rect.left - view.getBoundingClientRect().left + view.scrollLeft + 1) / step());
    function measure() {
        const style = getComputedStyle(flow);
        side = Math.max(1, parseInt(style.columnCount, 10) || 1);
        steg = parseFloat(style.columnGap) || 0;
        const room = view.parentElement.clientWidth - 2 * parseFloat(getComputedStyle(view).left);
        wide = Math.floor((room - steg * (side - 1)) / side);
        high = Math.floor(view.clientHeight);
        box.style.setProperty('--weite', `${wide * side + steg * (side - 1)}px`);
        box.style.setProperty('--spalte', `${wide}px`);
        box.style.setProperty('--hoch', `${high}px`);
        // an even number of pages, else the last one could not lie on the left
        box.removeAttribute('data-ungerade');
        const count = () => Math.max(1, Math.round((view.scrollWidth + steg) / step()));
        total = count();
        if (total % side) box.setAttribute('data-ungerade', '');
        blocks = [...flow.children].filter(b => !b.classList.contains('ende')).map(element => {
            const first = element.getClientRects()[0] ?? element.getBoundingClientRect();
            return { element, id: element.dataset.p ?? null, page: pageOf(first), top: first.top - view.getBoundingClientRect().top };
        });
        paras = blocks.filter(b => b.id);
        entries = [...flow.querySelectorAll('.verzeichnis a[data-ziel]')];
        const pages = new Map(paras.map(p => [p.id, p.page]));
        for (const a of entries) a.dataset.s = (pages.get(a.dataset.ziel) ?? 0) + 1;
        dirty = false;
        measured = `${box.clientWidth} ${box.clientHeight}`;
    }

    // the paragraph a page starts within, and how far into its text
    const onPage = page => blocks.findLast(b => b.page < page || (b.page === page && b.top < 2));
    function startOf(page) {
        const block = onPage(page);
        if (!block) return { p: null, ab: 0 };
        if (!block.id) return { p: null, ab: Math.max(0, entries.findIndex(a => pageOf(a.getClientRects()[0] ?? a.getBoundingClientRect()) >= page)) };
        if (block.page === page) return { p: block.id, ab: 0 };
        const list = textOf(block.element);
        let [low, top] = [0, list.text.length - 1];
        while (low < top) {
            const middle = (low + top) >> 1;
            const rect = stretch(list, middle, middle + 1).getBoundingClientRect();
            if (rect.height && pageOf(rect) >= page) top = middle;
            else low = middle + 1;
        }
        return { p: block.id, ab: low };
    }
    function pageFor({ p, ab }) {
        if (!p) {
            const entry = ab > 0 ? entries[ab] : null;
            return entry ? pageOf(entry.getClientRects()[0]) : 0;
        }
        const block = paras.find(b => b.id === p);
        if (!block) return 0;
        if (!(ab > 0)) return block.page;
        const list = textOf(block.element);
        const from = clamp(ab, 0, Math.max(0, list.text.length - 1));
        const rect = stretch(list, from, from + 1).getBoundingClientRect();
        return rect.height ? pageOf(rect) : block.page;
    }

    /* ---------- heads and numbers of the pages ---------- */
    const headOf = page => {
        const block = onPage(page);
        if (block?.id && (block.page < page)) return `${block.element.dataset.titel}, Fortsetzung`;
        const first = paras.find(b => b.page === page);
        // a chapter that begins here says its name itself
        if (first?.element.querySelector('.teil')) return box.dataset.name || '';
        return (first ?? (block?.id ? block : null))?.element.dataset.teil || box.dataset.name || '';
    };
    const label = () => side === 2 && at + 1 < total ? `Seite ${at + 1} und ${at + 2} von ${total}` : `Seite ${at + 1} von ${total}`;
    function dress() {
        for (const [k, name] of [[0, 'l'], [1, 'r']]) {
            const page = at + k;
            const shown = k < side && page < total;
            const [head, number] = [box.querySelector(`.kopf-${name}`), box.querySelector(`.zahl-${name}`)];
            if (head) head.textContent = shown && page > 0 ? headOf(page) : '';
            if (number) number.textContent = shown ? page + 1 : '';
        }
        const [back, forth] = ['zurueck', 'vor'].map(way => box.querySelector(`[data-blatt="${way}"]`));
        if (back) back.disabled = at === 0;
        if (forth) forth.disabled = at + side >= total;
        const told = box.querySelector('[data-stand]');
        if (told && told.textContent !== label()) told.textContent = label();
        for (const a of document.querySelectorAll('#register a[data-abschnitt]')) {
            const mine = a.dataset.abschnitt === (place.p ? chapterOf(place.p) : '');
            if (mine) a.setAttribute('aria-current', 'location');
            else a.removeAttribute('aria-current');
        }
    }
    const chapterOf = id => {
        const links = [...document.querySelectorAll('#register a[data-abschnitt]')].map(a => a.dataset.abschnitt).filter(Boolean);
        const order = paras.map(b => b.id);
        const mine = order.indexOf(id);
        return links.findLast(first => order.indexOf(first) >= 0 && order.indexOf(first) <= mine) ?? '';
    };

    /* ---------- the address ---------- */
    const query = () => new URLSearchParams(location.search);
    const home = () => new URL(box.dataset.adresse, location.href).pathname;
    const inBook = () => location.pathname.startsWith('/gesetze/buch/');
    function asked() {
        const q = query();
        return { p: q.get('p') || (inBook() ? null : box.dataset.p) || null, ab: parseInt(q.get('ab') ?? '', 10) || 0 };
    }
    function remember() {
        const q = new URLSearchParams();
        if (place.p) q.set('p', place.p);
        if (place.ab > 0) q.set('ab', place.ab);
        if (marks.needle) q.set('q', marks.needle);
        const text = q.toString();
        const to = `${home()}${text ? `?${text}` : ''}`;
        if (to === location.pathname + location.search) return;
        // the address of one paragraph belongs to this one only: the shell hears that one has left it
        if (!inBook() && window.Blazor?.navigateTo) {
            if (place.p === box.dataset.p && !place.ab && !marks.needle) return;
            window.Blazor.navigateTo(to, { replaceHistoryEntry: true });
        } else if (window.nooseReplaceState) window.nooseReplaceState(to);
        else history.replaceState(history.state, '', to);
        own = to;
    }

    /* ---------- a page as a picture of itself, for the leaf ---------- */
    // the pieces of a part of the book, small enough to leave out those of other pages
    const parts = element => [...element.querySelectorAll(':scope > :not(ol, .dokument-html), :scope > ol > li, :scope > .dokument-html')].flatMap(part =>
        part.classList.contains('dokument-html') && part.children.length && ![...part.childNodes].some(n => n.nodeType === Node.TEXT_NODE && n.data.trim()) ? [...part.children] : [part]);
    function face(page) {
        const paper = make('div', `papier ${side === 1 ? 'einzeln' : page % 2 ? 'rechts' : 'links'}`);
        if (page < 0 || page >= total) return paper;
        const first = onPage(page) ?? blocks.find(b => b.page === page);
        if (first) {
            const window_ = make('div', 'fenster kopie');
            const text = make('div', 'fluss');
            const push = make('div', 'vorschub');
            text.append(push);
            // only what stands on this page: a copy of a long part would cost the first pictures of the turn
            let start = null;
            for (const { element } of blocks.slice(blocks.indexOf(first), blocks.findLastIndex(b => b.page <= page) + 1)) {
                const copy = element.cloneNode(true);
                const copies = parts(copy);
                let any = false;
                parts(element).forEach((part, i) => {
                    const rects = part.getClientRects();
                    if (rects.length && pageOf(rects[0]) <= page && pageOf(rects[rects.length - 1]) >= page) {
                        any = true;
                        if (start) return;
                        start = { page: pageOf(rects[0]), top: rects[0].top - view.getBoundingClientRect().top };
                        copies[i].style.marginTop = '0';
                        copy.style.marginTop = '0';
                        copy.style.breakBefore = 'auto';
                    } else copies[i].remove();
                });
                if (any) text.append(copy);
            }
            for (const element of text.querySelectorAll('[id]')) element.removeAttribute('id');
            push.style.height = `${Math.max(0, start?.top ?? 0)}px`;
            text.style.transform = `translateX(${-(page - (start?.page ?? page)) * step()}px)`;
            window_.append(text);
            paper.append(window_);
        }
        paper.append(make('span', 'kopf-text', page > 0 ? headOf(page) : ''), make('span', 'zahl', `${page + 1}`));
        return paper;
    }
    function strips(front, back, count = side === 1 ? 6 : STRIPS) {
        const width = leaves.clientWidth / side;
        const list = [];
        let parent = null;
        for (let i = 0; i < count; i++) {
            const strip = make('div', i < count - 1 ? 'streif' : 'streif kante');
            const [l, r] = [Math.round(width * i / count), Math.round(width * (i + 1) / count)];
            strip.style.cssText = `left:${i ? Math.round(width / count * i) - Math.round(width / count * (i - 1)) : 0}px;width:${r - l + (i < count - 1 ? 0.6 : 0)}px`;
            for (const [name, page, from] of [['vorder', front, l], ['rueck', back, width - r]]) {
                const half = make('div', `seite-${name}`);
                const copy = i ? page.cloneNode(true) : page;
                copy.style.width = `${width}px`;
                copy.style.left = `${-from}px`;
                half.append(copy, make('i', 'glanz'));
                strip.append(half);
            }
            if (parent) parent.append(strip);
            parent = strip;
            list.push([strip, ...strip.querySelectorAll(':scope > div > .glanz')]);
        }
        return list;
    }
    // 0 lies on the right, 1 on the left; the free edge goes ahead, so the leaf bends
    function bend(leaf, t) {
        const n = leaf.length;
        let before = 0;
        leaf.forEach(([strip, front, back], i) => {
            const mine = clamp(t * 1.38 - 0.38 * (1 - (i + 1) / n), 0, 1);
            const angle = 180 * mine;
            strip.style.transform = `rotateY(${before - angle}deg)`;
            before = angle;
            const steep = Math.sin(Math.PI * mine);
            front.style.opacity = back.style.opacity = steep.toFixed(3);
        });
    }
    function begin(to, leap = false) {
        finish();
        const from = at;
        const forward = to > from;
        const stage = make('div', `umblatt ${side === 1 ? 'einzeln' : ''}`);
        const cover = forward ? face(from) : face(from + side - 1);
        // the page that stays until the leaf comes down on it
        const stays = make('div', `bleibt ${side === 1 ? '' : forward ? 'links' : 'rechts'}`);
        const [front, back] = side === 1 ? [face(forward ? from : to), make('div', 'papier leer')]
            : forward ? [face(from + 1), face(to)] : [face(to + 1), face(from)];
        const needsStay = side === 2 || !forward;
        if (needsStay) { stays.append(side === 1 ? face(from) : cover, make('i', 'schatten')); stage.append(stays); }
        // a leap turns several leaves: the first shows the page one leaves, the last the one one reaches, those between only lines
        const far = Math.abs(to - from) / side;
        const count = leap ? Math.min(far, 4 + Math.floor(far / 5), 9) : 1;
        const [first, last] = [0, count - 1];
        const hasty = () => make('div', 'papier eilig');
        const list = Array.from({ length: count }, (_, i) => {
            const here = forward ? i === first : i === last;
            const there = side === 1 || (forward ? i === last : i === first);
            const leaf = strips(here ? front : hasty(), there ? (side === 1 ? make('div', 'papier leer') : back) : hasty(), here || there && side === 2 ? undefined : 4);
            const holder = make('div', 'blatt');
            holder.append(leaf[0][0]);
            stage.append(holder);
            return [leaf, holder];
        });
        leaves.replaceChildren(stage);
        turning = { from, to, list, stage, forward, t: 0, time: LEAF + AFTER * (count - 1), shade: stays.querySelector('.schatten') };
        set(to);
        draw(0);
        return turning;
    }
    function draw(t) {
        if (!turning) return;
        turning.t = t;
        const { list, forward, time } = turning;
        if (list.length === 1) bend(list[0][0], forward ? t : 1 - t);
        else {
            list.forEach(([leaf, holder], i) => {
                const mine = soft(clamp((t * time - i * AFTER) / LEAF, 0, 1));
                bend(leaf, forward ? mine : 1 - mine);
                // before it stands upright a leaf lies above those that follow, afterwards below them
                holder.style.zIndex = mine < 0.5 ? list.length - i : list.length + i;
            });
            changed();
        }
        if (turning.shade) turning.shade.style.opacity = (Math.sin(Math.PI * t) * 0.6).toFixed(3);
    }
    function finish() {
        if (!turning) return;
        cancelAnimationFrame(turning.request);
        leaves.replaceChildren();
        turning = null;
        changed();
    }
    function run(from, to, time, then) {
        const mine = turning;
        let start = 0;
        const go = now => {
            if (turning !== mine) return;
            start ||= now;
            const t = clamp((now - start) / time, 0, 1);
            draw(from + (to - from) * (mine.list.length > 1 ? t : soft(t)));
            if (t < 1) mine.request = requestAnimationFrame(go);
            else { finish(); then?.(); }
        };
        mine.request = requestAnimationFrame(go);
    }

    /* ---------- going somewhere ---------- */
    function set(page) {
        at = clamp(spread(page), 0, Math.max(0, spread(total - 1)));
        view.scrollLeft = at * step();
        changed();
    }
    const holds = ({ p, ab }) => { const page = pageFor({ p, ab }); return page >= at && page < at + side; };
    // turning on by hand: the address names the first paragraph that begins here, else the one that goes on
    function settle(target) {
        if (target) place = target;
        else if (!holds(place)) {
            const first = paras.find(b => b.page >= at && b.page < at + side);
            place = first ? { p: first.id, ab: 0 } : startOf(at);
        }
        dress();
        remember();
    }
    function go(page, target, quick = false) {
        const to = clamp(spread(page), 0, spread(Math.max(0, total - 1)));
        if (to === at) { settle(target); return; }
        if (still() || !box.hasAttribute('data-da') || document.hidden) {
            finish();
            set(to);
            settle(target);
            return;
        }
        // keys held down turn faster
        const hurry = quick || !!turning;
        const leap = !hurry && Math.abs(to - at) > side;
        begin(to, leap);
        settle(target);
        run(0, 1, leap ? turning.time : hurry ? TURN * 0.45 : TURN);
    }
    const next = way => { if (at + way * side >= 0 && at + way * side < total) go(at + way * side); };

    /* ---------- search ---------- */
    const lit = 'highlights' in CSS && typeof Highlight === 'function';
    function find(needle, jump) {
        const clean = needle.trim();
        marks = { needle: clean, hits: [], here: -1 };
        if (clean) {
            const low = clean.toLowerCase();
            for (const block of paras) {
                const list = textOf(block.element);
                const text = list.text.toLowerCase().length === list.text.length ? list.text.toLowerCase() : list.text;
                for (let i = text.indexOf(low); i >= 0 && marks.hits.length < MOST; i = text.indexOf(low, i + low.length)) {
                    marks.hits.push({ p: block.id, ab: i, range: stretch(list, i, i + low.length) });
                }
            }
        }
        if (lit) {
            if (marks.hits.length) CSS.highlights.set('treffer', new Highlight(...marks.hits.map(h => h.range)));
            else CSS.highlights.delete('treffer');
        }
        if (jump && marks.hits.length) {
            // on from what one reads
            const order = paras.map(b => b.id);
            const mine = order.indexOf(place.p);
            const from = marks.hits.findIndex(h => { const o = order.indexOf(h.p); return o > mine || (o === mine && h.ab >= place.ab); });
            hit(Math.max(0, from));
        } else tally();
    }
    function hit(i) {
        const count = marks.hits.length;
        if (!count) return;
        marks.here = (i + count) % count;
        const { p, ab, range } = marks.hits[marks.here];
        if (lit) CSS.highlights.set('treffer-hier', new Highlight(range));
        const page = pageOf(range.getClientRects()[0] ?? range.getBoundingClientRect());
        const block = paras.find(b => b.id === p);
        go(page, { p, ab: page === block?.page ? 0 : ab }, true);
        tally();
    }
    function tally() {
        const told = main.querySelector('[data-funde]');
        const count = marks.hits.length;
        const text = !marks.needle ? '' : !count ? 'Kein Treffer' : `${marks.here + 1} von ${count}`;
        if (told && told.textContent !== text) told.textContent = text;
        if (lit && marks.here < 0) CSS.highlights.delete('treffer-hier');
        for (const button of main.querySelectorAll('[data-treffer-weg]')) button.hidden = count < 2;
    }

    /* ---------- hand and keys ---------- */
    const sameBook = a => {
        const to = new URL(a.href, location.href);
        if (to.origin !== location.origin) return null;
        if (to.pathname === home()) return { p: to.searchParams.get('p'), ab: parseInt(to.searchParams.get('ab') ?? '', 10) || 0 };
        const id = /^\/gesetze\/([^/]+)$/.exec(to.pathname)?.[1];
        return id && paras.some(b => b.id === decodeURIComponent(id)) ? { p: decodeURIComponent(id), ab: 0 } : null;
    };
    // the free ground around the book: a press and a click there put it back
    const BUSY = '.mud-dialog, .mud-popover-open, dialog[open], .menu[open]';
    const TAKEN = 'a, button, input, select, textarea, label, summary, output, .kopf, .leiste, #vorschau, [popover], .mud-overlay, .mud-dialog, .mud-snackbar, dialog';
    const free = event => {
        if (!(event.target instanceof Element) || event.target.closest(TAKEN) || document.querySelector(BUSY)) return false;
        const [r, rim] = [box.getBoundingClientRect(), parseFloat(getComputedStyle(box).getPropertyValue('--rand')) || 12];
        const { clientX: x, clientY: y } = event;
        return x < r.left - rim || x > r.right + rim || y < r.top - rim || y > r.bottom + rim;
    };
    // where the press began: a menu may close or a selection end with the same click
    let pressed = false;
    on(document, 'pointerdown', event => { pressed = !!box && ready && event.isPrimary && !event.button && free(event); }, { capture: true });
    const beside = event => event.detail > 0 && pressed && free(event);
    on(document, 'click', event => {
        if (!box || !ready || event.ctrlKey || event.metaKey || event.shiftKey || event.button) return;
        if (!(event.target instanceof Element)) return;
        const way = event.target.closest('[data-blatt]');
        if (way && box.contains(way)) return next(way.dataset.blatt === 'vor' ? 1 : -1);
        const hop = event.target.closest('[data-treffer-weg]');
        if (hop && main.contains(hop)) return hit(marks.here + +hop.dataset.trefferWeg);
        const a = event.target.closest('a[href]');
        if (beside(event)) return main.querySelector('[data-ins-regal]')?.click();
        if (!a || a.target === '_blank' || !(box.contains(a) || a.closest('#register'))) return;
        const target = sameBook(a);
        if (!target) return;
        // the page turns now, the link keeps the history
        const byKey = event.detail === 0;
        queueMicrotask(() => {
            own = '';
            go(pageFor(target), target);
            if (byKey) paras.find(b => b.id === target.p)?.element.querySelector('[tabindex="-1"]')?.focus({ preventScroll: true });
        });
    });
    on(window, 'keydown', event => {
        if (!box || !ready || event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
        const { target, key } = event;
        if (document.querySelector('.mud-dialog, dialog[open], .menu[open]')) return;
        const search = target.id === 'q' && main.contains(target);
        if (search) {
            if (key === 'Escape' && target.value) {
                event.preventDefault();
                target.value = '';
                find('', false);
                remember();
            }
            return;
        }
        if (target.closest?.('input, textarea, select, [contenteditable]')) return;
        if (target !== document.body && target !== main && !box.contains(target) && !target.closest?.('#register, .buchleiste')) return;
        if (key === 'Escape') {
            const back = main.querySelector('[data-ins-regal]');
            if (!back) return;
            event.preventDefault();
            return void back.click();
        }
        const way = { ArrowRight: 1, PageDown: 1, ArrowLeft: -1, PageUp: -1 }[key];
        if (way) {
            event.preventDefault();
            return next(way);
        }
        if (key === 'Home' || key === 'End') {
            event.preventDefault();
            go(key === 'Home' ? 0 : total - 1);
        }
    });
    // Enter goes from hit to hit
    on(main, 'keydown', event => {
        if (!box || event.target.id !== 'q' || event.key !== 'Enter') return;
        event.preventDefault();
        if (event.target.value.trim() !== marks.needle) find(event.target.value, true);
        else hit(marks.here + (event.shiftKey ? -1 : 1));
        remember();
    });
    let typed = 0;
    on(main, 'input', event => {
        if (!box || event.target.id !== 'q') return;
        clearTimeout(typed);
        const field = event.target;
        typed = setTimeout(() => {
            if (!box || !field.isConnected) return;
            find(field.value, true);
            remember();
        }, 220);
    });
    // one page for one turn of the wheel
    let [wheeled, sum] = [0, 0];
    on(main, 'wheel', event => {
        if (!box || !ready || event.ctrlKey || event.shiftKey || !box.contains(event.target)) return;
        event.preventDefault();
        const by = Math.abs(event.deltaY) > Math.abs(event.deltaX) ? event.deltaY : event.deltaX;
        const gone = event.timeStamp - wheeled;
        if (gone < WHEEL) return;
        sum = gone > WHEEL + 240 || Math.sign(by) !== Math.sign(sum) ? by : sum + by;
        if (Math.abs(sum) < 40) return;
        [wheeled, sum] = [event.timeStamp, 0];
        next(Math.sign(by));
    }, { passive: false });
    // the finger holds the leaf
    let hold = null;
    on(main, 'pointerdown', event => {
        if (!box || !ready || event.pointerType !== 'touch' || !event.isPrimary || !box.contains(event.target) || event.target.closest('button, input, summary')) return;
        hold = { x: event.clientX, y: event.clientY, id: event.pointerId, way: 0, time: event.timeStamp };
    });
    on(window, 'pointermove', event => {
        if (!hold || event.pointerId !== hold.id) return;
        const [dx, dy] = [event.clientX - hold.x, event.clientY - hold.y];
        if (!hold.way) {
            if (Math.abs(dy) > 14 && Math.abs(dy) > Math.abs(dx)) return void (hold = null);
            if (Math.abs(dx) < 12) return;
            const way = dx < 0 ? 1 : -1;
            const to = at + way * side;
            if (to < 0 || to >= total) return void (hold = null);
            hold.way = way;
            hold.from = at;
            if (!still()) begin(to);
        }
        if (turning) draw(clamp(-hold.way * dx / (leaves.clientWidth * 0.9), 0, 1));
    }, { passive: true });
    const letGo = event => {
        if (!hold || event.pointerId !== hold.id) return;
        const { way, from, x, time } = hold;
        hold = null;
        if (!way) return;
        const dx = -way * (event.clientX - x);
        const quick = dx > 24 && event.timeStamp - time < 280;
        const over = event.type !== 'pointercancel' && (quick || dx > leaves.clientWidth * 0.28);
        if (!turning) {
            if (over) go(from + way * side);
            return;
        }
        if (over) {
            settle();
            run(turning.t, 1, TURN * 0.55 * (1 - turning.t) + 90);
        } else {
            const back = turning.from;
            run(turning.t, 0, 220, () => { set(back); settle(place); });
        }
    };
    on(window, 'pointerup', letGo);
    on(window, 'pointercancel', letGo);

    // the browser moved the text itself, for its own search or the Tab key: the page around it opens
    function scrolled() {
        if (!box || !ready || turning) return;
        const now = view.scrollLeft;
        if (Math.abs(now - at * step()) < 2) return;
        const middle = Math.floor((now + view.clientWidth / 2) / step());
        const focus = document.activeElement;
        const rect = focus && flow.contains(focus) ? focus.getClientRects()[0] : null;
        finish();
        set(rect ? pageOf(rect) : now > at * step() ? Math.max(middle, at + side) : middle);
        settle();
    }

    /* ---------- the page of the app ---------- */
    function open(element) {
        close();
        box = element;
        [view, flow, leaves] = ['.fenster', '.fluss', '.blaetter'].map(name => box.querySelector(name));
        flowed.observe(flow, { childList: true, subtree: true, characterData: true });
        view.addEventListener('scroll', scrolled, { passive: true });
        sized.observe(view.parentElement);
        layout();
        const q = query().get('q') ?? '';
        const field = main.querySelector('#q');
        if (field && q) field.value = q;
        jump(asked(), q);
    }
    function jump(target, q = marks.needle) {
        place = paras.some(b => b.id === target.p) || !target.p ? target : { p: null, ab: 0 };
        if (box.hasAttribute('data-da')) go(pageFor(place), place);
        else set(pageFor(place));
        if (q !== marks.needle || q) {
            find(q, false);
            // the hit this address leads to
            const i = marks.hits.findIndex(h => h.p === place.p && h.ab >= place.ab);
            if (i >= 0) hit(i);
        }
        dress();
        own = location.pathname + location.search;
    }
    function layout() {
        if (!view.parentElement.clientWidth) return;
        measure();
        ready = wide > 40 && high > 40;
        set(pageFor(place));
        dress();
        changed();
    }
    const sized = new ResizeObserver(() => {
        if (!box || measured === `${box.clientWidth} ${box.clientHeight}`) return;
        finish();
        layout();
    });
    document.fonts?.ready.then(() => { if (box) { finish(); layout(); } });

    function close() {
        if (!box) return;
        finish();
        flowed.disconnect();
        sized.disconnect();
        view.removeEventListener('scroll', scrolled);
        clearTimeout(typed);
        if (lit) for (const name of ['treffer', 'treffer-hier']) CSS.highlights.delete(name);
        [box, view, flow, leaves, blocks, paras, entries] = [null, null, null, null, [], [], []];
        [at, own, ready, hold] = [0, '', false, null];
        place = { p: null, ab: 0 };
        marks = { needle: '', hits: [], here: -1 };
    }

    return {
        /** Takes over the book of the page, or none. */
        read(element) {
            if (!element) return close();
            if (element !== box) return open(element);
            if (dirty) {
                finish();
                for (const b of blocks) texts.delete(b.element);
                layout();
                if (marks.needle) find(marks.needle, false);
            }
            // a step in the history or a link from outside
            if (own !== location.pathname + location.search) jump(asked(), query().get('q') ?? '');
        },
        get there() { return !!box; },
        get ready() { return ready; },
        /** True once its text could be read before the drawing came; then nothing flies over it. */
        get seen() { return !!box && !box.hasAttribute('data-da') && parseFloat(getComputedStyle(box).opacity) > 0.5; },
        get key() { return box?.dataset.buch ?? null; },
        get name() { return box?.dataset.name ?? ''; },
        /** Middle of the open book, one page of it, and how much cover shows around. */
        rect() {
            if (!box || !ready) return null;
            const r = box.getBoundingClientRect();
            return { window: `${innerWidth} ${innerHeight}`, x: r.left + r.width / 2, y: r.top + r.height / 2, page: r.width / side, high: r.height, pages: side, margin: parseFloat(getComputedStyle(box).getPropertyValue('--rand')) || 12 };
        },
        /** How much of the book lies on the left. */
        share() {
            // the edges of the sheets follow a leap
            const now = turning?.list.length > 1 ? turning.from + (turning.to - turning.from) * turning.t : at;
            return total > side ? now / (total - side) : 0;
        },
        /** Hidden while the book is in the air, then faded in. */
        hide(gone) {
            if (!box) return;
            box.toggleAttribute('data-flug', gone);
            if (!gone) { box.style.removeProperty('opacity'); box.setAttribute('data-da', ''); }
        },
        show(light) { if (box) box.style.opacity = light; },
        end() { end.abort(); close(); },
    };
}
