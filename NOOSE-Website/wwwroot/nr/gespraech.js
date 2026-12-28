// A conversation keeps the reader's place: older lines above move nothing, new ones are followed from the bottom.
// The page scrolls, or a box around the lines where the layout gives it a height of its own.
// room below the last line that still counts as the bottom
const BOTTOM = 48;

export function attach(list) {
    const root = document.documentElement;
    const end = new AbortController();
    const frame = list.closest('.redewechsel');
    // the browser would move the page a second time
    const kept = new Map();
    const still = element => {
        if (kept.has(element)) return;
        kept.set(element, element.style.overflowAnchor);
        element.style.overflowAnchor = 'none';
    };
    let [anchor, top, bottom, last, length] = [null, 0, false, null, 0];

    // the layout changes with the width
    function box() {
        for (let at = list; at && at !== document.body; at = at.parentElement) {
            if (/auto|scroll/.test(getComputedStyle(at).overflowY)) return at;
        }
        return null;
    }
    const lines = () => list.querySelectorAll('[data-zeile]');
    const shown = () => list.getClientRects().length > 0;
    function newest() {
        const all = lines();
        const line = all[all.length - 1] ?? null;
        return [line, line?.textContent.length ?? 0];
    }
    // on phones the picture stays above the page
    const covered = () => matchMedia('(max-width: 56rem)').matches ? Math.max(0, document.getElementById('buehne')?.getBoundingClientRect().bottom ?? 0) : 0;
    const edges = own => own ? own.getBoundingClientRect() : { top: covered(), bottom: innerHeight };
    const atEnd = own => own ? list.getBoundingClientRect().bottom <= edges(own).bottom + BOTTOM
        : innerHeight + scrollY >= root.scrollHeight - BOTTOM;
    function remember() {
        if (!shown()) return;
        const own = box();
        still(own ?? root);
        const from = edges(own).top;
        anchor = [...lines()].find(line => line.getBoundingClientRect().bottom > from) ?? null;
        top = anchor?.getBoundingClientRect().top ?? 0;
        bottom = atEnd(own);
        [last, length] = newest();
        if (bottom) frame?.removeAttribute('data-neues');
    }
    function toEnd() {
        if (!shown()) return;
        const own = box();
        if (own) own.scrollTop = own.scrollHeight;
        else {
            // a high field below must not push the newest line out
            const line = newest()[0];
            const head = covered() || parseFloat(getComputedStyle(root).scrollPaddingTop) || 0;
            const foot = root.scrollHeight - innerHeight;
            scrollTo({ top: line && frame ? Math.min(foot, line.getBoundingClientRect().top + scrollY - head - 16) : foot, behavior: 'instant' });
        }
        remember();
    }
    const observer = new MutationObserver(() => {
        if (!shown()) return;
        const own = box();
        const moved = anchor?.isConnected ? anchor.getBoundingClientRect().top - top : 0;
        if (moved) (own ?? window).scrollBy({ top: moved, behavior: 'instant' });
        const [line, size] = newest();
        // the first lines open where the page stands
        if (last && (line !== last || size !== length)) {
            if (bottom) return toEnd();
            if (line !== last && last.isConnected) frame?.setAttribute('data-neues', '');
        }
        remember();
    });
    observer.observe(list, { childList: true, subtree: true, characterData: true });
    // a picture arrives after its line
    list.addEventListener('load', () => { if (bottom) toEnd(); }, { capture: true, signal: end.signal });
    // a box does not bubble its scrolling
    addEventListener('scroll', remember, { passive: true, capture: true, signal: end.signal });
    addEventListener('resize', () => { if (bottom) toEnd(); }, { signal: end.signal });
    frame?.addEventListener('click', event => { if (event.target.closest('.nach-unten')) toEnd(); }, { signal: end.signal });
    // Enter saves a changed line, so it must not break it
    frame?.addEventListener('keydown', event => {
        if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.target.closest('[data-enter]')) event.preventDefault();
    }, { signal: end.signal });
    remember();

    return {
        toEnd,
        // back to the field after a question was put there
        schreiben(id) { document.getElementById(id)?.focus({ preventScroll: true }); },
        // back to the message whose field just closed
        zurueck(index) { lines()[index]?.querySelector('.tun :is(button, summary)')?.focus({ preventScroll: true }); },
        dispose() {
            end.abort();
            observer.disconnect();
            kept.forEach((before, element) => { element.style.overflowAnchor = before; });
        },
    };
}
