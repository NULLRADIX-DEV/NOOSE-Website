// Arrow keys turn a queue that shows one thing large and the others beside it.
const WAY = { ArrowDown: 'nach', ArrowRight: 'nach', ArrowUp: 'vor', ArrowLeft: 'vor' };

export function attach(root) {
    const end = new AbortController();
    addEventListener('keydown', event => {
        const way = WAY[event.key];
        if (!way || event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
        if (document.querySelector('.mud-dialog, dialog[open], .menu[open]')) return;
        const { target } = event;
        const inside = target === document.body || target.id === 'inhalt' || root.contains(target) || target.closest?.('#register');
        if (!inside || target.closest?.('input, textarea, select, [contenteditable]')) return;
        const button = root.querySelector(`[data-blatt="${way}"]`);
        if (!button || button.disabled) return;
        event.preventDefault();
        button.click();
    }, { signal: end.signal });
    return { dispose: () => end.abort() };
}
