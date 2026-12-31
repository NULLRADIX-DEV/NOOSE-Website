// click-to-ready timing

const QUIET_MS = 300;
const MAX_MS = 20000;
const CLICK_WINDOW_MS = 2500;
const BUSY = '.mud-progress-indeterminate, .mud-skeleton';
const CLICKABLE = 'a[href], button, [role="menuitem"], [role="tab"], .mud-nav-link, .mud-list-item-clickable';

let dotnet = null;
let seq = 0;
let lastClick = null;
let current = null;
let observer = null;
let installed = false;

function root() {
    return document.querySelector('.mud-main-content, #inhalt');
}

function mark(id) {
    try {
        dotnet?.invokeMethodAsync('Mark', id).catch(() => { });
    } catch { /* ignore */ }
}

function tabOf(url) {
    try {
        return new URL(url, location.href).searchParams.get('tab');
    } catch {
        return null;
    }
}

function stop() {
    if (current) {
        clearTimeout(current.timer);
        clearTimeout(current.limit);
        current = null;
    }
}

function schedule(m) {
    clearTimeout(m.timer);
    m.timer = setTimeout(() => check(m), QUIET_MS);
}

function check(m) {
    if (current !== m) {
        return;
    }
    const area = root();
    // still loading
    if ((m.first === null && !m.readyWithoutChange) || (area && area.querySelector(BUSY))) {
        schedule(m);
        return;
    }
    finish(m);
}

function finish(m) {
    stop();
    const ready = Math.round(m.last - m.t0);
    const first = m.first === null ? null : Math.round(m.first - m.t0);
    if (ready < 0 || ready > MAX_MS || !dotnet) {
        return;
    }
    dotnet.invokeMethodAsync('Report', m.seq, m.kind, m.slug, first, ready).catch(() => { });
}

function start(kind, t0, id, slug, readyWithoutChange) {
    stop();
    const m = {
        kind, t0, seq: id, slug: slug ?? null, first: null, last: performance.now(),
        readyWithoutChange: !!readyWithoutChange, timer: 0, limit: 0
    };
    if (!readyWithoutChange) {
        m.last = t0;
    }
    m.limit = setTimeout(() => { if (current === m) stop(); }, MAX_MS);
    current = m;
    schedule(m);
}

function fromClick() {
    const now = performance.now();
    if (lastClick && now - lastClick.ts <= CLICK_WINDOW_MS) {
        const click = lastClick;
        lastClick = null;
        return click;
    }
    const id = ++seq;
    mark(id);
    return { ts: now, seq: id };
}

function onMutations() {
    if (!current) {
        return;
    }
    const now = performance.now();
    if (current.first === null) {
        current.first = now;
    }
    current.last = now;
    schedule(current);
}

function observe() {
    const area = root();
    if (!area || observer?.target === area) {
        return;
    }
    observer?.disconnect();
    observer = new MutationObserver(onMutations);
    observer.target = area;
    observer.observe(area, { childList: true, subtree: true, characterData: true });
}

function patch(name) {
    const original = history[name];
    history[name] = function (state, title, url) {
        const before = location.pathname;
        const beforeTab = tabOf(location.href);
        const result = original.apply(this, arguments);
        try {
            if (url !== undefined && url !== null) {
                observe();
                if (location.pathname !== before) {
                    const click = fromClick();
                    start(1, click.ts, click.seq);
                } else if (name === 'replaceState' && lastClick && tabOf(location.href) !== beforeTab) {
                    const slug = tabOf(location.href);
                    const click = fromClick();
                    // section switch
                    start(2, click.ts, click.seq, slug);
                }
            }
        } catch { /* ignore */ }
        return result;
    };
}

function install() {
    if (installed) {
        return;
    }
    installed = true;
    window.addEventListener('click', e => {
        if (e.button !== 0 || !(e.target instanceof Element) || !e.target.closest(CLICKABLE)) {
            return;
        }
        const id = ++seq;
        lastClick = { ts: e.timeStamp || performance.now(), seq: id };
        mark(id);
    }, true);
    window.addEventListener('popstate', e => {
        observe();
        const id = ++seq;
        mark(id);
        start(1, e.timeStamp || performance.now(), id);
    }, true);
    document.addEventListener('visibilitychange', () => {
        // hidden tabs stall
        if (document.hidden) stop();
    });
    patch('pushState');
    patch('replaceState');
}

function paintTime() {
    const entry = performance.getEntriesByName('first-contentful-paint')[0];
    return entry ? entry.startTime : null;
}

/** Connects the probe; called once per circuit after the first interactive render. */
export function connect(ref) {
    dotnet = ref;
    install();
    observe();
    if (document.hidden) {
        return;
    }
    // since navigation start
    start(3, 0, 0, null, true);
    const paint = paintTime();
    if (current && paint !== null) {
        current.first = paint;
    }
}

/** Disconnects when the layout goes away. */
export function disconnect() {
    stop();
    dotnet = null;
}
