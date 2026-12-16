// warm on hover

const DELAY_MS = 80;
const REPEAT_MS = 8000;
const MAX_UNKNOWN = 500;
const LINK = 'a[href^="/"]';

let dotnet = null;
let installed = false;
let pending = null;
let lastPointer = 'mouse';
const lastWarm = new Map();
const unknown = new Set();

function saveData() {
    return !!(navigator.connection && navigator.connection.saveData);
}

function pathOf(link) {
    const href = link.getAttribute('href');
    // plain paths only
    if (!href || href.startsWith('//') || href.includes('?') || href.includes('#')) {
        return null;
    }
    return href;
}

function cancel() {
    if (pending) {
        clearTimeout(pending.timer);
        pending = null;
    }
}

function warm(path) {
    if (!dotnet || saveData() || unknown.has(path) || path === location.pathname) {
        return;
    }
    const now = performance.now();
    const last = lastWarm.get(path);
    if (last !== undefined && now - last < REPEAT_MS) {
        return;
    }
    lastWarm.set(path, now);
    dotnet.invokeMethodAsync('WarmAsync', path).then(known => {
        if (known === false) {
            if (unknown.size >= MAX_UNKNOWN) unknown.clear();
            unknown.add(path);
        }
    }).catch(() => { });
}

function schedule(link) {
    if (pending && pending.link === link) {
        return;
    }
    cancel();
    const path = pathOf(link);
    if (!path) {
        return;
    }
    pending = { link, timer: setTimeout(() => { pending = null; warm(path); }, DELAY_MS) };
}

function onEnter(e) {
    if (e.pointerType !== 'mouse' || !(e.target instanceof Element)) {
        return;
    }
    const link = e.target.closest(LINK);
    if (link) {
        schedule(link);
    }
}

function onLeave(e) {
    if (pending && e.target === pending.link) {
        cancel();
    }
}

function onFocus(e) {
    // no touch focus
    if (lastPointer !== 'mouse' || !(e.target instanceof Element)) {
        return;
    }
    const link = e.target.closest(LINK);
    if (link) {
        schedule(link);
    }
}

function install() {
    if (installed) {
        return;
    }
    installed = true;
    document.addEventListener('pointerdown', e => { lastPointer = e.pointerType; }, true);
    document.addEventListener('pointerenter', onEnter, true);
    document.addEventListener('pointerleave', onLeave, true);
    document.addEventListener('focusin', onFocus, true);
    document.addEventListener('focusout', onLeave, true);
}

/** Connects the warmer; called once per circuit after the first interactive render. */
export function connect(ref) {
    dotnet = ref;
    install();
}

/** Disconnects when the layout goes away. */
export function disconnect() {
    cancel();
    dotnet = null;
}
