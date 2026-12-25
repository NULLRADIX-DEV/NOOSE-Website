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

function lies(bild) {
    return new Promise((fertig, fehler) => {
        const leser = new FileReader();
        leser.onload = () => fertig(base64(String(leser.result)));
        leser.onerror = () => fehler(leser.error);
        leser.readAsDataURL(bild);
    });
}

// strictly in order
async function sende(bilder, ref, maxBytes) {
    for (const bild of bilder) {
        try {
            if (bild.size > maxBytes) {
                await ref.invokeMethodAsync('OnPhotoTooLarge');
                continue;
            }
            await ref.invokeMethodAsync('OnPhotoPastedAsync', await lies(bild), bild.type || 'image/png');
        } catch { /* best effort */ }
    }
}

// clicked zone, else first
function waehle() {
    // top dialog wins
    const dialoge = document.querySelectorAll('.mud-dialog-container');
    const dialog = dialoge[dialoge.length - 1];
    const offen = [...ziele].filter(z => sichtbar(z.anker) && (!dialog || dialog.contains(z.anker)));
    if (offen.length === 0) {
        return null;
    }
    // never another zone
    if (zuletzt && sichtbar(zuletzt) && (!dialog || dialog.contains(zuletzt))) {
        return offen.find(z => z.anker.closest('[data-einfuegen-zone]') === zuletzt) ?? null;
    }
    // these need clicks
    const frei = offen.filter(z => !z.nurNachKlick);
    frei.sort((a, b) => (a.anker.compareDocumentPosition(b.anker) & Node.DOCUMENT_POSITION_FOLLOWING) ? -1 : 1);
    return frei[0] ?? null;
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
    zuletzt = ereignis.target?.closest?.('[data-einfuegen-zone]') ?? null;
}

export function attach(anker, ref, maxBytes, nurNachKlick) {
    if (!anker || anker.__nooseFotoEinfuegen) {
        return;
    }
    const ziel = { anker, ref, maxBytes, nurNachKlick };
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
