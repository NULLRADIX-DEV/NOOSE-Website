// The last searches of an agent, kept in this browser alone and wiped with the drafts on sign-out (App.razor).
const KEY = 'noose-suchen';
const KEEP = 5;

function read(owner) {
    try {
        const kept = JSON.parse(localStorage.getItem(KEY));
        // another agent at this computer sees none of it
        return kept?.owner === owner && Array.isArray(kept.texts) ? kept.texts.filter(text => typeof text === 'string') : [];
    } catch {
        return [];
    }
}

/** The texts, newest first. */
export const letzte = owner => read(owner);

export function merken(owner, text) {
    const texts = [text, ...read(owner).filter(old => old.toLowerCase() !== text.toLowerCase())].slice(0, KEEP);
    // the sign-out has the last word
    if (window.nooseEntwuerfeGesperrt !== true) try { localStorage.setItem(KEY, JSON.stringify({ owner, texts })); } catch { /* ignore */ }
    return texts;
}

export function vergessen() {
    try { localStorage.removeItem(KEY); } catch { /* ignore */ }
}
