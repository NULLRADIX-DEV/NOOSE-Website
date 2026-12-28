// The pictures of the personnel pages: the stairs of ranks, the house as a tree, the race for points. A point is [x, y, brightness, size].
import { profile } from './gesicht.js';
import { clamp, mix } from './linien.js';

const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const zahl = n => n.toLocaleString('de-DE');
// brightness of part k while one is chosen
const lit = (current, k, all = 0.8, rest = 0.24) => current < 0 ? all : k === current ? 1 : rest;
// the short version stands below the picture, phones have none
const room = (w, h) => h < 420 ? { l: 20, r: w - 20, t: 40, b: h - 24, low: true } : { l: 44, r: w - 48, t: 84, b: h - 170, low: false };

const disc = (x, y, radius, count, light, size = 1.6) => Array.from({ length: count }, (_, i) => {
    const far = radius * Math.sqrt((i + 0.5) / count);
    return [x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, light, size];
});
const circle = (x, y, radius, count, light, size = 1.5) => Array.from({ length: count }, (_, i) => {
    const angle = TAU * i / count;
    return [x + Math.cos(angle) * radius, y + Math.sin(angle) * radius, light, size];
});
const line = ([ax, ay], [bx, by], count, light, spread = 0, size = 1.4) => Array.from({ length: count }, (_, i) => {
    const f = count < 2 ? 0 : i / (count - 1);
    return [mix(ax, bx, f) + (noise(i + ax) - 0.5) * spread, mix(ay, by, f) + (noise(i + by) - 0.5) * spread, light, size];
});
const block = (l, t, r, b, count, light, size = 1.6) => Array.from({ length: count }, (_, i) =>
    [mix(l, r, noise(i * 2 + l)), mix(t, b, noise(i * 2 + 1 + t)), light * (0.78 + 0.22 * noise(i + 5)), size]);

// a head facing left, one hair style per place so runners can be told apart
const HAIR = ['kurz', 'tolle', 'bob', 'locken', 'zopf', 'stacheln', 'dutt', 'lang'];
const faces = new Map();
function face(k) {
    const hair = HAIR[k % HAIR.length];
    if (!faces.has(hair)) {
        const path = profile({ haar: hair });
        const lengths = [0];
        for (let i = 1; i < path.length; i++) lengths.push(lengths[i - 1] + Math.hypot(path[i][0] - path[i - 1][0], path[i][1] - path[i - 1][1]));
        faces.set(hair, { path, lengths });
    }
    return faces.get(hair);
}
// turn: 1 looks left, -1 looks right; the shoulders end at reach
function head(k, x, y, s, count, light, turn = -1, reach = 0.62) {
    const { path, lengths } = face(k);
    const out = [];
    let j = 1;
    for (let i = 0; i < count; i++) {
        const at = i / count * lengths.at(-1);
        while (j < path.length - 1 && lengths[j] < at) j++;
        const [a, b, f] = [path[j - 1], path[j], (at - lengths[j - 1]) / (lengths[j] - lengths[j - 1] || 1)];
        const across = mix(a[0], b[0], f);
        if (Math.abs(across) < reach) out.push([x + turn * across * s, y + mix(a[1], b[1], f) * s, light, 1.6]);
    }
    return out;
}

/* ---------- the stairs of ranks, a dot climbs from one to the other ---------- */
export function aufstieg({ stufen, von, nach, name }) {
    const step = (k, w, h) => {
        const box = room(w, h);
        const wide = (box.r - box.l) / stufen;
        return { l: box.l + (k - 1) * wide, r: box.l + k * wide, y: mix(box.b, box.t + 60, (k - 1) / (stufen - 1)), b: box.b, wide };
    };
    const from = Math.max(1, von || 1);
    const inside = k => k >= Math.min(from, nach) && k <= Math.max(from, nach);
    const dot = (w, h) => { const s = step(nach, w, h); return [(s.l + s.r) / 2, s.y - 22]; };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            for (let k = 1; k <= stufen; k++) {
                const s = step(k, w, h);
                const light = k === nach ? 1 : inside(k) ? 0.7 : 0.3;
                out.push(...line([s.l, s.y], [s.r, s.y], 60, light, 1.5, 1.8));
                if (k > 1) out.push(...line([s.l, s.y], [s.l, step(k - 1, w, h).y], 26, light * 0.8, 1));
                out.push(...block(s.l + 2, s.y + 4, s.r - 2, s.b + 10, k === nach ? 260 : 90, light * 0.42, 1.4));
            }
            const [x, y] = dot(w, h);
            const a = step(from, w, h);
            // the leap
            if (von && from !== nach) for (let i = 0; i < 90; i++) {
                const f = i / 89;
                const [ax, ay] = [(a.l + a.r) / 2, a.y - 14];
                out.push([mix(ax, x, f), mix(ay, y, f) - Math.sin(Math.PI * f) * 54, 0.25 + 0.6 * f, 1.6]);
            }
            const bob = Math.sin(t * 2) * 2.5;
            return [...out, ...disc(x, y + bob, 12, 220, 1, 1.8)];
        },
        orte: (w, h) => { const [x, y] = dot(w, h); return [[x, y - 8]]; },
    }, 'aufstieg', [{ side: 'o', text: name }]];
}

/* ---------- a wall of modules, finished ones are filled ---------- */
export function bausteine({ fertig, current = -1 }) {
    const n = fertig.length;
    const cell = (i, w, h) => {
        const box = room(w, h);
        if (h < 420) box.b -= 56;
        const cols = Math.max(1, Math.min(n, Math.ceil(Math.sqrt(n * (box.r - box.l) / (box.b - box.t) * 0.55))));
        const rows = Math.ceil(n / cols);
        const cw = Math.min((box.r - box.l) / cols, 170);
        const ch = Math.min((box.b - box.t) / rows, cw * 0.56);
        const row = Math.floor(i / cols);
        const inRow = row === rows - 1 ? n - row * cols : cols;
        const x = w / 2 + (i % cols - (inRow - 1) / 2) * cw;
        // built from the ground up
        const y = (box.t + box.b) / 2 + (rows / 2 - row - 0.5) * ch;
        return { l: x - cw / 2 + 5, r: x + cw / 2 - 5, t: y - ch / 2 + 5, b: y + ch / 2 - 5 };
    };
    const done = fertig.filter(Boolean).length;
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const out = [];
            const each = clamp(Math.floor(4200 / n), 60, 420);
            fertig.forEach((full, i) => {
                const c = cell(i, w, h);
                const light = lit(current, i, full ? 0.85 : 0.5, 0.28);
                const edge = Math.max(24, Math.floor(each * 0.4));
                const corners = [[c.l, c.t], [c.r, c.t], [c.r, c.b], [c.l, c.b], [c.l, c.t]];
                for (let k = 0; k < 4; k++) out.push(...line(corners[k], corners[k + 1], Math.floor(edge / 4), light));
                if (full) out.push(...block(c.l, c.t, c.r, c.b, each - edge, light));
            });
            return out;
        },
        orte: (w, h) => [[w / 2, cell(0, w, h).b + (h < 420 ? 2 : 16)]],
        treffer: (x, y, w, h) => fertig.findIndex((_, i) => { const c = cell(i, w, h); return x > c.l && x < c.r && y > c.t && y < c.b; }),
    }, 'bausteine', [{ side: 'u wert gross', value: `${done} von ${n}`, text: 'geschafft' }]];
}

/* ---------- grades over time, one is on top ---------- */
const WORTE = ['', 'sehr gut', 'gut', 'befriedigend', 'mangelhaft', 'ungenügend'];
export function noten({ noten: werte, current = -1 }) {
    const n = werte.length;
    const spot = (i, w, h) => {
        const box = room(w, h);
        const span = Math.min(box.r - box.l, 130 * Math.max(1, n - 1));
        return [w / 2 + (n === 1 ? 0 : (i / (n - 1) - 0.5) * span), mix(box.t + 40, box.b - 20, (werte[i] - 1) / 4)];
    };
    const shown = current < 0 ? n - 1 : current;
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const box = room(w, h);
            const out = [];
            for (let g = 1; g <= 5; g++) { const y = mix(box.t + 40, box.b - 20, (g - 1) / 4); out.push(...line([box.l, y], [box.r, y], 110, 0.16)); }
            for (let i = 1; i < n; i++) out.push(...line(spot(i - 1, w, h), spot(i, w, h), 90, 0.5, 2));
            werte.forEach((_, i) => { const [x, y] = spot(i, w, h); out.push(...disc(x, y, i === shown ? 15 : 8, i === shown ? 260 : 90, i === shown ? 1 : 0.65, 1.7)); });
            return out;
        },
        orte: (w, h) => [spot(shown, w, h)],
        treffer: (x, y, w, h) => { const i = werte.findIndex((_, k) => { const [sx, sy] = spot(k, w, h); return Math.hypot(sx - x, sy - y) < 24; }); return i < 0 ? -1 : n - 1 - i; },
    }, 'noten', [{ side: 'o', text: WORTE[werte[shown]] ?? '' }]];
}

/* ---------- a vessel with what is left ---------- */
export function vorrat({ rest }) {
    const vessel = (w, h) => { const box = room(w, h); const high = Math.min(box.b - box.t, 420); const wide = high * 0.62; return { x: w / 2, wide, t: (box.t + box.b - high) / 2, b: (box.t + box.b + high) / 2 }; };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const { x, wide, t: top, b } = vessel(w, h);
            const half = y => wide / 2 * mix(0.82, 1, (b - y) / (b - top));
            const out = [];
            for (const side of [-1, 1]) for (let i = 0; i < 240; i++) { const y = mix(top, b, i / 239); out.push([x + side * half(y), y, 0.6, 1.6]); }
            out.push(...line([x - half(b), b], [x + half(b), b], 160, 0.6));
            const level = mix(b, top + 14, rest / 100);
            const count = Math.round(30 * rest);
            for (let i = 0; i < count; i++) {
                const y = mix(level, b - 4, Math.sqrt(noise(i + 0.4)));
                const u = noise(i + 0.8) * 2 - 1;
                const wave = Math.sin(u * 4 + t * 1.6) * 5 * (1 - (y - level) / Math.max(1, b - level));
                out.push([x + u * (half(y) - 7), y + wave, 0.45 + 0.4 * noise(i), 1.6]);
            }
            return out;
        },
        orte: (w, h) => { const v = vessel(w, h); return [[v.x, (v.t + v.b) / 2]]; },
    }, 'vorrat', [{ side: 'mittig wert gross', value: `${rest} %`, text: 'übrig' }]];
}

/* ---------- a row of medals on their ribbons ---------- */
export function orden({ zahl: n, current = -1 }) {
    const spot = (i, w, h) => {
        const box = room(w, h);
        const cols = Math.min(n, Math.max(1, Math.ceil(Math.sqrt(n * 1.5))));
        const rows = Math.ceil(n / cols);
        const row = Math.floor(i / cols);
        const inRow = row === rows - 1 ? n - row * cols : cols;
        const cw = Math.min((box.r - box.l) / cols, 130);
        const ch = Math.min((box.b - box.t) / rows, cw * 1.35);
        return { x: w / 2 + (i % cols - (inRow - 1) / 2) * cw, y: (box.t + box.b) / 2 + (row - (rows - 1) / 2) * ch + ch * 0.12, r: Math.min(cw, ch) * 0.27 };
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const each = clamp(Math.floor(4600 / n), 90, 700);
            return Array.from({ length: n }, (_, i) => {
                const { x, y, r } = spot(i, w, h);
                const light = lit(current, i, 0.85, 0.3);
                const swing = Math.sin(t * 1.4 + i) * r * 0.08;
                const top = y - r * 2.3;
                return [...line([x - r * 0.62, top], [x + swing, y - r], Math.floor(each * 0.14), light * 0.7, 3), ...line([x + r * 0.62, top], [x + swing, y - r], Math.floor(each * 0.14), light * 0.7, 3),
                    ...line([x - r * 0.62, top], [x + r * 0.62, top], Math.floor(each * 0.08), light * 0.7), ...circle(x + swing, y, r, Math.floor(each * 0.24), light),
                    ...disc(x + swing, y, r * 0.7, Math.floor(each * 0.4), light * 0.75)];
            }).flat();
        },
        orte: (w, h) => { const s = spot(Math.max(0, current), w, h); return [[s.x, s.y + s.r + 6]]; },
        treffer: (x, y, w, h) => Array.from({ length: n }, (_, i) => spot(i, w, h)).findIndex(s => Math.hypot(s.x - x, s.y - y) < s.r * 1.3),
    }, 'orden', [{ side: 'still u', text: '' }]];
}

/* ---------- own figure beside the team's ---------- */
export function vergleich({ reihen, current = -1 }) {
    const n = reihen.length;
    const plan = (i, w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) / n, 110);
        const y = (box.t + box.b) / 2 + (i - (n - 1) / 2) * high;
        const [own, team] = [reihen[i][0] ?? 0, reihen[i][1]];
        const most = Math.max(own, team ?? 0, 1);
        const x = v => mix(box.l, box.r, v / most * 0.96);
        return { y, high, l: box.l, own: x(own), team: team == null ? null : x(team), none: own === 0 };
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const each = Math.floor(3800 / n);
            return reihen.flatMap((_, i) => {
                const p = plan(i, w, h);
                const light = lit(current, i, 0.8, 0.22);
                const bar = Math.min(26, p.high * 0.34);
                const out = p.none ? disc(p.l + 3, p.y, 4, 24, light * 0.7) : block(p.l, p.y - bar / 2, p.own, p.y + bar / 2, Math.max(40, Math.floor(each * (p.own - p.l) / (w * 0.9))), light);
                // the mark of the team
                if (p.team != null) out.push(...line([p.team, p.y - bar], [p.team, p.y + bar], 46, light, 1, 1.9));
                return out;
            });
        },
        orte: (w, h) => { const p = plan(Math.max(0, current), w, h); return [[p.team ?? p.own, p.y - 14]]; },
        treffer: (x, y, w, h) => reihen.findIndex((_, i) => { const p = plan(i, w, h); return Math.abs(y - p.y) < p.high / 2; }),
    }, 'vergleich', [reihen[Math.max(0, current)]?.[1] == null ? { side: 'still o', text: '' } : { side: 'o', text: 'So viel macht das Team' }]];
}

/* ---------- the house as a tree: the Board on top, below it the units, below their leads the people by rank ---------- */
const NONE = { teile: [], leute: [] };
// what a pointed unit answers with, far above any place of an agent
const UNIT = 1000;
const letters = (text, size) => text.length * size;
// widest rank below a name before it takes a second line
const RANK = 112;
const byRank = (list, leute) => list.reduce((groups, i) => {
    const last = groups.at(-1);
    if (last && leute[last[0]][1] === leute[i][1]) last.push(i);
    else groups.push([i]);
    return groups;
}, []);

// where everybody stands; open: the part that gets the room, the largest others fold up when it gets tight
function house(stock, w, h, open) {
    // a small house takes the height it is given
    for (const airy of h < 420 ? [] : [1.7, 1.5, 1.3, 1.15]) {
        const plan = stand(stock, w, h, open, airy);
        if (plan.units.every(u => !u.folded && u.columns.length < 2) && plan.foot < h - 24) return plan;
    }
    return stand(stock, w, h, open, 1);
}
function stand({ teile, leute }, w, h, open, airy) {
    const low = h < 420;
    const size = low ? { top: 34, tier: 20, tall: 20, gap: 14, head: 12, line: 8, rank: 0, foot: 8, edge: 14, min: 34, part: 10 }
        : { top: 30, tier: 38 * airy, tall: 51 * airy, gap: 22 * airy, head: 21 + 4 * (airy - 1), line: 21 * Math.min(airy, 1.35), rank: 20 * airy, foot: 8, edge: 14, min: 104, part: 24 };
    const kids = u => teile.flatMap((t, i) => t[1] === u ? [i] : []);
    const own = u => leute.flatMap((p, i) => p[2] === u ? [i] : []);
    const spots = leute.map(() => ({ x: 0, y: 0, named: !low }));
    const units = teile.map((_, u) => {
        const people = own(u);
        const deep = kids(u).length > 0;
        const leads = byRank(people.filter(i => leute[i][3]), leute);
        return { u, leads, others: people.filter(i => !leute[i][3]), kids: deep ? kids(u) : [], folded: low, terse: false, x: 0, columns: [] };
    });
    if (!units.length) return { units, spots, size, low, foot: 0 };
    const wide = i => low ? 16 : Math.max(letters(leute[i][0], 8.8), units[leute[i][2]].terse ? 0 : Math.min(RANK, letters(leute[i][1], 5.9))) + 28;
    // a long rank takes two lines
    const high = row => row.some(i => letters(leute[i][1], 5.9) > RANK) ? size.tall : size.tier;
    // heights first
    const tiers = (unit, y) => {
        unit.end = y - size.head * 0.6;
        for (const row of unit.leads) {
            row.forEach(i => { spots[i].y = y; });
            unit.end = y;
            y += high(row);
        }
        // below the words of the last lead
        unit.bus = unit.leads.length ? y - size.tier + size.gap + (low ? 6 : 8) : unit.end + size.gap;
        unit.kids.forEach(k => {
            const kid = units[k];
            kid.head = unit.bus + size.head * 0.75;
            tiers(kid, kid.head + size.head);
        });
    };
    units[0].head = size.top - size.head;
    tiers(units[0], size.top);
    const leaves = units.filter(p => p.u > 0 && !p.kids.length);
    const called = unit => low || unit.terse ? teile[unit.u][0].split(' ')[0] : teile[unit.u][0];
    // names flow into as many columns as the height needs
    const flow = unit => {
        unit.list = unit.leads.length ? unit.bus + (low ? 0 : 4) : unit.head + size.head * 0.7;
        const room = h - size.foot - unit.list;
        unit.columns = [];
        if (unit.folded) {
            const each = low ? 4 : 9;
            unit.wide = Math.max(unit.terse ? 64 : size.min, ...unit.leads.map(row => row.reduce((n, i) => n + wide(i), 0)), letters(called(unit), 9) + 34);
            unit.grid = Math.min(each, Math.max(3, Math.floor((unit.wide - 24) / (low ? 7 : 13))));
            return;
        }
        let [column, y] = [null, Infinity];
        const step = Math.max(low ? 0 : 104, ...unit.others.map(i => letters(leute[i][0], 7.9) + 34), ...unit.others.map(i => letters(leute[i][1], 5.7) + 20));
        for (const group of byRank(unit.others, leute)) {
            // a rank never stands alone at the foot
            if (y + size.rank + size.line > room) unit.columns.push(column = { ranks: [], people: [], end: 0 }), y = 0;
            column.ranks.push([leute[group[0]][1], y + size.rank / 2]);
            y += size.rank;
            for (const i of group) {
                if (y + size.line > room) unit.columns.push(column = { ranks: [], people: [], end: 0 }), y = 0;
                column.people.push([i, y + size.line / 2]);
                column.end = y + size.line / 2;
                y += size.line;
            }
            y += low ? 0 : 5;
        }
        unit.step = step;
        unit.wide = Math.max(size.min, unit.columns.length * step, ...unit.leads.map(row => row.reduce((n, i) => n + wide(i), 0)), letters(called(unit), 9) + 34);
    };
    let part = size.part;
    const need = () => leaves.reduce((n, l) => n + l.wide, 0) + part * Math.max(0, leaves.length - 1) + size.edge * 2;
    leaves.forEach(flow);
    // the gaps give way before a name does
    if (need() > w) part *= 0.4;
    while (need() > w) {
        const next = leaves.filter(l => !l.folded && l.u !== open && l.others.length > 3).sort((a, b) => b.wide - a.wide)[0];
        if (!next) break;
        next.folded = true;
        flow(next);
    }
    // still too wide: whoever steps back keeps the name only
    for (const far of leaves.filter(l => l.u !== open && !low)) {
        if (need() <= w) break;
        far.terse = true;
        flow(far);
    }
    // what is left goes to the open part, else between all
    const spare = Math.max(0, w - need());
    const chosen = leaves.some(l => l.u === open);
    const pad = l => chosen ? (l.u === open ? spare * 0.6 : spare * 0.4 / Math.max(1, leaves.length - 1)) : spare / leaves.length;
    let x = size.edge;
    for (const leaf of leaves) {
        const extra = Math.min(pad(leaf), low ? 40 : 190);
        leaf.x = x + extra * 0.35;
        x += leaf.wide + extra + part;
    }
    // a tree narrower than the stage stands in its middle
    const shift = Math.max(0, (w - size.edge - (x - part)) / 2);
    leaves.forEach(l => { l.x += shift; });
    const row = (unit, center) => unit.leads.forEach(people => {
        let at = center ? unit.x - people.slice(0, -1).reduce((n, i) => n + wide(i), 0) / 2 : unit.x;
        for (const i of people) {
            spots[i].x = at;
            at += wide(i);
        }
    });
    const settle = unit => {
        if (unit.kids.length) {
            unit.kids.forEach(k => settle(units[k]));
            const [first, last] = [units[unit.kids[0]], units[unit.kids.at(-1)]];
            unit.x = (first.x + last.x) / 2;
            row(unit, true);
            return;
        }
        row(unit, false);
        if (unit.folded) {
            unit.others.forEach((i, k) => {
                const cell = low ? 7 : 13;
                Object.assign(spots[i], { x: unit.x + (low ? 0 : 14) + (k % unit.grid) * cell, y: unit.list + (low ? 2 : 8) + Math.floor(k / unit.grid) * cell, named: false });
            });
            unit.foot = unit.list + (low ? 2 : 8) + Math.ceil(unit.others.length / unit.grid) * (low ? 7 : 13);
            return;
        }
        const slot = unit.columns.length ? Math.max(unit.step, 0) : 0;
        unit.columns.forEach((column, k) => {
            column.x = unit.x + k * slot;
            for (const [i, y] of column.people) Object.assign(spots[i], { x: column.x + 14, y: unit.list + y, spine: column.x });
        });
    };
    settle(units[0]);
    return { units, spots, size, low, wide, called, foot: Math.max(...spots.map(s => s.y)) };
}

// the thread from one agent to one above, along the lines of the tree
function thread({ units, spots, low }, leute, i, up) {
    const [here, there] = [spots[i], spots[up]];
    let unit = units[leute[i][2]];
    const goal = units[leute[up][2]];
    const way = [[here.x, here.y]];
    let x = here.x;
    if (!leute[i][3]) {
        const junction = unit.list - (unit.leads.length ? 6 : 2);
        if (here.spine !== undefined) {
            way.push([here.spine, here.y], [here.spine, junction]);
            x = here.spine;
        } else way.push([x, junction]);
        if (unit === goal) return [...way, [there.x, junction], [there.x, there.y]];
        way.push([unit.x, junction]);
        x = unit.x;
    } else if (unit === goal) {
        const y = here.y - (low ? 8 : 11);
        return [...way, [x, y], [there.x, y], [there.x, there.y]];
    }
    while (unit !== goal) {
        const over = units.find(p => p.kids.includes(unit.u));
        if (!over) break;
        way.push([x, over.bus]);
        x = over === goal ? there.x : over.x;
        way.push([x, over.bus]);
        unit = over;
    }
    return [...way, [there.x, there.y]];
}

// lines that lie on each other are drawn once
function threads(plan, leute) {
    const lanes = new Map();
    // a part without people still hangs in the tree
    const stubs = plan.units.flatMap(over => over.kids.map(k => plan.units[k]).filter(u => !u.leads.length && !u.others.length && !u.kids.length)
        .map(u => [[over.x, over.bus], [u.x, over.bus], [u.x, u.head]]));
    const ways = [...leute.flatMap((p, i) => p[4].map(up => thread(plan, leute, i, up))), ...stubs];
    ways.forEach(way => way.reduce((a, b) => {
        const flat = Math.abs(a[1] - b[1]) < 0.5;
        const [key, from, to] = flat ? [`w${Math.round(a[1])}`, a[0], b[0]] : [`s${Math.round(a[0])}`, a[1], b[1]];
        if (Math.abs(from - to) > 0.5) lanes.set(key, [...lanes.get(key) ?? [], [Math.min(from, to), Math.max(from, to)]]);
        return b;
    }));
    const out = [];
    for (const [key, parts] of lanes) {
        const at = +key.slice(1);
        let end = -Infinity;
        for (const [from, to] of parts.sort((a, b) => a[0] - b[0])) {
            for (let v = Math.max(from, end); v < to; v += 5.5) out.push(key[0] === 'w' ? [v, at] : [at, v]);
            end = Math.max(end, to);
        }
    }
    return out;
}

let stood = '';
export function baum({ current = -1, hell = null, offen = null }, at) {
    const read = JSON.parse(at.cube || '[]');
    const { teile, leute } = Array.isArray(read) ? NONE : read;
    const open = offen ?? -1;
    let known = ['', null];
    const plan = (w, h) => {
        const key = `${w}|${h}`;
        if (known[0] !== key) known = [key, house({ teile, leute }, w, h, open)];
        return known[1];
    };
    const steps = (() => {
        const way = new Set();
        for (let next = current >= 0 && leute[current] ? [current] : []; next.length;) {
            next.forEach(i => way.add(i));
            next = [...new Set(next.flatMap(i => leute[i][4]))].filter(i => !way.has(i));
        }
        return way;
    })();
    // the open part with everyone who leads it
    const inside = u => { for (let p = u; p >= 0; p = teile[p][1]) if (p === open) return true; return false; };
    const above = new Set();
    if (open > 0) for (let p = teile[open]?.[1] ?? -1; p >= 0; p = teile[p][1]) above.add(p);
    const near = u => open < 0 || inside(u) || above.has(u);
    const glow = steps.size ? steps : hell ? new Set(hell) : null;
    const lit = u => leute.some((p, i) => p[2] === u && glow.has(i));
    const light = i => glow ? glow.has(i) ? 1 : near(leute[i][2]) ? 0.4 : 0.26 : near(leute[i][2]) ? leute[i][3] ? 1 : 0.8 : 0.3;
    // a head is one round dot, a few grains deep so it still gathers out of the swarm
    const GRAINS = 5;
    const box = (p, i, wide) => leute[i][3] ? [p.x - 12, p.y - 15, p.x + wide(i) - 6, p.y + 28] : [p.x - 10, p.y - 10.5, p.x + Math.max(90, letters(leute[i][0], 8.2) + 20), p.y + 10.5];
    const hit = (x, y, [l, t, r, b]) => x > l && x < r && y > t && y < b;
    const quiet = u => glow || !near(u) ? ' matt' : '';
    return [{
        kind: 'statistik', current: -1, lebendig: steps.size > 1, eile: 1.15, reichweite: 14,
        punkte(w, h, t = 0) {
            const p = plan(w, h);
            const out = [];
            // the same agents in the same order, so an opening part glides
            leute.forEach((_, i) => {
                const at = p.spots[i];
                const across = (p.low ? leute[i][3] ? 8 : 4.5 : leute[i][3] ? 14 : at.named ? 7.5 : 7) * (i === current ? 1.35 : 1);
                for (let k = 0; k < GRAINS; k++) out.push([at.x, at.y, light(i), across]);
            });
            const dim = glow ? 0.26 : 0.42;
            for (const [x, y] of threads(p, leute)) out.push([x, y, dim, 1.4]);
            // the way up lights and runs
            for (const i of steps) for (const up of leute[i][4]) {
                const way = thread(p, leute, i, up);
                const parts = way.slice(1).map((b, k) => Math.abs(b[0] - way[k][0]) + Math.abs(b[1] - way[k][1]));
                const all = parts.reduce((a, b) => a + b, 0);
                for (let v = 0, k = 0, done = 0; v < all; v += 3.2) {
                    while (k < parts.length - 1 && v - done > parts[k]) done += parts[k++];
                    const f = parts[k] ? (v - done) / parts[k] : 0;
                    const run = ((v / 90 - t * 1.4) % 1 + 1) % 1;
                    out.push([mix(way[k][0], way[k + 1][0], f), mix(way[k][1], way[k + 1][1], f), 1, 1.7 + (run > 0.8 ? 1.5 : 0)]);
                }
            }
            return out.length ? out : circle(w / 2, h / 2, Math.min(w, h) * 0.2, 300, 0.3);
        },
        worte(w, h) {
            const p = plan(w, h);
            // names fade in where the part opened, not at every move of the pointer
            const key = `${w}|${h}|${open}|${leute.length}`;
            const fresh = key === stood ? '' : ' neu';
            stood = key;
            const [texts, places] = [[], []];
            const add = (side, text, x, y, value) => { texts.push({ side: `haus ${side}${fresh}`, text, value }); places.push([x, y]); };
            for (const unit of p.units) {
                const seats = teile[unit.u][2];
                const mark = `teil${glow ? lit(unit.u) ? '' : ' matt' : unit.u === open ? ' an' : near(unit.u) ? '' : ' matt'}`;
                if (p.low) {
                    if (unit.u && !unit.kids.length) add(`${mark} eng`, p.called(unit), unit.x - 4, unit.head);
                    continue;
                }
                add(mark, p.called(unit), unit.x + 12, unit.head, seats);
                if (unit.folded && unit.others.length) add(`mehr${quiet(unit.u)}`, 'Namen zeigen', unit.x + 9, unit.foot + 10);
                unit.columns.forEach(c => c.ranks.forEach(([rank, y]) => add(`grad${quiet(unit.u)}`, rank, c.x + 10, unit.list + y)));
            }
            if (!p.low) leute.forEach(([name, rank, unit, lead], i) => {
                const at = p.spots[i];
                if (!at.named && i !== current) return;
                const tone = glow ? glow.has(i) ? ' an' : ' matt' : near(unit) ? '' : ' matt';
                if (!at.named) add('name an', name, at.x + 8, at.y);
                else if (lead) add(`fuehrt${tone}`, name, at.x + 14, at.y, p.units[unit].terse ? undefined : rank);
                else add(`name${tone}`, name, at.x + 11, at.y);
            });
            else for (const i of steps) add('name an', leute[i][0], p.spots[i].x + 6, p.spots[i].y);
            return [texts, places];
        },
        treffer(x, y, w, h) {
            const p = plan(w, h);
            const agent = leute.findIndex((_, i) => p.spots[i].named && hit(x, y, box(p.spots[i], i, p.wide)));
            if (agent >= 0) return agent;
            const unit = p.units.find(part => hit(x, y, [part.x - 6, part.head - 13, part.x + 200, part.head + 13])
                || (part.folded && hit(x, y, [part.x - 6, part.head - 13, part.x + part.wide, (part.foot ?? part.head) + 24])));
            return unit ? UNIT + unit.u : -1;
        },
    }, 'baum', []];
}

/* ---------- the podium: the first three on their steps ---------- */
export function podest({ plaetze }) {
    // second on the left, third on the right
    const order = [1, 0, 2].filter(k => plaetze[k]);
    const step = (k, w, h) => {
        const box = room(w, h);
        const wide = Math.min((box.r - box.l) / 3, 190);
        const high = Math.min(box.b - box.t, 480);
        const at = order.indexOf(k);
        const x = w / 2 + (at - (order.length - 1) / 2) * wide;
        const tall = high * [0.42, 0.29, 0.19][k];
        return { x, l: x - wide / 2 + 4, r: x + wide / 2 - 4, t: box.b - tall, b: box.b, s: Math.min(wide * 0.62, high * 0.27) };
    };
    return [{
        kind: 'statistik', current: -1, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            for (const k of order) {
                const p = step(k, w, h);
                const light = [0.95, 0.7, 0.55][k];
                out.push(...block(p.l, p.t, p.r, p.b, 620, light * 0.5), ...line([p.l, p.t], [p.r, p.t], 120, light, 1, 1.9));
                const jump = k === 0 ? Math.abs(Math.sin(t * 2.2)) * 7 : 0;
                out.push(...head(k, p.x, p.t - p.s * 0.72 - jump, p.s, 620, light, k === 2 ? 1 : -1));
            }
            // a little confetti over the first
            const top = step(0, w, h);
            for (let i = 0; i < 150; i++) {
                const fall = (noise(i) + t * 0.05 * (0.6 + noise(i + 3))) % 1;
                out.push([top.x + (noise(i + 1) - 0.5) * (w * 0.7), mix(20, top.t, fall), 0.75 * (1 - fall), 2]);
            }
            return out;
        },
        orte: (w, h) => order.map(k => { const p = step(k, w, h); return [p.x, p.t + 12]; }),
    }, 'podest', order.map(k => ({ side: 'u wert', value: `${k + 1}.`, text: `${plaetze[k][0]}, ${zahl(plaetze[k][1])}` }))];
}

/* ---------- the race: how far each runner is on the way to the first ---------- */
export function rennen({ laeufer, ziel, current = -1 }) {
    const n = laeufer.length;
    const lane = (i, w, h) => {
        const box = room(w, h);
        const high = Math.min((box.b - box.t) / Math.max(1, n), 104);
        const s = Math.min(high * 0.6, 62);
        const y = (box.t + box.b) / 2 + (i - (n - 1) / 2) * high;
        // the names stand before the start
        const [from, to] = [box.l + (box.low ? 96 : 138), box.r - s * 0.9];
        return { y, high, s, from, to, x: mix(from, to, clamp(laeufer[i][1] / ziel, 0, 1)) };
    };
    return [{
        kind: 'statistik', current, lebendig: true,
        punkte(w, h, t = 0) {
            const out = [];
            if (!n) return out;
            const [first, last] = [lane(0, w, h), lane(n - 1, w, h)];
            const [top, bottom] = [first.y - first.high / 2, last.y + last.high / 2];
            // the finish in squares
            const cell = 9;
            for (let y = top, row = 0; y < bottom; y += cell, row++) for (const col of [0, 1]) if ((row + col) % 2 === 0) out.push(...block(first.to + first.s * 0.55 + col * cell, y, first.to + first.s * 0.55 + (col + 1) * cell, y + cell, 9, 0.75));
            laeufer.forEach((_, i) => {
                const p = lane(i, w, h);
                const light = lit(current, i, 0.8, 0.26);
                out.push(...line([p.from, p.y + p.s * 0.5], [p.to, p.y + p.s * 0.5], 90, 0.16));
                const pace = Math.sin(t * 7 + i * 1.7) * (current === i ? 3 : 1.4);
                out.push(...head(i, p.x, p.y + pace, p.s, 300, light));
                // dust behind the runner
                const dust = Math.floor(90 * (p.x - p.from) / Math.max(1, p.to - p.from));
                for (let k = 0; k < dust; k++) {
                    const back = noise(k + i * 31);
                    out.push([mix(p.x - p.s * 0.45, p.from, back), p.y + p.s * 0.45 - noise(k + 7) * p.s * 0.4 * back, light * 0.6 * (1 - back), 1.5]);
                }
            });
            return out;
        },
        orte: (w, h) => laeufer.map((_, i) => { const p = lane(i, w, h); return [p.from - (h < 420 ? 96 : 138), p.y + 8]; }),
        treffer: (x, y, w, h) => laeufer.findIndex((_, i) => { const p = lane(i, w, h); return Math.abs(y - p.y) < p.high / 2; }),
    }, 'rennen', laeufer.map(([name, points]) => ({ side: 'schwelle rang', text: `${name} ${zahl(points)}` }))];
}

export const PERSONAL = { aufstieg, bausteine, noten, vorrat, orden, vergleich, baum, podest, rennen };
