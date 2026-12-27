// One observer for every list, plus the place a list was left at.
const owners = new Map();
let observer = null;

function shared() {
    observer ??= new IntersectionObserver(entries => {
        for (const entry of entries) {
            if (entry.isIntersecting) owners.get(entry.target)?.invokeMethodAsync('NearEndAsync').catch(() => { });
        }
    }, { rootMargin: '0px 0px 600px 0px' });
    return observer;
}

export function attach(list, owner) {
    const path = location.pathname;
    const key = () => `nr-liste:${location.pathname}${location.search}`;
    const end = new AbortController();
    let [sentinel, queued] = [null, 0];

    const read = () => {
        try {
            return JSON.parse(sessionStorage.getItem(key()));
        } catch {
            return null;
        }
    };
    function save() {
        clearTimeout(queued);
        queued = 0;
        const rows = Number(list.dataset.geladen) || 0;
        // the next page already scrolled
        if (!rows || !list.isConnected || location.pathname !== path) return;
        const row = list.querySelector('.zeile.aktiv')?.dataset.id ?? null;
        try {
            sessionStorage.setItem(key(), JSON.stringify({ rows, y: scrollY, row }));
        } catch { /* ignore */ }
    }
    const later = () => { queued ||= setTimeout(save, 150); };
    addEventListener('scroll', later, { passive: true, signal: end.signal });
    list.addEventListener('pointerover', later, { signal: end.signal });
    list.addEventListener('focusin', later, { signal: end.signal });
    // before the link leaves
    list.addEventListener('click', save, { capture: true, signal: end.signal });

    function drop() {
        if (!sentinel) return;
        observer?.unobserve(sentinel);
        owners.delete(sentinel);
        sentinel = null;
    }

    return {
        recall: () => Number(read()?.rows) || 0,
        restore() {
            const state = read();
            if (!state) return;
            scrollTo({ top: Number(state.y) || 0, behavior: 'instant' });
            const row = state.row && list.querySelector(`.zeile[data-id="${CSS.escape(state.row)}"]`);
            // the stage chooses it as if pointed at
            if (row) requestAnimationFrame(() => row.dispatchEvent(new PointerEvent('pointerover', { bubbles: true, pointerType: 'mouse' })));
        },
        // observing again reports an end that is still in view
        arm(element) {
            drop();
            if (!element) return;
            sentinel = element;
            owners.set(element, owner);
            shared().observe(element);
        },
        dispose() {
            end.abort();
            clearTimeout(queued);
            drop();
        },
    };
}
