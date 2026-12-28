// FIBI at work, one picture per step: a swarm combs a field, a page is read, thoughts take shape, lines are written.
// Every picture spends the same grains in the same order, so one flows into the next. A point is [x, y, brightness, size].
const TAU = Math.PI * 2;
const GOLD = 2.399963;
const COUNT = 6200;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const mix = (a, b, t) => a + (b - a) * t;
const smooth = (from, to, v) => { const t = clamp((v - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); };
// three dice per grain, thrown once
const [A, B, C] = [0, 0.37, 0.71].map(by => Float32Array.from({ length: COUNT }, (_, i) => noise(i + by)));
// the moment a still picture shows
const STILL = 2;

/* ---------- searching: a flock over a wide field, what it finds keeps glowing ---------- */
const [SOIL, FINDS] = [3300, 9];
const TRAIL = 16;
const flight = t => [Math.sin(t * 0.83) * 0.74 + Math.sin(t * 1.9) * 0.14, 0.52 + Math.sin(t * 1.27 + 0.8) * 0.36];
const finds = Array.from({ length: FINDS }, (_, k) => flight(k * 2.13 + 0.6).map((v, axis) => v + (noise(k * 5 + axis) - 0.5) * 0.1));

function sucht(w, h, t) {
    const [cx, top, deep] = [w / 2, h * 0.2, h * 0.68];
    const wide = Math.min(w * 0.46, 460);
    // the field runs to the horizon
    const place = (u, v, up = 0) => {
        const near = 0.34 + 0.66 * v;
        return [cx + u * wide * near, top + deep * v ** 1.5 - up * near, near];
    };
    const trail = Array.from({ length: TRAIL }, (_, k) => flight(t - k * 0.13));
    const glow = (u, v) => {
        let best = 0;
        for (let k = 0; k < TRAIL; k++) {
            const far = ((u - trail[k][0]) ** 2 + ((v - trail[k][1]) * 1.3) ** 2) / 0.016;
            if (far < 5) best = Math.max(best, Math.exp(-far) * (1 - k / TRAIL));
        }
        return best;
    };
    const out = [];
    const columns = 66;
    for (let i = 0; i < SOIL; i++) {
        const [u, v] = [(i % columns) / (columns - 1) * 2 - 1, (Math.floor(i / columns) + 0.5) / (SOIL / columns)];
        const lit = glow(u, v);
        const wave = Math.sin(u * 7 + t * 0.9) * Math.cos(v * 9 - t * 0.7) * 5;
        const [x, y, near] = place(u, v, wave + lit * 26);
        out.push([x, y, 0.17 + 0.22 * near + 0.65 * lit, 1.1 + near * 0.6 + lit * 1.3]);
    }
    // a pillar of light over every find
    const each = 130;
    for (let k = 0; k < FINDS; k++) {
        const [u, v] = finds[k];
        const found = smooth(0.05, 0.5, glow(u, v));
        const held = Math.max(found, 0.3 + 0.12 * Math.sin(t * 2 + k));
        for (let i = 0; i < each; i++) {
            const at = i / each;
            const [x, y, near] = place(u, v, i < 40 ? 0 : at * (30 + 90 * found));
            const ring = i < 40 ? 9 + 9 * found : 2.4 * (1 - at);
            const angle = i * GOLD + t * 2;
            out.push([x + Math.cos(angle) * ring * near, y + Math.sin(angle) * ring * near * (i < 40 ? 0.45 : 1), held * (i < 40 ? 1 : 1.2 - at), i < 40 ? 1.7 : 2]);
        }
    }
    // the flock itself, dense in front, loose behind
    for (let i = out.length; i < COUNT; i++) {
        const lag = B[i] * B[i] * 2.3;
        const [u, v] = flight(t - lag);
        const loose = 0.2 + lag * 0.5;
        const angle = A[i] * TAU + t * (2.4 - lag * 0.6) + lag * 3;
        const far = Math.sqrt(C[i]) * loose;
        const [x, y, near] = place(u + Math.cos(angle) * far * 0.2, clamp(v + Math.sin(angle) * far * 0.13, 0, 1.1), 46 + Math.sin(angle * 2 + t * 3) * 16 + (A[i] - 0.5) * 40 * loose);
        out.push([x, y, clamp(1.05 - lag * 0.36, 0.14, 1), (2.3 - lag * 0.4) * (0.7 + near * 0.3)]);
    }
    return out;
}

/* ---------- reading: a light runs along the lines, what it read rises and gathers ---------- */
const [ROWS, INK, RISING] = [13, 3500, 1500];
// words with gaps between them, a short line now and then
const PAGE = (() => {
    const out = [];
    for (let row = 0; row < ROWS; row++) {
        const end = row === 0 ? 0.5 : row % 5 === 4 ? 0.62 : 0.92 + 0.08 * noise(row + 40);
        let u = 0;
        for (let word = 0; u < end; word++) {
            const stop = Math.min(end, u + 0.05 + 0.11 * noise(row * 31 + word));
            for (let v = u; v < stop; v += 0.0036) for (const lift of [-1, 0, 1]) out.push([v, row, lift * (noise(row * 9 + v * 300) > 0.75 ? 1.7 : 0.8)]);
            u = stop + 0.024;
        }
    }
    return Array.from({ length: INK }, (_, i) => out[Math.floor(i * out.length / INK)]);
})();

function liest(w, h, t) {
    const low = h < 420;
    const wide = Math.min(w * 0.66, h * 0.72, 430);
    const [left, top] = [(w - wide) / 2, h * (low ? 0.3 : 0.32)];
    const gap = h * (low ? 0.5 : 0.44) / (ROWS - 1);
    const [ox, oy, orb] = [w / 2, h * (low ? 0.13 : 0.16), Math.min(w, h) * (low ? 0.1 : 0.085)];
    // the sheet leans back and breathes
    const place = (u, row, lift = 0) => {
        const v = row / (ROWS - 1);
        const lean = 0.8 + 0.2 * v;
        return [w / 2 + (left + u * wide - w / 2) * lean + Math.sin(t * 0.8 + v * 2) * 3, top + row * gap + Math.sin(u * 3 + t * 1.1) * 2.5 - lift];
    };
    const pace = t * 1.55 % (ROWS + 1.2);
    const [line, at] = [Math.floor(pace), pace % 1 * 1.06];
    const out = [];
    for (let i = 0; i < INK; i++) {
        const [u, row, lift] = PAGE[i];
        const behind = row < line ? 1 : row > line ? 0 : smooth(-0.02, 0.02, at - u);
        const under = row === line ? Math.exp(-(((u - at) / 0.085) ** 2)) : 0;
        const [x, y] = place(u, row, lift * gap * 0.13 + under * gap * 0.55);
        out.push([x, y, clamp(0.2 + behind * 0.3 + under, 0, 1), 1.5 + under * 1.3]);
    }
    // read words leave the sheet in an arc
    for (let k = 0; k < RISING; k++) {
        const i = INK + k;
        const way = (t * (0.22 + 0.14 * A[i]) + B[i]) % 1;
        const from = Math.max(0, line - Math.floor(C[i] * 3));
        const [sx, sy] = place(from === line ? at * A[i] : A[i] * 0.92, Math.min(from, ROWS - 1));
        const ease = way * way * (3 - 2 * way);
        const [ex, ey] = [ox + Math.cos(k * GOLD + t) * orb, oy + Math.sin(k * GOLD + t) * orb * 0.9];
        const bow = Math.sin(way * Math.PI) * (C[i] - 0.5) * wide * 0.9;
        out.push([mix(sx, ex, ease) + bow, mix(sy, ey, ease), Math.sin(way * Math.PI) * 0.9 + 0.05, 1.3 + way * 0.8]);
    }
    // the ball of what it knows by now
    for (let i = out.length; i < COUNT; i++) ball(out, i, ox, oy, orb, t, 0.95);
    return out;
}
// one grain of a turning ball
function ball(out, i, cx, cy, r, t, light) {
    const z = 1 - 2 * ((i * 0.754878) % 1);
    const [flat, angle] = [Math.sqrt(1 - z * z), (i * 0.56984) % 1 * TAU + t * 0.9];
    const depth = Math.sin(angle) * flat;
    const beat = r * (1 + 0.07 * Math.sin(z * 6 + t * 3));
    out.push([cx + Math.cos(angle) * flat * beat, cy + z * beat, light * (0.35 + 0.65 * (depth + 1) / 2), 1.4 + (depth + 1) * 0.35]);
}

/* ---------- thinking: the grains gather and try one form after the other ---------- */
const BODY = 5000;
const FORMS = [
    // a ball with waves on it
    (a, b, t) => { const z = 1 - 2 * a; const flat = Math.sqrt(1 - z * z); const r = 0.86 + 0.13 * Math.sin(z * 7 + t * 1.7) * Math.cos(b * 5 - t); return [Math.cos(b) * flat * r, z * r, Math.sin(b) * flat * r]; },
    // a knot that never ends
    (a, b) => {
        const [p, tube] = [a * TAU, 0.17];
        const [r, y] = [0.62 + 0.27 * Math.cos(3 * p), 0.34 * Math.sin(3 * p)];
        return [Math.cos(2 * p) * (r + Math.cos(b) * tube), y + Math.sin(b) * tube, Math.sin(2 * p) * (r + Math.cos(b) * tube)];
    },
    // two strands with rungs
    (a, b, t, i) => {
        const [y, turn] = [a * 2 - 1, a * 9 + t * 0.4];
        if (i % 5 === 0) { const s = (b / TAU) * 2 - 1; const at = Math.round(a * 22) / 22; return [Math.cos(at * 9 + t * 0.4) * 0.5 * s, (at * 2 - 1) * 1.02, Math.sin(at * 9 + t * 0.4) * 0.5 * s]; }
        const side = i % 2 ? 0 : Math.PI;
        return [Math.cos(turn + side) * 0.5 + Math.cos(b) * 0.06, y * 1.02 + Math.sin(b) * 0.06, Math.sin(turn + side) * 0.5];
    },
    // rings within rings
    (a, b, t, i) => {
        const k = i % 4;
        const [r, tilt] = [0.36 + k * 0.2, k * 0.8 + t * (k % 2 ? 0.5 : -0.4)];
        const [x, y] = [Math.cos(b) * r, Math.sin(b) * r + (a - 0.5) * 0.05];
        return [x, y * Math.cos(tilt), y * Math.sin(tilt)];
    },
];
const HOLD = 3.6;

function denkt(w, h, t) {
    const low = h < 420;
    const [cx, cy] = [w / 2, h * (low ? 0.46 : 0.42)];
    const size = Math.min(w * 0.4, h * (low ? 0.38 : 0.34));
    const step = t / HOLD;
    const [now, next] = [FORMS[Math.floor(step) % FORMS.length], FORMS[(Math.floor(step) + 1) % FORMS.length]];
    const change = smooth(0.68, 1, step % 1);
    const [cos, sin] = [Math.cos(t * 0.55), Math.sin(t * 0.55)];
    // thoughts run over it as bands of light
    const band = (t * 0.9) % 2.6 - 1.3;
    const out = [];
    for (let i = 0; i < BODY; i++) {
        const [a, b] = [(i + 0.5) / BODY, (i * GOLD) % TAU];
        let [x, y, z] = now(a, b, t, i);
        if (change > 0) {
            const to = next(a, b, t, i);
            // in between everything whirls through the middle
            const whirl = Math.sin(change * Math.PI);
            [x, y, z] = [mix(x, to[0], change) * (1 - whirl * 0.35 * A[i]) + whirl * (B[i] - 0.5) * 0.5, mix(y, to[1], change) + whirl * (C[i] - 0.5) * 0.5, mix(z, to[2], change)];
        }
        const [rx, rz] = [x * cos - z * sin, x * sin + z * cos];
        const near = 1 / (1.55 - rz * 0.5);
        const lit = Math.exp(-(((y - band) / 0.13) ** 2));
        out.push([cx + rx * size * near * 1.5, cy + y * size * near * 1.5, clamp(0.16 + 0.42 * (rz + 1) / 2 + lit * 0.6, 0, 1), 1.2 + near * 0.7 + lit * 0.9]);
    }
    // sparks on their orbits, each with a tail
    const sparks = 6;
    for (let i = BODY; i < COUNT; i++) {
        const k = i % sparks;
        const lag = Math.floor((i - BODY) / sparks) / ((COUNT - BODY) / sparks);
        const angle = t * (1.1 + k * 0.17) * (k % 2 ? 1 : -1) + k * 1.05 - lag * 1.5 * (k % 2 ? 1 : -1);
        const [ox, oy] = [Math.cos(angle) * 1.16, Math.sin(angle) * 0.42];
        const tilt = k * 0.52 + 0.3;
        out.push([cx + (ox * Math.cos(tilt) - oy * Math.sin(tilt)) * size, cy + (ox * Math.sin(tilt) + oy * Math.cos(tilt)) * size * 0.95, (1 - lag) ** 1.6, 2.6 - lag * 1.4]);
    }
    return out;
}

/* ---------- writing: the ball pours itself into lines ---------- */
const [LINES, SCRIPT] = [8, 5000];
// what a hand would write: loops and gaps between the words
const HAND = (() => {
    const out = [];
    for (let row = 0; row < LINES; row++) {
        const end = row % 4 === 3 ? 0.6 : 0.9 + 0.1 * noise(row + 40);
        let u = 0;
        for (let word = 0; u < end; word++) {
            const stop = Math.min(end, u + 0.05 + 0.12 * noise(row * 31 + word));
            for (let v = u; v < stop; v += 0.0013) {
                const wave = Math.sin(v * 210 + row) * 0.62 + Math.sin(v * 97 + word * 2) * 0.38;
                out.push([v + Math.cos(v * 210 + row) * 0.0035, row, wave * (noise(row * 7 + word * 3 + Math.floor(v * 60)) > 0.8 ? 1.5 : 0.8)]);
            }
            u = stop + 0.022;
        }
    }
    return Array.from({ length: SCRIPT }, (_, i) => out[Math.floor(i * out.length / SCRIPT)]);
})();

function schreibt(w, h, t) {
    const low = h < 420;
    const wide = Math.min(w * 0.78, 560);
    const left = (w - wide) / 2;
    const [ox, oy, orb] = [w / 2, h * (low ? 0.17 : 0.18), Math.min(w, h) * (low ? 0.13 : 0.12)];
    const gap = h * (low ? 0.075 : 0.064);
    const ground = h * (low ? 0.8 : 0.84);
    const pace = t * 0.62 + LINES * 4;
    const [line, at] = [Math.floor(pace), Math.min(1, pace % 1 * 1.12)];
    // a full line moves up
    const roll = line + smooth(0.88, 1, pace % 1);
    const pen = [left + at * wide, ground - (roll - line) * gap];
    const out = [];
    for (let i = 0; i < SCRIPT; i++) {
        const [u, slot, wave] = HAND[i];
        const row = line - ((line - slot) % LINES + LINES) % LINES;
        const [x, y] = [left + u * wide, ground - (roll - row) * gap + wave * gap * 0.22];
        // the current line takes its grains out of the stream
        const lead = row === line ? u - at : -1;
        if (lead <= 0) {
            const fresh = row === line ? Math.exp(lead * 9) : 0;
            const old = (roll - row) / LINES;
            out.push([x, y, clamp(0.78 - old * 0.62 + fresh * 0.4, 0.06, 1), 1.6 + fresh * 1.1]);
            continue;
        }
        const way = clamp(1 - lead / 0.42, 0, 1);
        const angle = i * GOLD + t * 1.1;
        const rim = orb * Math.sqrt(A[i]);
        const [bx, by] = [ox + Math.cos(angle) * rim, oy + Math.sin(angle) * rim];
        const fall = way * way;
        // a funnel that narrows towards the pen
        const swirl = Math.sin(way * Math.PI) * orb * 0.75;
        out.push([mix(bx, pen[0], fall) + Math.cos(angle * 1.5 + way * 9) * swirl, mix(by, pen[1], fall) + Math.sin(angle * 1.5 + way * 9) * swirl * 0.4, 0.4 + 0.6 * way, 1.5 + way]);
    }
    for (let i = SCRIPT; i < COUNT - 160; i++) ball(out, i, ox, oy, orb * 1.15, t, 0.9);
    // the tip of the pen
    for (let i = COUNT - 160; i < COUNT; i++) {
        const far = Math.sqrt(i - COUNT + 160) * 0.7;
        out.push([pen[0] + Math.cos(i * GOLD) * far, pen[1] + Math.sin(i * GOLD) * far, 1, 2]);
    }
    return out;
}

/* ---------- one step flows into the next ---------- */
// the names of what was read stand at the foot, the newest first
const SHOWN = 3;
let [last, since] = ['', 0];
const step = (name, draw) => ({ namen = [] }) => {
    if (last !== name) [last, since] = [name, performance.now()];
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        // slow at first, so the change itself is seen
        get eile() { return 0.55 + 2.2 * smooth(200, 1900, performance.now() - since); },
        punkte: (w, h, t) => draw(w, h, t || STILL),
        orte: (w, h) => namen.slice(0, SHOWN).map((_, k) => h < 420 ? [w / 2, k ? -999 : h - 12] : [w / 2, h - 26 - (Math.min(namen.length, SHOWN) - 1 - k) * 26]),
    }, name, namen.slice(0, SHOWN).map((text, k) => ({ side: k ? 'mittig grau' : 'mittig', text }))];
};

export const FIBI = { sucht: step('sucht', sucht), liest: step('liest', liest), denkt: step('denkt', denkt), schreibt: step('schreibt', schreibt) };
