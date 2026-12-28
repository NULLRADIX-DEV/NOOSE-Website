// Copy deterrents for the applicant questionnaire.
// NOT a security control: the questions are in the DOM, so devtools, "save as" or a screenshot
// with OCR always get them. This only stops convenient copying (select + Ctrl+C, right-click,
// Ctrl+P), which is the case that actually happens.

const BLOCKED_KEYS = new Set(['c', 'x', 'a', 'p', 's']);
const SWALLOWED = ['selectstart', 'copy', 'cut', 'dragstart', 'contextmenu'];

// handles stay on the JS side so no object reference has to cross the interop boundary
const active = new Map();

// Typing must keep working, so only the shortcuts are swallowed - never keydown wholesale.
function onKeyDown(event) {
    if (!event.ctrlKey && !event.metaKey) {
        return;
    }
    if (BLOCKED_KEYS.has(event.key?.toLowerCase())) {
        event.preventDefault();
        event.stopPropagation();
    }
}

function swallow(event) {
    event.preventDefault();
}

/// Attach the deterrents to a container; repeated calls for the same id are a no-op.
export function schuetzen(containerId) {
    const container = document.getElementById(containerId);
    if (!container || active.has(containerId)) {
        return;
    }
    // capture phase so a MudBlazor handler cannot swallow the event first
    container.addEventListener('keydown', onKeyDown, true);
    SWALLOWED.forEach(name => container.addEventListener(name, swallow, true));
    active.set(containerId, container);
}

// one listener per container, taken off by its controller
const listening = new Map();

const step = (container, to) => container.querySelector(`[data-schritt="${to}"]:not(:disabled)`)?.click();

// up and down between the answers; radio buttons move their own choice once one of them has the focus
function walk(choices, by) {
    const at = choices.indexOf(document.activeElement);
    if (at >= 0 && choices[at].type === 'radio') {
        return false;
    }
    const picked = Math.max(0, choices.findIndex(choice => choice.checked));
    const next = at < 0 ? picked : (at + by + choices.length) % choices.length;
    choices[next]?.focus({ preventScroll: true });
    return choices.length > 0;
}

function onPress(event, containerId) {
    const container = document.getElementById(containerId);
    if (!container || event.defaultPrevented || event.repeat || event.altKey || event.metaKey || event.shiftKey) {
        return;
    }
    const target = event.target;
    // keys typed elsewhere belong to whatever has the focus there
    if (document.querySelector('.mud-dialog, dialog[open]') || (target !== document.body && target.id !== 'inhalt' && !container.contains(target))) {
        return;
    }
    if (target.matches?.('textarea')) {
        if (event.key === 'Enter' && event.ctrlKey) {
            event.preventDefault();
            step(container, 'vor');
        }
        return;
    }
    if (event.ctrlKey) {
        return;
    }
    const choices = [...container.querySelectorAll('[data-wahl]')].filter(choice => !choice.matches(':disabled'));
    if (/^[1-9]$/.test(event.key)) {
        const choice = choices[+event.key - 1];
        if (choice) {
            event.preventDefault();
            choice.focus({ preventScroll: true });
            choice.click();
        }
        return;
    }
    switch (event.key) {
        case 'ArrowRight':
        case 'ArrowLeft':
            event.preventDefault();
            step(container, event.key === 'ArrowRight' ? 'vor' : 'zurueck');
            break;
        case 'ArrowDown':
        case 'ArrowUp':
            if (walk(choices, event.key === 'ArrowDown' ? 1 : -1)) {
                event.preventDefault();
            }
            break;
        case 'Enter':
            // a button or a link does its own
            if (!target.closest?.('button, a, summary')) {
                event.preventDefault();
                step(container, 'vor');
            }
            break;
        case 'm':
        case 'M':
            container.querySelector('[data-merken]:not(:disabled)')?.click();
            break;
    }
}

/// Digits pick an answer, arrows and Enter go through the questions; repeated calls for the same id are a no-op.
export function tasten(containerId) {
    if (listening.has(containerId)) {
        return;
    }
    const end = new AbortController();
    window.addEventListener('keydown', event => onPress(event, containerId), { capture: true, signal: end.signal });
    listening.set(containerId, end);
}

/// Detach again; safe to call for an unknown or already-released id.
export function freigeben(containerId) {
    listening.get(containerId)?.abort();
    listening.delete(containerId);
    const container = active.get(containerId);
    if (!container) {
        return;
    }
    container.removeEventListener('keydown', onKeyDown, true);
    SWALLOWED.forEach(name => container.removeEventListener(name, swallow, true));
    active.delete(containerId);
}
