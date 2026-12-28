// A conversation keeps the reader's place: older lines above move nothing, new ones are followed from the bottom.
// room below the last line that still counts as the bottom
const BOTTOM = 48;

export function attach(list) {
    const root = document.documentElement;
    const before = root.style.overflowAnchor;
    // the browser would move the page a second time
    root.style.overflowAnchor = 'none';
    const end = new AbortController();
    let [anchor, top, bottom, last] = [null, 0, false, null];

    const lines = () => list.querySelectorAll('[data-zeile]');
    const newest = all => {
        const line = all[all.length - 1];
        return line ? `${line.dataset.zeile}:${line.textContent.length}` : null;
    };
    function remember() {
        const all = lines();
        anchor = [...all].find(line => line.getBoundingClientRect().bottom > 0) ?? null;
        top = anchor?.getBoundingClientRect().top ?? 0;
        bottom = innerHeight + scrollY >= root.scrollHeight - BOTTOM;
        last = newest(all);
    }
    const observer = new MutationObserver(() => {
        const moved = anchor?.isConnected ? anchor.getBoundingClientRect().top - top : 0;
        if (moved) scrollBy({ top: moved, behavior: 'instant' });
        // the first lines open where the page stands
        if (bottom && last && newest(lines()) !== last) scrollTo({ top: root.scrollHeight, behavior: 'instant' });
        remember();
    });
    observer.observe(list, { childList: true, subtree: true, characterData: true });
    function toEnd() {
        scrollTo({ top: root.scrollHeight, behavior: 'instant' });
        remember();
    }
    // a picture arrives after its line
    list.addEventListener('load', () => { if (bottom) toEnd(); }, { capture: true, signal: end.signal });
    addEventListener('scroll', remember, { passive: true, signal: end.signal });
    remember();

    return {
        toEnd,
        // back to the field after a question was put there
        schreiben(id) { document.getElementById(id)?.focus({ preventScroll: true }); },
        dispose() {
            end.abort();
            observer.disconnect();
            root.style.overflowAnchor = before;
        },
    };
}
