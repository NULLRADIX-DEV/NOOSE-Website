// The look kit: choices, the words for them and the line the head is drawn with.
// Everything is a profile facing left; unknown parts are drawn neutral and not described.
import { arc, curve, mix } from './linien.js';

export const TEILE = {
    haar: ['Frisur', { glatze: 'Glatze', geschoren: 'Geschoren', halbglatze: 'Halbglatze', kurz: 'Kurz', tolle: 'Tolle', stacheln: 'Stacheln', irokese: 'Irokese', locken: 'Locken', afro: 'Afro', bob: 'Bob', lang: 'Lang', zopf: 'Pferdeschwanz', geflochten: 'Geflochtener Zopf', dutt: 'Dutt', dreads: 'Dreadlocks' }],
    farbe: ['Haarfarbe', { schwarz: 'Schwarz', braun: 'Braun', rot: 'Rot', blond: 'Blond', grau: 'Grau', weiss: 'Weiß', gefaerbt: 'Bunt gefärbt' }],
    bart: ['Bart', { keiner: 'Kein Bart', stoppeln: 'Stoppeln', schnurrbart: 'Schnurrbart', kinnbart: 'Kinnbart', voll: 'Vollbart', lang: 'Langer Bart' }],
    kopf: ['Kopfform', { schmal: 'Schmal', rund: 'Rund', kantig: 'Kantig', lang: 'Länglich' }],
    nase: ['Nase', { klein: 'Klein', gerade: 'Gerade', gross: 'Groß', haken: 'Hakennase', stups: 'Stupsnase' }],
    kinn: ['Kinn', { fliehend: 'Fliehend', markant: 'Markant', doppel: 'Doppelkinn' }],
    brille: ['Brille', { keine: 'Keine Brille', brille: 'Brille', sonne: 'Sonnenbrille' }],
    auf: ['Kopfbedeckung', { nichts: 'Keine', kappe: 'Kappe', muetze: 'Mütze', hut: 'Hut', kapuze: 'Kapuze', helm: 'Helm' }],
    maske: ['Gesicht', { frei: 'Unverdeckt', tuch: 'Tuch vor dem Gesicht', haube: 'Sturmhaube' }],
    statur: ['Statur', { schmal: 'Schmal', kraeftig: 'Kräftig' }],
};
export const MERKMALE = { narbe: 'Narbe auf der Wange', braue: 'Narbe an der Braue', ohrring: 'Ohrring', tattoo: 'Tattoo am Hals' };

const covered = look => look.maske === 'haube';
// no hair, no honest picture
export const zeichenbar = look => !!look && (!!look.haar || (!!look.auf && look.auf !== 'nichts') || covered(look));

const WORTE = {
    haar: { glatze: 'Glatze', geschoren: 'geschorener Kopf', halbglatze: 'Halbglatze', kurz: 'kurze Haare', tolle: 'Tolle', stacheln: 'abstehende Haare', irokese: 'Irokese', locken: 'Locken', afro: 'Afro', bob: 'Bob', lang: 'lange Haare', zopf: 'Pferdeschwanz', geflochten: 'geflochtener Zopf', dutt: 'Dutt', dreads: 'Dreadlocks' },
    farbe: { schwarz: 'schwarzhaarig', braun: 'braunhaarig', rot: 'rothaarig', blond: 'blond', grau: 'grauhaarig', weiss: 'weißhaarig', gefaerbt: 'bunt gefärbt' },
    bart: { keiner: 'kein Bart', stoppeln: 'Stoppeln', schnurrbart: 'Schnurrbart', kinnbart: 'Kinnbart', voll: 'Vollbart', lang: 'langer Bart' },
    kopf: { schmal: 'schmaler Kopf', rund: 'runder Kopf', kantig: 'kantiger Kopf', lang: 'länglicher Kopf' },
    nase: { klein: 'kleine Nase', gerade: 'gerade Nase', gross: 'große Nase', haken: 'Hakennase', stups: 'Stupsnase' },
    kinn: { fliehend: 'fliehendes Kinn', markant: 'markantes Kinn', doppel: 'Doppelkinn' },
    brille: { brille: 'Brille', sonne: 'Sonnenbrille' },
    auf: { kappe: 'Kappe', muetze: 'Mütze', hut: 'Hut', kapuze: 'Kapuze', helm: 'Helm' },
    maske: { tuch: 'Tuch vor dem Gesicht', haube: 'Sturmhaube' },
    statur: { schmal: 'schmale Statur', kraeftig: 'kräftige Statur' },
};
export function beschreibe(look) {
    if (!look) return '';
    const words = [...Object.keys(TEILE).map(key => WORTE[key][look[key]]), ...(look.merkmale ?? []).map(key => MERKMALE[key])].filter(Boolean);
    const text = words.join(', ');
    return text && text[0].toUpperCase() + text.slice(1);
}

/* ---------- hair and headwear: forehead to nape ---------- */

const NAPE = [0.31, 0.27];
const skull = [[-0.25, -0.47], [-0.02, -0.575], [0.22, -0.53], [0.39, -0.36], [0.44, -0.12], [0.39, 0.1], NAPE];

// curls along the skull
function bumps(from, to, count, size, rx = 0.37, ry = 0.43, cx = 0.06, cy = -0.12) {
    const points = [];
    for (let i = 0; i < count; i++) for (let k = 0; k < 5; k++) {
        const angle = mix(from, to, (i + k / 5) / count);
        const out = 1 + size * Math.sin(Math.PI * k / 5);
        points.push([cx + Math.cos(angle) * rx * out, cy + Math.sin(angle) * ry * out]);
    }
    return points;
}

const hairs = {
    glatze: () => skull,
    geschoren: () => skull.map(([x, y]) => [x * 1.03, y * 1.03]),
    halbglatze: () => [[-0.25, -0.47], [-0.02, -0.575], [0.2, -0.54], [0.3, -0.47], [0.42, -0.47], [0.51, -0.28], [0.52, -0.06], [0.44, 0.12], NAPE],
    kurz: () => [[-0.31, -0.4], [-0.36, -0.52], [-0.2, -0.62], [0.06, -0.655], [0.3, -0.58], [0.46, -0.38], [0.49, -0.12], [0.42, 0.1], NAPE],
    tolle: () => [[-0.3, -0.4], [-0.45, -0.48], [-0.49, -0.66], [-0.3, -0.79], [-0.05, -0.74], [0.22, -0.63], [0.43, -0.42], [0.47, -0.14], [0.41, 0.1], NAPE],
    stacheln: () => [[-0.27, -0.46], [-0.34, -0.78], [-0.13, -0.6], [-0.12, -0.92], [0.06, -0.64], [0.14, -0.94], [0.24, -0.6], [0.38, -0.8], [0.4, -0.46],
        [0.45, -0.26], [0.44, -0.04], [0.39, 0.12], NAPE],
    irokese: () => [[-0.25, -0.47], [-0.35, -0.72], [-0.18, -0.9], [0.12, -0.96], [0.42, -0.84], [0.61, -0.56], [0.63, -0.22], [0.53, 0.02], [0.43, -0.02], [0.39, 0.12], NAPE],
    locken: () => [[-0.33, -0.36], ...bumps(Math.PI * 1.17, Math.PI * 2.2, 9, 0.24), [0.33, 0.26]],
    afro: () => [[-0.32, -0.3], ...bumps(Math.PI * 1.06, Math.PI * 2.18, 17, 0.07, 0.58, 0.6, 0.1, -0.24), [0.4, 0.2], NAPE],
    bob: () => [[-0.36, -0.24], [-0.4, -0.46], [-0.22, -0.65], [0.1, -0.7], [0.4, -0.57], [0.57, -0.26], [0.6, 0.1], [0.55, 0.36], [0.4, 0.42], [0.3, 0.32]],
    lang: () => [[-0.3, -0.42], [-0.26, -0.56], [-0.02, -0.65], [0.28, -0.6], [0.48, -0.4], ...tails.lang],
    zopf: () => [[-0.28, -0.45], [-0.04, -0.6], [0.24, -0.56], [0.42, -0.4], ...tails.zopf],
    geflochten: () => [[-0.28, -0.45], [-0.04, -0.6], [0.24, -0.56], [0.41, -0.38], ...tails.geflochten],
    dutt: () => [[-0.27, -0.46], [-0.08, -0.58], [0.1, -0.6], [0.06, -0.74], [0.17, -0.87], [0.34, -0.84], [0.41, -0.7], [0.32, -0.58], [0.16, -0.59],
        [0.3, -0.52], [0.43, -0.34], [0.46, -0.1], [0.39, 0.12], NAPE],
    dreads: () => [[-0.3, -0.4], [-0.33, -0.56], [-0.12, -0.68], [0.16, -0.68], [0.4, -0.52], ...tails.dreads],
};
// what shows under headwear
const tails = {
    lang: [[0.55, -0.1], [0.53, 0.2], [0.62, 0.46], [0.56, 0.66], [0.44, 0.6], [0.38, 0.4], [0.32, 0.22]],
    zopf: [[0.56, -0.44], [0.74, -0.34], [0.8, -0.08], [0.72, 0.2], [0.8, 0.42], [0.66, 0.3], [0.6, 0.04], [0.56, -0.2], [0.46, -0.28], [0.45, -0.08], [0.4, 0.1], NAPE],
    geflochten: [[0.51, -0.14], [0.6, -0.02], [0.53, 0.09], [0.63, 0.19], [0.56, 0.3], [0.65, 0.4], [0.58, 0.5], [0.66, 0.6], [0.6, 0.76], [0.53, 0.62], [0.55, 0.5], [0.46, 0.4], [0.51, 0.3], [0.43, 0.2], [0.47, 0.09], [0.4, 0.12], NAPE],
    dreads: [[0.55, -0.24], [0.62, 0.1], [0.66, 0.5], [0.59, 0.52], [0.54, 0.12], [0.55, 0.58], [0.47, 0.59], [0.46, 0.14], [0.42, 0.5], [0.35, 0.49], [0.36, 0.2]],
    bob: [[0.55, -0.12], [0.59, 0.12], [0.54, 0.36], [0.4, 0.42], [0.3, 0.32]],
    locken: [...bumps(Math.PI * 1.9, Math.PI * 2.2, 3, 0.24), [0.33, 0.26]],
    afro: [...bumps(Math.PI * 1.9, Math.PI * 2.18, 4, 0.07, 0.56, 0.6, 0.08, -0.24), [0.4, 0.2], NAPE],
};
const plain = [[0.44, -0.05], [0.39, 0.12], NAPE];
const hats = {
    kappe: rest => [[-0.4, -0.27], [-0.62, -0.23], [-0.71, -0.27], [-0.58, -0.32], [-0.35, -0.35], [-0.3, -0.5], [-0.1, -0.63], [0.16, -0.63], [0.37, -0.5], [0.45, -0.28], ...rest],
    muetze: rest => [[-0.4, -0.21], [-0.43, -0.32], [-0.36, -0.4], [-0.35, -0.55], [-0.17, -0.72], [0.12, -0.77], [0.36, -0.64], [0.46, -0.42], [0.53, -0.34], [0.51, -0.2], ...rest],
    hut: rest => [[-0.36, -0.3], [-0.68, -0.27], [-0.8, -0.36], [-0.56, -0.4], [-0.31, -0.41], [-0.3, -0.62], [-0.2, -0.8], [0.02, -0.76], [0.24, -0.82],
        [0.36, -0.64], [0.4, -0.42], [0.62, -0.4], [0.74, -0.3], [0.52, -0.26], [0.45, -0.16], ...rest],
    kapuze: () => [[-0.35, -0.36], [-0.42, -0.5], [-0.24, -0.7], [0.08, -0.77], [0.42, -0.66], [0.62, -0.38], [0.66, -0.02], [0.6, 0.3], [0.46, 0.46], [0.36, 0.34]],
    helm: rest => [[-0.4, -0.23], [-0.47, -0.3], [-0.43, -0.5], [-0.27, -0.72], [0.02, -0.82], [0.32, -0.76], [0.54, -0.54], [0.61, -0.22], [0.58, 0.04], [0.46, 0.06], ...rest.slice(-2)],
};

// ear, in and out
const ear = [[0.22, 0.2], [0.12, 0.12], [0.05, 0.02], [0.05, -0.1], [0.13, -0.155], [0.2, -0.09], [0.17, 0.02], [0.1, 0.06], [0.11, 0.15], [0.19, 0.27], [0.23, 0.42]];

/* ---------- face ---------- */

const noses = {
    klein: [[-0.335, 0.105], [-0.405, 0.075], [-0.41, 0.035], [-0.362, -0.05]],
    gerade: [[-0.335, 0.105], [-0.45, 0.075], [-0.455, 0.03], [-0.375, -0.06]],
    gross: [[-0.33, 0.115], [-0.5, 0.095], [-0.52, 0.045], [-0.395, -0.07]],
    haken: [[-0.33, 0.115], [-0.44, 0.125], [-0.5, 0.075], [-0.475, -0.01], [-0.405, -0.07]],
    stups: [[-0.335, 0.105], [-0.42, 0.06], [-0.465, 0.005], [-0.41, -0.005], [-0.36, -0.06]],
};
const chins = { fliehend: -0.055, markant: 0.05 };
const lips = [[-0.35, 0.23], [-0.315, 0.195], [-0.36, 0.155]];

function lower(look) {
    const heavy = look.statur === 'kraeftig' ? 1 : look.statur === 'schmal' ? -0.6 : 0;
    const chin = chins[look.kinn] ?? 0;
    if (look.bart === 'voll') return [[-0.05, 0.6], [-0.16, 0.66], [-0.24, 0.6], [-0.3, 0.67], [-0.35, 0.57], [-0.42, 0.6], [-0.42, 0.47], [-0.45, 0.4], [-0.39, 0.29]];
    if (look.bart === 'lang') return [[-0.03, 0.6], [-0.13, 0.72], [-0.27, 0.84], [-0.38, 0.86], [-0.44, 0.7], [-0.47, 0.54], [-0.45, 0.4], [-0.39, 0.29]];
    if (look.bart === 'kinnbart') return [[-0.03, 0.55], [-0.13, 0.5], [-0.21, 0.5], [-0.27, 0.64], [-0.36 - chin, 0.67], [-0.41 - chin, 0.52], [-0.385 - chin, 0.38], [-0.32, 0.29]];
    const under = look.kinn === 'doppel' ? [[-0.0, 0.62], [-0.11, 0.63], [-0.2, 0.58], [-0.195, 0.52], [-0.27, 0.48]]
        : look.kopf === 'kantig' ? [[0.0, 0.56], [-0.06, 0.47], [-0.27 - chin, 0.465]] : [[-0.03, 0.55], [-0.14 - heavy * 0.05, 0.49 + heavy * 0.04], [-0.27 - chin, 0.44 + heavy * 0.02]];
    return [...under, [-0.345 - chin, 0.36], [-0.315, 0.275]];
}
const upperLip = look => look.bart === 'schnurrbart' ? [[-0.35, 0.23], [-0.33, 0.205], [-0.405, 0.185], [-0.39, 0.135]] : lips;
const veil = [[-0.02, 0.68], [-0.2, 0.64], [-0.35, 0.52], [-0.42, 0.34], [-0.475, 0.16], [-0.465, 0.05], [-0.385, -0.05]];

// head shape, neck stays
const FORMS = { schmal: [0.86, 1.02], rund: [1.14, 0.95], kantig: [1.06, 0.98], lang: [0.94, 1.15] };
function bend(look) {
    const [kx, ky] = FORMS[look.kopf] ?? [1, 1];
    const wide = look.statur === 'kraeftig' ? 0.1 : look.statur === 'schmal' ? -0.07 : 0;
    return ([x, y]) => {
        const head = 1 - Math.max(0, Math.min(1, (y - 0.42) / 0.2));
        const neck = (1 - head) * (y < 1.2 ? 1 : 0);
        return [x + (x - 0.05) * (kx - 1) * head + Math.max(-1, Math.min(1, (x - 0.12) / 0.2)) * wide * neck, y + (y - 0.42) * (ky - 1) * head];
    };
}
export const AUGE = look => bend(look)([-0.225, -0.07]);

function top(look) {
    if (covered(look)) return [[-0.33, -0.3], [-0.29, -0.47], [-0.03, -0.61], [0.23, -0.565], [0.42, -0.38], [0.47, -0.12], [0.43, 0.14], [0.36, 0.34]];
    if (look.auf && look.auf !== 'nichts') return hats[look.auf](tails[look.haar] ?? plain);
    return hairs[look.haar ?? 'glatze']();
}

export function profile(look) {
    const hidden = look.maske === 'tuch' || covered(look);
    const face = hidden ? veil : [...lower(look), ...upperLip(look), ...(noses[look.nase] ?? noses.gerade)];
    const front = [[-0.84, 1.03], [-0.74, 1.02], [-0.56, 0.97], [-0.28, 0.88], [-0.06, 0.74], ...face, [-0.325, -0.135]];
    const lens = look.brille === 'brille' || look.brille === 'sonne'
        ? [[-0.35, -0.15], ...arc(-0.225, -0.075, 0.125, 0.105, Math.PI * 1.1, Math.PI * 3.05, 14), [-0.36, -0.13]] : [];
    // low headwear starts at the brow
    const forehead = ['kappe', 'hut', 'muetze', 'helm'].includes(look.auf) && !covered(look) ? [[-0.35, -0.2]] : [[-0.36, -0.2], [-0.345, -0.32]];
    const back = [[0.27, 0.58], [0.42, 0.76], [0.72, 0.88], [1.02, 0.98], [1.4, 1.0], [2.4, 0.86]];
    return curve([...front, ...lens, ...forehead, ...top(look), ...(covered(look) ? [] : ear), ...back].map(bend(look)));
}

/* ---------- second layer: strands, beard, glasses, scars ---------- */

// lighter hair, denser strands
const SHINE = { schwarz: 0.35, braun: 0.6, rot: 0.8, blond: 1.25, grau: 1, weiss: 1.6, gefaerbt: 1.1 };
const STRANDS = ['kurz', 'tolle', 'stacheln', 'irokese', 'locken', 'afro', 'bob', 'lang', 'zopf', 'geflochten', 'dutt', 'dreads'];

export function zusatz(look) {
    const parts = [];
    const add = (points, count, light = 0.5, spread = 1.1, smooth = true) => parts.push({ line: (smooth ? curve(points) : points).map(bend(look)), count: Math.round(count), low: light * 0.6, high: light, spread });
    const shine = SHINE[look.farbe] ?? 0.7;
    const bare = !covered(look) && (!look.auf || look.auf === 'nichts');
    if (bare && STRANDS.includes(look.haar)) {
        const outer = hairs[look.haar]().filter(([, y]) => y < 0.05);
        // hairline
        add([outer[0], [-0.16, -0.36], [-0.03, -0.27], [0.02, -0.13], [0.06, -0.06]], 170, 0.6);
        [0.9, 0.79, 0.68].forEach((k, row) => add(outer.map(([x, y]) => [0.12 + (x - 0.12) * k, -0.1 + (y + 0.1) * k]).filter(([x, y]) => y < -0.2 || x > 0.2), 210 * shine, 0.6 - row * 0.1, 1.6));
    }
    if (bare && look.haar === 'geschoren') add(skull.slice(0, 5).map(([x, y]) => [x * 0.92, y * 0.92]), 420, 0.5, 9);
    if (bare && look.haar === 'halbglatze') add([[0.32, -0.38], [0.4, -0.2], [0.4, 0.02], [0.32, 0.18]], 260 * shine, 0.6, 7);
    if (!covered(look) && look.maske !== 'tuch') {
        if (look.bart === 'stoppeln') add([[0.02, 0.2], [-0.02, 0.36], [-0.14, 0.42], [-0.27, 0.37]], 420, 0.5, 9);
        if (look.bart === 'voll' || look.bart === 'lang') {
            add([[0.05, 0.08], [0.0, 0.24], [-0.12, 0.29], [-0.24, 0.25], [-0.33, 0.21]], 170, 0.6);
            add([[0.0, 0.32], [-0.08, 0.44], [-0.2, 0.47], [-0.32, 0.42]], 300 * shine, 0.55, 9);
        }
        if (look.bart === 'lang') add([[-0.12, 0.6], [-0.24, 0.78], [-0.33, 0.62]], 260 * shine, 0.5, 9);
        if (look.bart === 'kinnbart') add([[-0.28, 0.5], [-0.34, 0.6], [-0.35, 0.44]], 160 * shine, 0.6, 5);
        if (look.bart === 'schnurrbart') add([[-0.38, 0.16], [-0.3, 0.165], [-0.22, 0.215], [-0.19, 0.26]], 230, 0.9, 2.6);
        add([[-0.345, 0.195], [-0.27, 0.205], [-0.225, 0.195]], 70, 0.7, 0.8);
        if (look.merkmale?.includes('narbe')) add([[-0.17, 0.08], [-0.1, 0.17], [-0.06, 0.27]], 130, 1, 0.8);
    }
    if (look.merkmale?.includes('braue')) add([[-0.27, -0.27], [-0.22, -0.17], [-0.19, -0.02]], 110, 1, 0.8);
    if (look.merkmale?.includes('ohrring') && !covered(look)) add(arc(0.1, 0.13, 0.04, 0.05, 0, Math.PI * 2, 20), 110, 1, 0.6, false);
    if (look.merkmale?.includes('tattoo')) add([[0.06, 0.58], [0.0, 0.66], [0.08, 0.72], [0.14, 0.64], [0.1, 0.56], [0.18, 0.72], [0.22, 0.6]], 220, 0.9, 0.9);
    if (look.brille === 'brille' || look.brille === 'sonne') add([[-0.1, -0.09], [0.0, -0.1], [0.1, -0.1]], 100, 0.8, 0.8);
    if (look.brille === 'sonne') for (const k of [0.75, 0.45, 0.15]) add(arc(-0.225, -0.075, 0.125 * k, 0.105 * k, 0, Math.PI * 2, 24), 620 * k + 80, 0.95, 5, false);
    if (look.maske === 'tuch') {
        add([[-0.39, -0.05], [-0.2, 0.02], [0.02, 0.0], [0.2, 0.06]], 220, 0.8);
        [0, 1, 2].forEach(i => add([[-0.36 + i * 0.05, 0.12 + i * 0.13], [-0.16, 0.19 + i * 0.12], [0.1, 0.14 + i * 0.1]], 150, 0.45));
    }
    if (covered(look)) add([[-0.35, -0.16], [-0.2, -0.19], [-0.06, -0.12], [-0.06, 0.0], [-0.2, 0.05], [-0.38, 0.0]], 280, 0.9);
    if (look.auf === 'muetze' && !covered(look)) add([[-0.38, -0.38], [-0.08, -0.43], [0.24, -0.41], [0.47, -0.36]], 230, 0.7);
    if (look.auf === 'kappe' && !covered(look)) add([[-0.35, -0.35], [-0.04, -0.4], [0.25, -0.36], [0.45, -0.26]], 230, 0.7);
    if (look.auf === 'hut' && !covered(look)) add([[-0.31, -0.48], [0.04, -0.52], [0.39, -0.48]], 230, 0.7);
    if (look.auf === 'kapuze' && !covered(look)) add([[-0.38, -0.42], [-0.16, -0.5], [0.06, -0.38], [0.16, -0.1], [0.1, 0.24], [-0.04, 0.5]], 260, 0.6);
    if (look.auf === 'helm' && !covered(look)) {
        add([[-0.42, -0.26], [-0.1, -0.32], [0.26, -0.26], [0.32, 0.0], [0.58, 0.04]], 260, 0.75);
        add([[0.24, -0.02], [0.1, 0.3], [-0.12, 0.52]], 140, 0.7, 0.9);
    }
    return parts;
}
