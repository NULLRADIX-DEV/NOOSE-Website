// phone push, lazy loaded

const OWNER = 'noose-push-owner';
const COOKIE = 'noose-push';

function supported() {
    return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
}

function standalone() {
    return window.matchMedia('(display-mode: standalone)').matches || window.navigator.standalone === true;
}

function apple() {
    return /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
}

async function current() {
    if (!supported()) { return null; }
    const reg = await navigator.serviceWorker.getRegistration('/');
    return reg ? reg.pushManager.getSubscription() : null;
}

function keyBytes(base64url) {
    const base64 = (base64url + '='.repeat((4 - base64url.length % 4) % 4)).replace(/-/g, '+').replace(/_/g, '/');
    const raw = atob(base64);
    const bytes = new Uint8Array(raw.length);
    for (let i = 0; i < raw.length; i++) { bytes[i] = raw.charCodeAt(i); }
    return bytes;
}

// rotated key check
function sameKey(sub, publicKey) {
    const have = sub.options && sub.options.applicationServerKey ? new Uint8Array(sub.options.applicationServerKey) : null;
    const want = keyBytes(publicKey);
    return !!have && have.length === want.length && have.every((b, i) => b === want[i]);
}

// matches server hash
async function hash(endpoint) {
    const digest = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(endpoint));
    return Array.from(new Uint8Array(digest)).map(b => b.toString(16).padStart(2, '0')).join('');
}

function setCookie(value) {
    document.cookie = `${COOKIE}=${value}; path=/; max-age=31536000; samesite=strict` + (location.protocol === 'https:' ? '; secure' : '');
}

function clearCookie() {
    document.cookie = `${COOKIE}=; path=/; max-age=0; samesite=strict`;
}

function input(sub) {
    const json = sub.toJSON();
    return { endpoint: json.endpoint, p256dh: json.keys.p256dh, auth: json.keys.auth, userAgent: navigator.userAgent };
}

export async function state() {
    const ok = supported();
    let sub = null;
    try { sub = ok ? await current() : null; } catch (e) { /* ignore */ }
    return {
        supported: ok,
        needsInstall: apple() && !standalone(),
        permission: ok ? Notification.permission : 'unsupported',
        endpointHash: sub ? await hash(sub.endpoint) : null
    };
}

// click needs gesture
export function init(host, dotnet, publicKey, ownerTag) {
    dispose(host);
    const onClick = async event => {
        if (!event.target.closest('[data-push-enable]')) { return; }
        try {
            const permission = await Notification.requestPermission();
            if (permission !== 'granted') {
                await dotnet.invokeMethodAsync('Failed', permission === 'denied' ? 'denied' : 'dismissed');
                return;
            }
            const reg = await navigator.serviceWorker.register('/sw.js', { scope: '/' });
            await navigator.serviceWorker.ready;
            let sub = await reg.pushManager.getSubscription();
            if (sub && !sameKey(sub, publicKey)) {
                await sub.unsubscribe();
                sub = null;
            }
            if (!sub) {
                sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyBytes(publicKey) });
            }
            localStorage.setItem(OWNER, ownerTag);
            setCookie(await hash(sub.endpoint));
            await dotnet.invokeMethodAsync('Subscribed', input(sub));
        } catch (e) {
            try { await dotnet.invokeMethodAsync('Failed', 'error'); } catch (x) { /* ignore */ }
        }
    };
    host.addEventListener('click', onClick);
    host.noosePush = onClick;
}

export function dispose(host) {
    if (host && host.noosePush) {
        host.removeEventListener('click', host.noosePush);
        host.noosePush = null;
    }
}

// this browser only
export async function unsubscribe() {
    localStorage.removeItem(OWNER);
    clearCookie();
    try {
        const sub = await current();
        if (sub) { await sub.unsubscribe(); }
    } catch (e) { /* ignore */ }
}

// rotated key renew
async function renew(sub, ownerTag, publicKey) {
    try { await sub.unsubscribe(); } catch (e) { /* ignore */ }
    if (localStorage.getItem(OWNER) === ownerTag && Notification.permission === 'granted') {
        try {
            const reg = await navigator.serviceWorker.getRegistration('/');
            if (reg) { return await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyBytes(publicKey) }); }
        } catch (e) { /* ignore */ }
    }
    localStorage.removeItem(OWNER);
    clearCookie();
    return null;
}

// start-up check
export async function reconcile(dotnet, ownerTag, publicKey) {
    let sub = null;
    try { sub = await current(); } catch (e) { /* ignore */ }
    if (!sub) { return; }
    let replaced = null;
    if (publicKey && !sameKey(sub, publicKey)) {
        replaced = await hash(sub.endpoint);
        sub = await renew(sub, ownerTag, publicKey);
        if (!sub) { return; }
    }
    const result = await dotnet.invokeMethodAsync('Reconcile', input(sub), localStorage.getItem(OWNER) === ownerTag, replaced);
    if (result === 'Dropped') {
        localStorage.removeItem(OWNER);
        clearCookie();
        try { await sub.unsubscribe(); } catch (e) { /* ignore */ }
        return;
    }
    setCookie(await hash(sub.endpoint));
    if (result === 'Registered') { localStorage.setItem(OWNER, ownerTag); }
}
