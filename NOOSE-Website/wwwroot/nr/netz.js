// The net of relations on the large stage. The page hands over records, threads and places; here they settle,
// follow the hand and are drawn: in grains for a readable net, as plain lines and outlines for a crowded one.
const TAU = Math.PI * 2;
const GOLDEN = 2.399963;
const GRAINY = 150;
const [NODE_DOTS, TIE_DOTS] = [4000, 2700];
const [LOW, HIGH] = [0.03, 5];
// share of the way per step
const PULL = [0.5, 0.18];
const [SPRING, DAMP] = [30, 7];
const SIGN = { full: 1, rim: 2, key: 4, focus: 8, old: 16 };
const [TORN, DOUBLED] = [1, 2];
const TEAR = [0.42, 0.58];
const FONT = '14px Inter, system-ui, sans-serif';
const NEAR = '#fafafb';

const corners = (count, turn) => angle => {
    const part = TAU / count;
    return Math.cos(part / 2) / Math.cos((((angle - turn) % part) + part) % part - part / 2);
};
const [six, four, three] = [corners(6, Math.PI / 2), corners(4, Math.PI / 4), corners(3, -Math.PI / 2)];
// how far the outline lies from the middle
const OUTLINES = {
    kreis: () => 1,
    eck: angle => 1.12 * six(angle),
    quadrat: angle => 1.22 * four(angle),
    dreieck: angle => 1.42 * three(angle),
    blatt: angle => Math.min(0.78 / Math.abs(Math.cos(angle)), 1.1 / Math.abs(Math.sin(angle))),
};
const TURNS = {
    eck: [6, Math.PI / 2, 1.12], quadrat: [4, Math.PI / 4, 1.22], dreieck: [3, -Math.PI / 2, 1.42],
};

const size = ties => 8 + Math.min(26, ties * 3.2);
const reduced = matchMedia('(prefers-reduced-motion: reduce)');

function load(json, before) {
    let data = null;
    try {
        data = JSON.parse(json);
    } catch {
        return null;
    }
    const nodes = (data?.k ?? []).map(([id, name, word, outline, ties, signs, at, x, y, group]) => ({
        id, name, word, ties, signs, at, group, hx: x, hy: y, x: 0, y: 0, vx: 0, vy: 0, off: null, near: new Set(),
        rim: OUTLINES[outline] ?? OUTLINES.kreis, outline, r: data.weg ? 24 : size(ties), long: 0, side: 0,
    }));
    if (!nodes.length) return null;
    const pairs = new Map();
    const ties = (data.f ?? []).filter(([a, b]) => nodes[a] && nodes[b]).map(([a, b, kind, quiet, word]) => {
        nodes[a].near.add(b);
        nodes[b].near.add(a);
        const pair = Math.min(a, b) * nodes.length + Math.max(a, b);
        const nth = pairs.get(pair) ?? 0;
        pairs.set(pair, nth + 1);
        const way = (nth % 2 ? -1 : 1) * (a < b ? 1 : -1);
        return { a, b, kind, quiet: !!quiet, word, bend: way * (0.07 + 0.11 * Math.ceil(nth / 2)), dots: 0 };
    });
    nodes.forEach(n => {
        const old = before?.get(n.id);
        // newcomers grow out of someone known
        const from = old ?? [...n.near].map(i => before?.get(nodes[i].id)).find(Boolean);
        [n.x, n.y] = from ? [from.x, from.y] : [n.hx * 0.1, n.hy * 0.1];
    });
    const grainy = nodes.length <= GRAINY;
    if (grainy) spend(nodes, ties);
    return { nodes, ties, grainy, path: !!data.weg, groups: grouped(nodes, !!data.gruppen), focus: nodes.findIndex(n => n.signs & SIGN.focus) };
}

// every record and thread keeps its grains
function spend(nodes, ties) {
    const wish = nodes.map(n => 40 + n.r * 9);
    const share = Math.min(1, NODE_DOTS / wish.reduce((a, b) => a + b, 0));
    nodes.forEach((n, i) => { n.dots = Math.max(14, Math.round(wish[i] * share)); });
    const long = ties.map(({ a, b, kind, quiet }) =>
        Math.hypot(nodes[a].hx - nodes[b].hx, nodes[a].hy - nodes[b].hy) * (kind === DOUBLED ? 1.7 : quiet ? 0.6 : 1) / 3);
    const part = Math.min(1, TIE_DOTS / (long.reduce((a, b) => a + b, 0) || 1));
    ties.forEach((tie, i) => { tie.dots = Math.max(4, Math.round(long[i] * part)); });
}

function grouped(nodes, wanted) {
    const groups = new Map();
    if (wanted) nodes.forEach((n, i) => groups.set(n.group, [...groups.get(n.group) ?? [], i]));
    return [...groups.values()].filter(g => g.length > 2);
}

/** The net of the page, drawn by the swarm; the page tells its state in attributes and hears of the hand. */
export function network({ root, stage, labels, main, swarm, calm, phone }) {
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const still = () => calm() || reduced.matches;
    const ruler = document.createElement('canvas').getContext('2d');

    let [source, told, version, net] = ['', '', 0, null];
    let [chosen, until, free, tying] = [-1, 0, false, false];
    let pointed = -1;
    // view and where it is heading
    let [view, goal, moved] = [{ x: 0, y: 0, k: 1 }, { x: 0, y: 0, k: 1 }, false];
    let [width, height, flip] = [0, 0, false];
    let [clock, checked, moving] = [0, 0, false];
    // something changed since the last placing
    let [dirty, fresh] = [false, false];
    const pointers = new Map();
    let [grabbed, rubber, travelled, tapped] = [null, null, 0, -1];
    const written = new Map();

    /* ---------- places ---------- */
    // the places leave room for the full size
    const zoomed = () => Math.min(1.7, view.k > 1 ? Math.sqrt(view.k) : view.k * 1.12);
    const least = net => net.grainy ? 4 : 2.2;
    const wide = (n, scale) => Math.max(least(net), n.r * scale);
    const project = (x, y) => flip
        ? [width / 2 + y * view.k + view.x, height / 2 + x * view.k + view.y]
        : [width / 2 + x * view.k + view.x, height / 2 + y * view.k + view.y];
    const spot = n => project(n.x, n.y);
    const back = (sx, sy) => {
        const [x, y] = [(sx - width / 2 - view.x) / view.k, (sy - height / 2 - view.y) / view.k];
        return flip ? [y, x] : [x, y];
    };
    const late = n => until > 0 && n.at > until;

    function measure() {
        const [w, h] = [stage.offsetWidth, stage.offsetHeight];
        if (w === width && h === height) return false;
        [width, height] = [w, h];
        // an upright stage turns the net
        flip = h > w * 1.05;
        return true;
    }

    function fit(snap = false, only = null) {
        if (!net || !width) return;
        // the foot covers the lowest part
        const [side, top, foot] = phone.matches ? [44, 26, 34] : [80, 34, (main.querySelector('.netz-fuss')?.offsetHeight ?? 60) + 40];
        const box = [Infinity, Infinity, -Infinity, -Infinity];
        for (const n of only ?? net.nodes) {
            const [x, y] = flip ? [n.hy, n.hx] : [n.hx, n.hy];
            [box[0], box[1], box[2], box[3]] = [Math.min(box[0], x - n.r), Math.min(box[1], y - n.r), Math.max(box[2], x + n.r), Math.max(box[3], y + n.r)];
        }
        const k = Math.max(LOW, Math.min(1.5, (width - 2 * side) / (box[2] - box[0]), (height - top - foot) / (box[3] - box[1])));
        goal = { k, x: -(box[0] + box[2]) / 2 * k, y: -(box[1] + box[3]) / 2 * k + (top - foot) / 2 };
        moved = false;
        if (snap || still()) view = { ...goal };
        wake();
    }

    function centre(i, least = 0) {
        const n = net?.nodes[i];
        if (!n) return;
        const k = Math.max(goal.k, least);
        const [x, y] = flip ? [n.hy, n.hx] : [n.hx, n.hy];
        goal = { k, x: -x * k, y: -y * k - (phone.matches ? 0 : 40) };
        moved = true;
        if (still()) view = { ...goal };
        wake();
    }

    function zoom(factor, px, py) {
        const k = Math.max(LOW, Math.min(HIGH, view.k * factor));
        const [dx, dy] = [px - width / 2, py - height / 2];
        view = { k, x: dx - (dx - view.x) * k / view.k, y: dy - (dy - view.y) * k / view.k };
        goal = { ...view };
        moved = true;
        wake();
    }

    function wake() {
        if (!net) return;
        moving = dirty = true;
        swarm.wake();
    }

    /* ---------- motion ---------- */
    function settle(dt) {
        let busy = false;
        const ease = 1 - Math.exp(-7 * dt);
        for (const key of ['x', 'y', 'k']) {
            const way = goal[key] - view[key];
            if (Math.abs(way) > (key === 'k' ? goal.k * 0.001 : 0.2)) busy = true;
            view[key] = busy ? view[key] + way * ease : goal[key];
        }
        const damp = Math.exp(-DAMP * dt);
        net.nodes.forEach((n, i) => {
            if (grabbed?.i === i && grabbed.on) return void (busy = true);
            const [gx, gy] = n.off ? [n.hx + n.off[0], n.hy + n.off[1]] : [n.hx, n.hy];
            if (still()) return void ([n.x, n.y, n.vx, n.vy] = [gx, gy, 0, 0]);
            n.vx = (n.vx + (gx - n.x) * SPRING * dt) * damp;
            n.vy = (n.vy + (gy - n.y) * SPRING * dt) * damp;
            n.x += n.vx * dt;
            n.y += n.vy * dt;
            if (Math.abs(gx - n.x) + Math.abs(gy - n.y) > 0.4 || Math.abs(n.vx) + Math.abs(n.vy) > 1.5) busy = true;
            else [n.x, n.y, n.vx, n.vy] = [gx, gy, 0, 0];
        });
        return busy;
    }

    /* ---------- drawing ---------- */
    const attention = () => pointed >= 0 ? pointed : chosen;
    function light() {
        const at = attention();
        const near = at < 0 ? null : net.nodes[at].near;
        return { at, node: i => at < 0 || i === at || near.has(i), tie: tie => tie.a === at || tie.b === at };
    }

    // the visible part of a thread, from rim to rim
    function way({ a, b, bend }, scale) {
        const [from, to] = [net.nodes[a], net.nodes[b]];
        if (late(from) || late(to)) return null;
        const [[ax, ay], [bx, by]] = [spot(from), spot(to)];
        if (Math.max(ax, bx) < 0 || Math.min(ax, bx) > width || Math.max(ay, by) < 0 || Math.min(ay, by) > height) return null;
        const long = Math.hypot(bx - ax, by - ay) || 1;
        const [start, stop] = [(wide(from, scale) + 3) / long, 1 - (wide(to, scale) + 3) / long];
        if (stop <= start) return null;
        const [dx, dy] = [bx - ax, by - ay];
        const lift = 4 * bend * Math.min(1, 340 / long);
        return {
            long, start, stop,
            at(t, aside = 0) {
                const up = lift * t * (1 - t);
                return [ax + dx * t - dy * (up + aside / long), ay + dy * t + dx * (up + aside / long)];
            },
        };
    }

    // grains, always as many in the same order
    function points() {
        if (!net?.grainy) return [];
        const out = [];
        const scale = zoomed();
        const lit = light();
        const put = (x, y, glow, grain) => out.push([x, y, x >= 0 && x <= width && y >= 0 && y <= height ? glow : 0, grain]);
        for (const tie of net.ties) {
            const line = way(tie, scale);
            const on = lit.at >= 0 && lit.tie(tie);
            const base = lit.at < 0 ? (net.path ? 0.75 : tie.kind ? 0.6 : 0.42) : on ? 0.62 : 0.07;
            for (let k = 0; k < tie.dots; k++) {
                if (!line) {
                    // dark, but never far from home
                    const [[ax, ay], [bx, by]] = [spot(net.nodes[tie.a]), spot(net.nodes[tie.b])];
                    put(ax + (bx - ax) * k / tie.dots, ay + (by - ay) * k / tie.dots, 0, 1.4);
                    continue;
                }
                let part = (k + 0.5) / tie.dots;
                let aside = 0;
                if (tie.kind === DOUBLED) aside = k % 2 ? 3.2 : -3.2;
                else if (tie.kind === TORN) {
                    // frayed towards the tear
                    part = part < 0.5 ? part * 2 * TEAR[0] : 1 - (1 - part) * 2 * (1 - TEAR[1]);
                    const frayed = Math.max(0, 1 - Math.min(Math.abs(part - TEAR[0]), Math.abs(part - TEAR[1])) / 0.16);
                    aside = Math.sin(k * 12.9) * 9 * frayed;
                }
                const [x, y] = line.at(line.start + (line.stop - line.start) * part, aside);
                // a glow runs along a lit thread
                const run = on || net.path ? Math.max(0, 1 - Math.abs(((part - clock * 0.45) % 1 + 1) % 1 - 0.5) * 9) : 0;
                put(x, y, Math.min(1, base + run * 0.5), (on ? 1.8 : 1.4) + run * 1.1);
            }
        }
        net.nodes.forEach((n, i) => {
            const [cx, cy] = spot(n);
            const r = wide(n, scale);
            const glow = late(n) ? 0 : (lit.node(i) ? 1 : 0.16) * (n.signs & SIGN.old ? 0.55 : 1);
            const full = n.signs & SIGN.full || i === lit.at;
            for (let k = 0; k < n.dots; k++) {
                const angle = k * GOLDEN;
                const gap = n.signs & SIGN.old && !full && Math.floor(((angle % TAU) / TAU) * 12) % 2;
                const far = r * n.rim(angle) * (full ? Math.sqrt((k + 0.5) / n.dots) : 1);
                put(cx + Math.cos(angle) * far, cy + Math.sin(angle) * far, gap ? glow * 0.15 : glow, 1.7);
            }
            if (n.signs & SIGN.rim) for (let k = 0; k < 36; k++) {
                const far = (r + 5) * n.rim(k * TAU / 36);
                put(cx + Math.cos(k * TAU / 36) * far, cy + Math.sin(k * TAU / 36) * far, glow, 1.6);
            }
            if (n.signs & SIGN.key) for (let k = 0; k < 48; k++) {
                const [angle, far] = [Math.floor(k / 4) * TAU / 12, r * 1.25 + 7 + (k % 4) * 3];
                put(cx + Math.cos(angle) * far, cy + Math.sin(angle) * far, glow * (1 - (k % 4) * 0.18), 1.6);
            }
            if (n.signs & SIGN.focus) for (let k = 0; k < 60; k++) {
                const [angle, far] = [k * TAU / 60 + clock * 0.25, r * 1.2 + (n.signs & SIGN.key ? 24 : 12)];
                put(cx + Math.cos(angle) * far, cy + Math.sin(angle) * far, glow * (0.35 + 0.65 * (k / 60)), 1.6);
            }
        });
        return out;
    }

    function trace(g, line, tie) {
        const pieces = tie.kind === TORN ? [[line.start, TEAR[0]], [TEAR[1], line.stop]] : [[line.start, line.stop]];
        for (const aside of tie.kind === DOUBLED ? [-2.6, 2.6] : [0]) for (const [from, to] of pieces) {
            if (to <= from) continue;
            // a parabola through its middle
            const [[ax, ay], [mx, my], [bx, by]] = [line.at(from, aside), line.at((from + to) / 2, aside), line.at(to, aside)];
            g.moveTo(ax, ay);
            if (line.long < 40) g.lineTo(bx, by);
            else g.quadraticCurveTo(2 * mx - (ax + bx) / 2, 2 * my - (ay + by) / 2, bx, by);
            // the torn ends point aside
            if (tie.kind === TORN && line.long > 30) {
                const [end, way] = from === line.start ? [[bx, by], 1] : [[ax, ay], -1];
                const [tx, ty] = line.at((from === line.start ? to : from) + way * 5 / line.long, 5);
                g.moveTo(end[0], end[1]);
                g.lineTo(tx, ty);
            }
        }
    }

    function shell(g, [x, y], r, outline) {
        if (outline === 'blatt') return g.rect(x - r * 0.78, y - r * 1.1, r * 1.56, r * 2.2);
        const [count, turn, wide] = TURNS[outline] ?? [];
        if (!count) {
            g.moveTo(x + r, y);
            return g.arc(x, y, r, 0, TAU);
        }
        for (let k = 0; k < count; k++) {
            const angle = turn + k * TAU / count;
            g[k ? 'lineTo' : 'moveTo'](x + Math.cos(angle) * r * wide, y + Math.sin(angle) * r * wide);
        }
        g.closePath();
    }

    // lines below the grains, or the whole crowded net
    function paint(g, left = 0, top = 0) {
        if (!net || !width) return;
        const scale = zoomed();
        const lit = light();
        g.save();
        g.translate(left, top);
        g.beginPath();
        g.rect(0, 0, width, height);
        g.clip();
        g.strokeStyle = g.fillStyle = NEAR;
        g.lineCap = g.lineJoin = 'round';
        for (const group of net.groups) halo(g, group, scale);
        const strength = net.grainy ? [0.13, 0.42, 0.04] : [0.3, 0.95, 0.05];
        // quiet, plain, lit, dimmed
        const stacks = [[], [], [], []];
        for (const tie of net.ties) stacks[lit.at < 0 ? (tie.quiet && !tie.kind ? 0 : 1) : lit.tie(tie) ? 2 : 3].push(tie);
        [strength[0] * (net.grainy ? 1 : 0.6), strength[0] * (net.grainy ? 1 : 1.5), strength[1], strength[2]].forEach((alpha, s) => {
            if (!stacks[s].length) return;
            g.globalAlpha = alpha;
            g.lineWidth = s === 2 ? 1.4 : 1;
            g.beginPath();
            for (const tie of stacks[s]) {
                const line = way(tie, scale);
                if (line) trace(g, line, tie);
            }
            g.stroke();
        });
        if (!net.grainy) crowd(g, lit, scale);
        if (rubber) {
            const from = net.nodes[rubber.i];
            const [x, y] = spot(from);
            g.globalAlpha = 0.9;
            g.lineWidth = 1.5;
            g.setLineDash([2, 5]);
            g.beginPath();
            g.moveTo(x, y);
            g.lineTo(rubber.x, rubber.y);
            g.stroke();
            g.setLineDash([]);
        }
        g.restore();
    }

    function crowd(g, lit, scale) {
        const stacks = new Map();
        net.nodes.forEach((n, i) => {
            if (late(n)) return;
            const [x, y] = spot(n);
            const r = wide(n, scale);
            if (x < -r || y < -r || x > width + r || y > height + r) return;
            // the busy ones stand out
            const alpha = (lit.node(i) ? lit.at >= 0 || n.signs & ~SIGN.old || n.ties > 7 ? 1 : n.ties > 2 ? 0.75 : 0.5 : 0.14) * (n.signs & SIGN.old ? 0.5 : 1);
            const key = `${alpha}|${n.signs & SIGN.full || i === lit.at ? 1 : 0}`;
            if (!stacks.has(key)) stacks.set(key, []);
            stacks.get(key).push([n, [x, y], r]);
        });
        for (const [key, stack] of stacks) {
            const [alpha, full] = key.split('|').map(Number);
            g.beginPath();
            for (const [n, at, r] of stack) shell(g, at, r, n.outline);
            // threads never shine through
            g.globalAlpha = 1;
            g.fillStyle = '#0c0c0d';
            g.fill();
            g.globalAlpha = alpha;
            g.fillStyle = NEAR;
            g.lineWidth = view.k > 0.5 ? 1.5 : 1;
            if (full) g.fill();
            g.stroke();
            g.beginPath();
            for (const [n, at, r] of stack) {
                if (n.signs & SIGN.rim) shell(g, at, r + 4, n.outline);
                if (n.signs & SIGN.focus) shell(g, at, r + 11, 'kreis');
                if (n.signs & SIGN.key) for (let k = 0; k < 12; k++) {
                    const [c, s] = [Math.cos(k * TAU / 12), Math.sin(k * TAU / 12)];
                    g.moveTo(at[0] + c * (r * 1.25 + 4), at[1] + s * (r * 1.25 + 4));
                    g.lineTo(at[0] + c * (r * 1.25 + 11), at[1] + s * (r * 1.25 + 11));
                }
            }
            g.stroke();
        }
    }

    // a soft skin around records that belong together
    function halo(g, group, scale) {
        const members = group.map(i => net.nodes[i]).filter(n => !late(n));
        if (members.length < 3) return;
        const round = members.flatMap(n => {
            const [x, y] = spot(n);
            const far = wide(n, scale) + 14;
            return Array.from({ length: 10 }, (_, k) => [x + Math.cos(k * TAU / 10) * far, y + Math.sin(k * TAU / 10) * far]);
        }).sort((a, b) => a[0] - b[0] || a[1] - b[1]);
        const turn = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
        const half = list => {
            const kept = [];
            for (const p of list) {
                while (kept.length > 1 && turn(kept.at(-2), kept.at(-1), p) <= 0) kept.pop();
                kept.push(p);
            }
            return kept.slice(0, -1);
        };
        const skin = [...half(round), ...half([...round].reverse())];
        g.beginPath();
        skin.forEach(([x, y], k) => {
            const [nx, ny] = skin[(k + 1) % skin.length];
            if (!k) g.moveTo((x + skin.at(-1)[0]) / 2, (y + skin.at(-1)[1]) / 2);
            g.quadraticCurveTo(x, y, (x + nx) / 2, (y + ny) / 2);
        });
        g.closePath();
        g.globalAlpha = 0.045;
        g.fill();
        g.globalAlpha = 0.4;
        g.lineWidth = 1;
        g.setLineDash([1, 6]);
        g.stroke();
        g.setLineDash([]);
    }

    /* ---------- names ---------- */
    const [TALL, HUBS, AFAR] = [23, 14, 45];
    const short = n => n.name.length > 26 ? `${n.name.slice(0, 25).trimEnd()}…` : n.name;
    function room(n, strong) {
        ruler.font = `${strong ? 600 : 400} ${FONT}`;
        if (strong) return ruler.measureText(n.name).width + ruler.measureText(n.word).width * 0.9 + 20;
        return n.long ||= ruler.measureText(short(n)).width + 12;
    }
    function corner(n, side, span, scale) {
        const [x, y] = spot(n);
        const r = wide(n, scale) * (n.outline === 'dreieck' ? 0.8 : 1.05) + (n.signs & SIGN.focus ? 14 : n.signs & (SIGN.key | SIGN.rim) ? 8 : 0);
        return [[x - span / 2, y + r + 4], [x - span / 2, y - r - 4 - TALL], [x + r + 6, y - TALL / 2], [x - r - 6 - span, y - TALL / 2]][side];
    }

    function names() {
        if (!net || !width) return;
        const scale = zoomed();
        const lit = light();
        const rank = i => i === lit.at ? 1e9 : net.nodes[i].signs & SIGN.focus ? 1e8 : (lit.at >= 0 && lit.node(i) ? 1e6 : 0) + net.nodes[i].ties;
        const seen = net.nodes.map((n, i) => i).filter(i => {
            const n = net.nodes[i];
            const [x, y] = spot(n);
            return !late(n) && lit.node(i) && x > 0 && y > 0 && x < width && y < height;
        }).sort((a, b) => rank(b) - rank(a) || a - b);
        const kept = [];
        const wanted = new Map();
        const most = phone.matches ? 16 : net.grainy || view.k > 0.6 ? 70 : 34;
        // from afar only the busiest are named
        const far = !net.grainy && view.k < 0.6 && lit.at < 0;
        for (const [rankAt, i] of seen.entries()) {
            if (wanted.size >= most || (far && rankAt >= AFAR)) break;
            const n = net.nodes[i];
            const strong = i === lit.at;
            const span = room(n, strong);
            let found = null;
            // the chosen one takes the best place, but always one
            for (const side of [n.side, 0, 1, 2, 3]) {
                const [x, y] = corner(n, side, span, scale);
                const box = [x, y, x + span, y + TALL];
                const inside = box[0] >= 2 && box[2] <= width - 2 && box[1] >= 2 && box[3] <= height - 2;
                if (!inside || kept.some(o => box[0] < o[2] && o[0] < box[2] && box[1] < o[3] && o[1] < box[3])) continue;
                if (covers(box, i, scale, !strong && (far || rankAt < HUBS))) continue;
                found = [side, box];
                break;
            }
            if (!found && strong) {
                const [x, y] = corner(n, 0, span, scale);
                const at = [Math.max(2, Math.min(width - span - 2, x)), Math.max(2, Math.min(height - TALL - 2, y))];
                found = [0, [...at, at[0] + span, at[1] + TALL]];
            }
            if (!found) continue;
            n.side = found[0];
            kept.push(found[1]);
            wanted.set(`k${i}`, { i, strong });
        }
        // what a thread says, once it is lit
        if (lit.at >= 0 || net.path) for (const [e, tie] of net.ties.entries()) {
            if (!tie.word || !(net.path || lit.tie(tie)) || wanted.size > most) continue;
            const line = way(tie, scale);
            if (!line || line.long < 70) continue;
            ruler.font = `400 ${FONT}`;
            const [[x, y], span] = [line.at(0.5), ruler.measureText(tie.word).width * 0.93 + 8];
            const box = [x - span / 2, y - TALL / 2, x + span / 2, y + TALL / 2];
            if (box[0] < 0 || box[2] > width || kept.some(o => box[0] < o[2] && o[0] < box[2] && box[1] < o[3] && o[1] < box[3])) continue;
            kept.push(box);
            wanted.set(`f${e}`, { tie });
        }
        for (const [key, element] of written) if (!wanted.has(key)) {
            element.remove();
            written.delete(key);
        }
        for (const [key, { i, strong, tie }] of wanted) {
            let element = written.get(key);
            if (!element) {
                element = document.createElement('span');
                written.set(key, element);
                labels.append(element);
            }
            const [kind, text] = tie ? ['lab wort', tie.word] : [`lab knoten${strong ? ' aktiv' : ''}`, strong ? net.nodes[i].name : short(net.nodes[i])];
            if (element.className === kind && element.dataset.t === text) continue;
            [element.className, element.dataset.t, element.textContent] = [kind, text, text];
            if (strong) {
                const word = document.createElement('small');
                word.textContent = net.nodes[i].word;
                element.append(word);
            }
        }
        follow();
    }
    // a name never lies on another record
    function covers([l, t, r, b], own, scale, hub) {
        return net.nodes.some((o, i) => {
            // the busiest may hide the small ones
            if (i === own || late(o) || (hub && o.ties < net.nodes[own].ties)) return false;
            const [x, y] = spot(o);
            const far = wide(o, scale) * 0.8;
            return x + far > l && x - far < r && y + far > t && y - far < b;
        });
    }
    function follow() {
        const scale = zoomed();
        for (const [key, element] of written) {
            const i = +key.slice(1);
            let at = null;
            if (key[0] === 'f') {
                const line = net.ties[i] && way(net.ties[i], scale);
                at = line ? line.at(0.5) : [-999, -999];
            } else {
                const n = net.nodes[i];
                const strong = element.classList.contains('aktiv');
                const span = room(n, strong);
                const [x, y] = corner(n, n.side, span, scale);
                at = strong ? [Math.max(2, Math.min(width - span - 2, x)), Math.max(2, Math.min(height - TALL - 2, y))] : [x, y];
            }
            element.style.transform = `translate(${at[0].toFixed(1)}px, ${at[1].toFixed(1)}px)${key[0] === 'f' ? ' translate(-50%, -50%)' : ''}`;
        }
    }
    function forget() {
        written.clear();
        labels.replaceChildren();
    }

    /* ---------- what the swarm asks ---------- */
    const shape = {
        kind: 'statistik',
        net: true,
        // finished at once
        get ruhig() { return still(); },
        // the hand reads, it does not blow
        get reichweite() { return grabbed?.on ? 1 : 22; },
        get eile() { return grabbed || pointers.size ? 7 : 3; },
        get lebendig() { return !!net?.grainy && (fresh || (!still() && (moving || attention() >= 0 || net.path || net.focus >= 0))); },
        punkte: points,
        malen: paint,
        schritt(dt) {
            if (!net) return;
            clock += dt;
            if (measure()) {
                if (!moved) fit(true);
                checked = 0;
            }
            const steps = Math.max(1, Math.ceil(dt * 60));
            let busy = false;
            for (let k = 0; k < steps; k++) busy = settle(dt / steps);
            if (busy) swarm.wake();
            const now = performance.now();
            if (busy !== moving || now - checked > 220) {
                checked = now;
                names();
            } else if (busy) follow();
            [moving, fresh, dirty] = [busy, dirty || busy, false];
        },
    };

    /* ---------- the hand ---------- */
    function hit(x, y, extra = 8) {
        if (!net) return -1;
        const scale = zoomed();
        let [best, near] = [-1, Infinity];
        net.nodes.forEach((n, i) => {
            if (late(n)) return;
            const [nx, ny] = spot(n);
            const far = Math.hypot(nx - x, ny - y) - wide(n, scale);
            if (far < extra && far < near) [best, near] = [i, far];
        });
        return best;
    }
    const inStage = event => {
        const box = stage.getBoundingClientRect();
        return [event.clientX - box.left, event.clientY - box.top];
    };

    // the page listens to one hidden field
    function tell(word, value = '') {
        const ear = main.querySelector('[data-netz-ruf]');
        if (!ear) return;
        ear.value = `${word} ${value}`;
        ear.dispatchEvent(new Event('change', { bubbles: true }));
    }

    function point(i) {
        if (i === pointed) return;
        pointed = i;
        stage.style.cursor = i >= 0 ? 'pointer' : '';
        checked = 0;
        mark();
        wake();
    }

    // the names beside the net show the same
    function mark() {
        const id = net?.nodes[attention()]?.id;
        for (const row of main.querySelectorAll('[data-knoten]')) row.classList.toggle('aktiv', row.dataset.knoten === id);
    }

    function grab(i) {
        const pull = new Map([[i, 1]]);
        let edge = [i];
        for (const part of PULL) {
            const next = [];
            for (const from of edge) for (const to of net.nodes[from].near) if (!pull.has(to)) {
                pull.set(to, part);
                next.push(to);
            }
            edge = next;
        }
        return { i, pull, on: false, way: [0, 0] };
    }

    on(stage, 'pointerdown', event => {
        if (!net || event.button) return;
        const [x, y] = inStage(event);
        if (!pointers.size) travelled = 0;
        pointers.set(event.pointerId, [x, y]);
        try {
            stage.setPointerCapture(event.pointerId);
        } catch { /* already gone */ }
        [grabbed, rubber] = [null, null];
        if (pointers.size > 1) return;
        const i = hit(x, y, event.pointerType === 'touch' ? 16 : 8);
        if (i < 0) return;
        if (tying) rubber = { i, x, y };
        else grabbed = grab(i);
    });

    on(stage, 'pointermove', event => {
        if (!net) return;
        const [x, y] = inStage(event);
        const from = pointers.get(event.pointerId);
        if (!from) {
            if (event.pointerType !== 'touch') point(hit(x, y));
            return;
        }
        const other = [...pointers].find(([id]) => id !== event.pointerId)?.[1];
        pointers.set(event.pointerId, [x, y]);
        travelled += Math.hypot(x - from[0], y - from[1]);
        if (other) {
            const [before, now] = [Math.hypot(from[0] - other[0], from[1] - other[1]), Math.hypot(x - other[0], y - other[1])];
            if (before) zoom(now / before, (x + other[0]) / 2, (y + other[1]) / 2);
            travelled += 10;
        } else if (rubber) {
            Object.assign(rubber, { x, y });
            point(hit(x, y, 14));
        } else if (grabbed && travelled > 5) {
            const n = net.nodes[grabbed.i];
            const [wx, wy] = back(x, y);
            grabbed.on = true;
            [n.x, n.y, n.vx, n.vy] = [wx, wy, 0, 0];
            grabbed.way = [wx - n.hx, wy - n.hy];
            for (const [i, part] of grabbed.pull) net.nodes[i].off = [grabbed.way[0] * part, grabbed.way[1] * part];
        } else if (!grabbed) {
            view.x += x - from[0];
            view.y += y - from[1];
            goal = { ...view };
            moved = true;
        }
        wake();
    });

    function release(event, done) {
        if (!pointers.delete(event.pointerId) || !net) return;
        const [x, y] = inStage(event);
        const [held, thread] = [grabbed, rubber];
        [grabbed, rubber] = [null, null];
        if (held?.on) {
            const placed = [];
            for (const i of held.pull.keys()) {
                const n = net.nodes[i];
                if (free && done) {
                    [n.hx, n.hy] = [n.hx + n.off[0], n.hy + n.off[1]];
                    placed.push([n.id, Math.round(n.hx), Math.round(n.hy)]);
                }
                n.off = null;
            }
            if (placed.length) tell('platz', JSON.stringify(placed));
        } else if (thread && done && travelled > 5) {
            const to = hit(x, y, 14);
            if (to >= 0 && to !== thread.i) tell('faden', JSON.stringify([net.nodes[thread.i].id, net.nodes[to].id]));
        } else if (done && travelled <= 5 && !pointers.size) {
            const i = hit(x, y, event.pointerType === 'touch' ? 16 : 8);
            tapped = i;
            if (i >= 0 || chosen >= 0) tell('wahl', net.nodes[i]?.id);
            else if (!still()) swarm.stoss(event.clientX, event.clientY);
        }
        if (event.pointerType === 'touch') point(-1);
        wake();
    }
    on(stage, 'pointerup', event => release(event, true));
    on(stage, 'pointercancel', event => release(event, false));
    on(stage, 'pointerleave', event => { if (!pointers.has(event.pointerId)) point(-1); });
    // the first click may have moved the picture
    on(stage, 'dblclick', () => {
        if (net?.nodes[tapped] && !tying) tell('akte', net.nodes[tapped].id);
    });
    on(stage, 'wheel', event => {
        if (!net) return;
        event.preventDefault();
        zoom(Math.exp(-event.deltaY * 0.0015), ...inStage(event));
    }, { passive: false });

    /* ---------- the names beside it ---------- */
    const row = event => event.target.closest?.('[data-knoten]');
    const place = id => net ? net.nodes.findIndex(n => n.id === id) : -1;
    on(main, 'pointerover', event => { if (net && event.pointerType !== 'touch' && row(event)) point(place(row(event).dataset.knoten)); });
    on(main, 'pointerout', event => { if (net && row(event) && !row(event).contains(event.relatedTarget)) point(-1); });
    on(main, 'focusin', event => { if (net && row(event) && event.target.matches(':focus-visible')) point(place(row(event).dataset.knoten)); });
    on(main, 'focusout', event => { if (net && row(event)) point(-1); });

    /* ---------- tools ---------- */
    const TOOLS = {
        passen: () => fit(),
        mitte: () => centre(net.focus, 0.9),
        voll: () => large(!document.documentElement.classList.contains('netz-voll')),
        bild: keep,
    };
    on(root, 'click', event => {
        const tool = event.target.closest?.('[data-netz-tu]')?.dataset.netzTu;
        if (net && tool) TOOLS[tool]?.();
    });
    function large(wanted) {
        document.documentElement.classList.toggle('netz-voll', wanted);
        // the window alone where the browser knows no full screen
        if (wanted) document.documentElement.requestFullscreen?.().catch(() => { /* ignore */ });
        else if (document.fullscreenElement) document.exitFullscreen().catch(() => { /* ignore */ });
        moved = false;
        wake();
    }
    on(document, 'fullscreenchange', () => { if (!document.fullscreenElement) large(false); });
    on(window, 'keydown', event => {
        if (!net || event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return;
        if (document.querySelector('.mud-dialog') || event.target.matches?.('input, textarea, select')) return;
        const by = { '+': 1.3, '-': 1 / 1.3 }[event.key];
        if (by) zoom(by, width / 2, height / 2);
        else if (event.key === '0') fit();
        else if (event.key === 'Escape' && document.documentElement.classList.contains('netz-voll')) large(false);
        else if (event.key === 'Escape' && chosen >= 0) tell('wahl');
        else return;
        event.preventDefault();
    });

    // exactly what is on the stage, on the dark ground
    function keep() {
        const sheet = document.createElement('canvas');
        [sheet.width, sheet.height] = [width * 2, height * 2];
        const g = sheet.getContext('2d');
        g.scale(2, 2);
        g.fillStyle = '#0c0c0d';
        g.fillRect(0, 0, width, height);
        paint(g);
        g.fillStyle = NEAR;
        for (const [x, y, glow, grain] of points()) {
            if (!glow) continue;
            g.globalAlpha = glow;
            g.fillRect(x - grain / 2, y - grain / 2, grain, grain);
        }
        const from = stage.getBoundingClientRect();
        g.textBaseline = 'middle';
        for (const element of written.values()) {
            const { left, top, width: wide, height: tall } = element.getBoundingClientRect();
            const strong = element.classList.contains('aktiv');
            g.globalAlpha = strong ? 1 : 0.72;
            g.fillStyle = strong ? NEAR : '#0c0c0d';
            g.fillRect(left - from.left, top - from.top, wide, tall);
            g.globalAlpha = 1;
            g.fillStyle = strong ? '#0c0c0d' : element.classList.contains('wort') ? '#84848b' : NEAR;
            g.font = `${strong ? 600 : 400} ${FONT}`;
            g.fillText(element.dataset.t, left - from.left + 5.6, top - from.top + tall / 2);
            if (!strong) continue;
            const kind = element.querySelector('small').textContent;
            g.font = `400 ${FONT}`;
            g.fillStyle = '#46464b';
            g.fillText(kind, left - from.left + wide - 5.6 - g.measureText(kind).width, top - from.top + tall / 2);
        }
        const link = document.createElement('a');
        [link.href, link.download] = [sheet.toDataURL('image/png'), 'fib-beziehungsgraph.png'];
        link.click();
    }

    /* ---------- what the page says ---------- */
    function read() {
        const box = main.querySelector('[data-netz]');
        const json = box?.getAttribute('data-netz') ?? '';
        if (json !== source) {
            const before = net && new Map(net.nodes.map(n => [n.id, n]));
            const first = !net;
            [source, net, pointed, chosen, grabbed, rubber] = [json, json ? load(json, before) : null, -1, -1, null, null];
            pointers.clear();
            version++;
            forget();
            measure();
            fit(first);
            if (!net && !json) document.documentElement.classList.remove('netz-voll');
            told = '';
        }
        const state = box?.getAttribute('data-stand') ?? '';
        if (net && state !== told) {
            told = state;
            const { wahl, bis, frei, knuepfen } = JSON.parse(state || '{}');
            const next = place(wahl);
            if (next >= 0 && next !== chosen) {
                const [x, y] = spot(net.nodes[next]);
                if (!moving && (x < 0 || y < 0 || x > width || y > height)) centre(next);
            }
            [chosen, until, free, tying] = [next, bis ?? 0, !!frei, !!knuepfen];
            checked = 0;
            // the foot has grown or shrunk
            if (!moved) fit();
            wake();
        }
        if (net) mark();
        return net ? version : 0;
    }

    return {
        read,
        shape,
        names,
        get there() { return !!net; },
        end() {
            end.abort();
            document.documentElement.classList.remove('netz-voll');
            stage.style.touchAction = '';
        },
    };
}
