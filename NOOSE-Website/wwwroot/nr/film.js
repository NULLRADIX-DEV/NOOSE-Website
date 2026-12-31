const SEEN = 'karriere-film';
const FADE = 900;
const STUCK = 10;

const dialog = document.getElementById('film');
const again = document.getElementById('film-ansehen');
if (dialog) {
    const first = !seen();
    if (first || location.hash === '#film') visible().then(() => open({ first }));
    if (again) {
        again.parentElement.hidden = false;
        again.addEventListener('click', () => open({ asked: true }));
    }
}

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

function open({ first = false, asked = false }) {
    if (dialog.open) return;
    const [video, go, sound, skip] = ['video', '.los', '.ton', '.ueberspringen'].map(part => dialog.querySelector(part));
    const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
    const shape = matchMedia('(orientation: portrait)').matches ? 'hoch' : 'quer';
    const end = new AbortController();
    const on = (target, type, handler) => target.addEventListener(type, handler, { signal: end.signal });
    let [over, last, still] = [false, -1, 0];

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

    // stuck films let go
    const watch = setInterval(() => {
        still = document.hidden || 'wartet' in dialog.dataset || video.currentTime !== last ? 0 : still + 1;
        last = video.currentTime;
        if (still >= STUCK) skip.hidden = false;
    }, 1000);

    on(go, 'click', start);
    on(skip, 'click', close);
    on(sound, 'click', () => { video.muted = !video.muted; label(); });
    on(video, 'ended', () => { remember(); close(); });
    on(video, 'error', close);
    on(dialog, 'cancel', event => {
        event.preventDefault();
        if (!skip.hidden) close();
    });
    on(dialog, 'close', () => {
        over = true;
        end.abort();
        clearInterval(watch);
        video.pause();
        // stops the download
        video.removeAttribute('src');
        video.removeAttribute('poster');
        video.load();
        delete dialog.dataset.wartet;
    });

    skip.hidden = first;
    sound.hidden = true;
    // Escape stays out
    dialog.setAttribute('closedby', first ? 'none' : 'closerequest');
    dialog.showModal();
    dialog.focus({ preventScroll: true });
    requestAnimationFrame(() => { dialog.dataset.da = ''; });
    if (!asked && (calm || navigator.connection?.saveData)) wait();
    else start();
}
