// command palette interop
let commandPaletteHandler = null;

export function registerCommandPalette(dotnetRef) {
    // dedup
    unregisterCommandPalette();
    commandPaletteHandler = (e) => {
        if ((e.ctrlKey || e.metaKey) && (e.key === 'k' || e.key === 'K')) {
            e.preventDefault();
            dotnetRef.invokeMethodAsync('Open');
            return;
        }
        if (e.key === '/' && !e.ctrlKey && !e.metaKey && !e.altKey && !isTyping(e.target)
            && !document.querySelector('.mud-dialog, dialog[open]')) {
            e.preventDefault();
            const field = document.querySelector('[data-suchfeld]');
            if (field) { field.focus(); } else { dotnetRef.invokeMethodAsync('OpenSearch'); }
        }
    };
    window.addEventListener('keydown', commandPaletteHandler);
}

export function unregisterCommandPalette() {
    if (commandPaletteHandler) {
        window.removeEventListener('keydown', commandPaletteHandler);
        commandPaletteHandler = null;
    }
}

// native search dialog
export function openSearch(dialog) {
    if (!dialog) { return; }
    if (!dialog.open) {
        dialog.showModal();
        turnGlobe(dialog);
    }
    // backdrop closes
    dialog.onclick = (e) => { if (e.target === dialog) { dialog.close(); } };
    const input = dialog.querySelector('input');
    input.value = '';
    input.focus();
}

async function turnGlobe(dialog) {
    const canvas = dialog.querySelector('canvas');
    if (!canvas) { return; }
    const { turn } = await import('./nr/globus.js');
    if (!dialog.open) { return; }
    dialog.addEventListener('close', turn(canvas), { once: true });
}

export function closeSearch(dialog) {
    if (dialog?.open) { dialog.close(); }
}

export function showActiveHit(dialog) {
    requestAnimationFrame(() => dialog?.querySelector('a.an')?.scrollIntoView({ block: 'nearest' }));
}

export function scrollToElement(element) {
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches || !!document.querySelector('.nr.calm');
    element?.scrollIntoView({ behavior: calm ? 'instant' : 'smooth', block: 'start' });
}

// late neighbours push it away
export function holdInView(element) {
    if (!element) { return; }
    const jump = () => element.scrollIntoView({ behavior: 'instant', block: 'start' });
    const watch = new ResizeObserver(jump);
    const stop = () => watch.disconnect();
    for (const box of element.parentElement.children) { watch.observe(box); }
    for (const act of ['wheel', 'touchstart', 'pointerdown', 'keydown']) { addEventListener(act, stop, { once: true, passive: true }); }
    setTimeout(stop, 2500);
    jump();
}

// C# decides meaning
let shortcutHandler = null;
let chordTimer = null;

// never steal a keystroke the agent is typing into something
function isTyping(target) {
    if (!target) { return false; }
    const tag = target.tagName;
    return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || target.isContentEditable === true;
}

export function registerShortcuts(dotnetRef) {
    unregisterShortcuts();
    shortcutHandler = (e) => {
        if (e.ctrlKey || e.metaKey || e.altKey || isTyping(e.target) || e.isComposing) { return; }

        // second letter of a chord, while the window is open
        if (chordTimer !== null) {
            clearTimeout(chordTimer);
            chordTimer = null;
            if (e.key.length === 1) {
                e.preventDefault();
                dotnetRef.invokeMethodAsync('Chord', e.key);
            }
            return;
        }

        if (e.key === 'g' || e.key === 'G') {
            e.preventDefault();
            // 1.2 s is long enough to think and short enough not to swallow the next real keystroke
            chordTimer = setTimeout(() => { chordTimer = null; }, 1200);
            return;
        }
        if (e.key === '?' || e.key === 'n' || e.key === 'N' || e.key === 'e' || e.key === 'E') {
            e.preventDefault();
            dotnetRef.invokeMethodAsync('Press', e.key === '?' ? '?' : e.key.toLowerCase());
        }
    };
    window.addEventListener('keydown', shortcutHandler);
}

export function unregisterShortcuts() {
    if (chordTimer !== null) {
        clearTimeout(chordTimer);
        chordTimer = null;
    }
    if (shortcutHandler) {
        window.removeEventListener('keydown', shortcutHandler);
        shortcutHandler = null;
    }
}
