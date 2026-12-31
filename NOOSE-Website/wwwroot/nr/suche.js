// App.razor wipes too
const KEY = 'noose-suchen';
const KEEP = 5;

function read(owner) {
    try {
        const kept = JSON.parse(localStorage.getItem(KEY));
        // owner only
        return kept?.owner === owner && Array.isArray(kept.texts) ? kept.texts.filter(text => typeof text === 'string') : [];
    } catch {
        return [];
    }
}

/** The texts, newest first. */
export const letzte = owner => read(owner);

export function merken(owner, text) {
    const texts = [text, ...read(owner).filter(old => old.toLowerCase() !== text.toLowerCase())].slice(0, KEEP);
    // sign-out wins
    if (window.nooseEntwuerfeGesperrt !== true) try { localStorage.setItem(KEY, JSON.stringify({ owner, texts })); } catch { /* ignore */ }
    return texts;
}

export function vergessen() {
    try { localStorage.removeItem(KEY); } catch { /* ignore */ }
}
