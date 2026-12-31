const SEEN = 'karriere-film';
const FADE = 900;

const dialog = document.getElementById('film');
if (dialog && (location.hash === '#film' || !seen())) visible().then(() => open(dialog));

// blocked storage: never
function seen() {
    try { return localStorage.getItem(SEEN) !== null; } catch { return true; }
}

function remember() {
    try { localStorage.setItem(SEEN, 'ja'); } catch { /* ignore */ }
}

// background tabs wait
function visible() {
    return new Promise(done => {
        const check = () => {
            if (document.hidden) return;
            document.removeEventListener('visibilitychange', check);
            done();
        };
        document.addEventListener('visibilitychange', check);
        check();
    });
}

function open(dialog) {
    const [video, go, sound, skip] = ['video', '.los', '.ton', '.ueberspringen'].map(part => dialog.querySelector(part));
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    const shape = matchMedia('(orientation: portrait)').matches ? 'hoch' : 'quer';
    let over = false;

    function close() {
        if (over) return;
        over = true;
        delete dialog.dataset.da;
        setTimeout(() => dialog.close(), calm ? 0 : FADE);
    }
    function label() {
        sound.textContent = video.muted ? 'Ton an' : 'Ton aus';
    }
    function wait() {
        video.poster = dialog.dataset[`${shape}Bild`];
        dialog.dataset.wartet = '';
        sound.hidden = true;
    }
    async function play(muted) {
        video.muted = muted;
        try { await video.play(); } catch { return false; }
        return true;
    }
    async function start() {
        delete dialog.dataset.wartet;
        if (!video.hasAttribute('src')) video.src = dialog.dataset[shape];
        const runs = await play(false) || !over && await play(true);
        if (over) return;
        if (!runs) return wait();
        sound.hidden = false;
        label();
    }

    go.addEventListener('click', start);
    skip.addEventListener('click', close);
    sound.addEventListener('click', () => { video.muted = !video.muted; label(); });
    video.addEventListener('ended', close);
    video.addEventListener('error', close);
    dialog.addEventListener('cancel', event => { event.preventDefault(); close(); });
    dialog.addEventListener('close', () => {
        over = true;
        video.pause();
        // stops the download
        video.removeAttribute('src');
        video.load();
        dialog.remove();
    });

    remember();
    dialog.showModal();
    dialog.focus({ preventScroll: true });
    requestAnimationFrame(() => { dialog.dataset.da = ''; });
    if (calm || navigator.connection?.saveData) wait();
    else start();
}
