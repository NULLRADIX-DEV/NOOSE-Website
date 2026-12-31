const BOTTOM = 48;

export function attach(list) {
    const root = document.documentElement;
    const end = new AbortController();
    const frame = list.closest('.redewechsel');
    // no scroll anchoring
    const kept = new Map();
    const still = element => {
        if (kept.has(element)) return;
        kept.set(element, element.style.overflowAnchor);
        element.style.overflowAnchor = 'none';
    };
    let [anchor, top, bottom, last, length, edited] = [null, 0, false, null, 0, null];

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
            const line = newest()[0];
            const head = covered() || parseFloat(getComputedStyle(root).scrollPaddingTop) || 0;
            const foot = root.scrollHeight - innerHeight;
            scrollTo({ top: line && frame ? Math.min(foot, line.getBoundingClientRect().top + scrollY - head - 16) : foot, behavior: 'instant' });
        }
        remember();
    }
    // a field starts at its first line
    function opened(own) {
        const field = list.querySelector('.aendern:has(.ql-editor, textarea)');
        if (field === edited) return false;
        edited = field;
        if (!field || !own) return false;
        own.scrollBy({ top: field.getBoundingClientRect().top - edges(own).top, behavior: 'instant' });
        return true;
    }
    const observer = new MutationObserver(() => {
        if (!shown()) return;
        const own = box();
        if (opened(own)) return remember();
        const moved = anchor?.isConnected ? anchor.getBoundingClientRect().top - top : 0;
        if (moved) (own ?? window).scrollBy({ top: moved, behavior: 'instant' });
        const [line, size] = newest();
        if (last && (line !== last || size !== length)) {
            if (bottom && !edited) return toEnd();
            if (line !== last && last.isConnected) frame?.setAttribute('data-neues', '');
        }
        remember();
    });
    observer.observe(list, { childList: true, subtree: true, characterData: true });
    list.addEventListener('load', () => { if (bottom) toEnd(); }, { capture: true, signal: end.signal });
    // scroll never bubbles
    addEventListener('scroll', remember, { passive: true, capture: true, signal: end.signal });
    addEventListener('resize', () => { if (bottom) toEnd(); }, { signal: end.signal });
    frame?.addEventListener('click', event => { if (event.target.closest('.nach-unten')) toEnd(); }, { signal: end.signal });
    // Enter saves
    frame?.addEventListener('keydown', event => {
        if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.target.closest('[data-enter]')) event.preventDefault();
    }, { signal: end.signal });
    // Escape cancels
    frame?.addEventListener('keydown', event => {
        if (event.key !== 'Escape' || event.defaultPrevented || event.isComposing) return;
        event.target.closest('.aendern')?.querySelector('[data-abbrechen]')?.click();
    }, { signal: end.signal });
    remember();

    return {
        toEnd,
        schreiben(id) { document.getElementById(id)?.focus({ preventScroll: true }); },
        zurueck(index) { lines()[index]?.querySelector('.tun > :is(button:last-child, .menu > summary)')?.focus({ preventScroll: true }); },
        dispose() {
            end.abort();
            observer.disconnect();
            kept.forEach((before, element) => { element.style.overflowAnchor = before; });
        },
    };
}
