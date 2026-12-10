// Ctrl+V into gallery

function bearbeitbar(ziel) {
    return !!ziel && !!ziel.closest && !!ziel.closest('input, textarea, select, [contenteditable=""], [contenteditable="true"]');
}

// skip hidden tabs
function sichtbar(galerie) {
    return galerie.isConnected && galerie.getClientRects().length > 0;
}

// strip data-uri head
function base64(dataUrl) {
    return dataUrl.slice(dataUrl.indexOf(',') + 1);
}

function sende(bilder, ref, maxBytes) {
    for (const bild of bilder) {
        if (bild.size > maxBytes) {
            ref.invokeMethodAsync('OnPhotoTooLarge').catch(() => { });
            continue;
        }
        const leser = new FileReader();
        leser.onload = () => {
            ref.invokeMethodAsync('OnPhotoPastedAsync', base64(String(leser.result)), bild.type || 'image/png')
                .catch(() => { });
        };
        leser.readAsDataURL(bild);
    }
}

export function attach(galerie, ref, maxBytes) {
    if (!galerie || galerie.__nooseFotoEinfuegen) {
        return;
    }
    const handler = (ereignis) => {
        if (bearbeitbar(ereignis.target) || !sichtbar(galerie) || !ereignis.clipboardData) {
            return;
        }
        const bilder = Array.from(ereignis.clipboardData.files || []).filter(d => d.type.startsWith('image/'));
        if (bilder.length === 0) {
            return;
        }
        ereignis.preventDefault();
        sende(bilder, ref, maxBytes);
    };
    document.addEventListener('paste', handler);
    galerie.__nooseFotoEinfuegen = handler;
}

// false when blocked
export async function readClipboard(ref, maxBytes) {
    if (!navigator.clipboard || !navigator.clipboard.read) {
        return false;
    }
    const bilder = [];
    try {
        for (const eintrag of await navigator.clipboard.read()) {
            const typ = eintrag.types.find(t => t.startsWith('image/'));
            if (typ) {
                bilder.push(await eintrag.getType(typ));
            }
        }
    } catch {
        return false;
    }
    if (bilder.length === 0) {
        return false;
    }
    sende(bilder, ref, maxBytes);
    return true;
}

export function detach(galerie) {
    if (galerie && galerie.__nooseFotoEinfuegen) {
        document.removeEventListener('paste', galerie.__nooseFotoEinfuegen);
        galerie.__nooseFotoEinfuegen = null;
    }
}
