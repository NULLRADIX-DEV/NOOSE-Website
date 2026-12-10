// Ctrl+V into galleries

const ziele = new Set();
let zuletzt = null;

function bearbeitbar(ziel) {
    return !!ziel && !!ziel.closest && !!ziel.closest('input, textarea, select, [contenteditable=""], [contenteditable="true"]');
}

// skip hidden tabs
function sichtbar(anker) {
    return anker.isConnected && anker.getClientRects().length > 0;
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

// clicked zone, else first
function waehle() {
    const offen = [...ziele].filter(z => sichtbar(z.anker));
    if (offen.length === 0) {
        return null;
    }
    const geklickt = zuletzt && offen.find(z => {
        const zone = z.anker.closest('[data-einfuegen-zone]');
        return zone && zone.contains(zuletzt);
    });
    if (geklickt) {
        return geklickt;
    }
    offen.sort((a, b) => (a.anker.compareDocumentPosition(b.anker) & Node.DOCUMENT_POSITION_FOLLOWING) ? -1 : 1);
    return offen[0];
}

function beimEinfuegen(ereignis) {
    if (bearbeitbar(ereignis.target) || !ereignis.clipboardData) {
        return;
    }
    const bilder = Array.from(ereignis.clipboardData.files || []).filter(d => d.type.startsWith('image/'));
    if (bilder.length === 0) {
        return;
    }
    const ziel = waehle();
    if (!ziel) {
        return;
    }
    ereignis.preventDefault();
    sende(bilder, ziel.ref, ziel.maxBytes);
}

function beimKlick(ereignis) {
    zuletzt = ereignis.target;
}

export function attach(anker, ref, maxBytes) {
    if (!anker || anker.__nooseFotoEinfuegen) {
        return;
    }
    const ziel = { anker, ref, maxBytes };
    anker.__nooseFotoEinfuegen = ziel;
    if (ziele.size === 0) {
        document.addEventListener('paste', beimEinfuegen);
        document.addEventListener('pointerdown', beimKlick, true);
    }
    ziele.add(ziel);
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

export function detach(anker) {
    const ziel = anker && anker.__nooseFotoEinfuegen;
    if (!ziel) {
        return;
    }
    ziele.delete(ziel);
    anker.__nooseFotoEinfuegen = null;
    if (ziele.size === 0) {
        document.removeEventListener('paste', beimEinfuegen);
        document.removeEventListener('pointerdown', beimKlick, true);
        zuletzt = null;
    }
}
