// click needs gesture
function standalone() {
    return window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
}

export function state() {
    return { installed: standalone(), canPrompt: !!window.nooseInstallPrompt };
}

export function init(host, dotnet) {
    const changed = () => dotnet.invokeMethodAsync('Changed', state()).catch(() => { /* ignore */ });
    const click = async () => {
        const prompt = window.nooseInstallPrompt;
        if (!prompt) { return; }
        window.nooseInstallPrompt = null;
        try {
            await prompt.prompt();
            await prompt.userChoice;
        } catch (e) { /* ignore */ }
        changed();
    };
    host.addEventListener('click', click);
    window.addEventListener('noose-installable', changed);
    host.nooseHandy = { click: click, changed: changed };
    return state();
}

export function dispose(host) {
    const handlers = host && host.nooseHandy;
    if (!handlers) { return; }
    host.removeEventListener('click', handlers.click);
    window.removeEventListener('noose-installable', handlers.changed);
    host.nooseHandy = null;
}
