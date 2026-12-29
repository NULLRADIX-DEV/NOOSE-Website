const TAU = Math.PI * 2;
const GOLDEN = 2.399963;
const LIBRARY = 'lib/vis-network/vis-network.min.js';
const [LOW, HIGH] = [0.04, 5];
const [SMALL, LARGE] = [10, 40];
const KEY_SIZE = 1.8;
const CHOSEN = 1.15;
const PULL = [0.5, 0.18];
const PATIENCE = 5000;
const SIGN = { full: 1, rim: 2, key: 4, focus: 8, old: 16 };
const [TORN, DOUBLED] = [1, 2];
const TEAR = [0.42, 0.58];
const FACE = 'Inter, system-ui, sans-serif';
const [NEAR, VOID, GROUND, MID] = ['#fafafb', '#0c0c0d', '#131315', '#84848b'];

const corners = (count, turn) => angle => {
    const part = TAU / count;
    return Math.cos(part / 2) / Math.cos((((angle - turn) % part) + part) % part - part / 2);
};
const [six, four, three] = [corners(6, Math.PI / 2), corners(4, Math.PI / 4), corners(3, -Math.PI / 2)];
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

const reduced = matchMedia('(prefers-reduced-motion: reduce)');

let loading = null;
function library() {
    if (window.vis?.Network) return Promise.resolve();
    loading ??= new Promise((done, failed) => {
        const script = document.createElement('script');
        script.src = window.nooseAsset(LIBRARY);
        script.onload = done;
        script.onerror = () => {
            loading = null;
            script.remove();
            failed(new Error('vis-network did not load'));
        };
        document.head.append(script);
    });
    return loading;
}

function load(json) {
    let data = null;
    try {
        data = JSON.parse(json);
    } catch {
        return null;
    }
    const nodes = (data?.k ?? []).map(([id, name, line, outline, ties, signs, at, group, photo, x, y]) => ({
        id, name, line, ties, signs, at, group, photo, outline, near: new Set(), rim: OUTLINES[outline] ?? OUTLINES.kreis,
        x: x ?? undefined, y: y ?? undefined, placed: x != null && y != null, long: 0, side: 0,
    }));
    if (!nodes.length) return null;
    const large = nodes.length > 120 || (data.f?.length ?? 0) > 200;
    const pairs = new Map();
    const ties = (data.f ?? []).filter(([a, b]) => nodes[a] && nodes[b]).map(([a, b, kind, quiet, word]) => {
        nodes[a].near.add(b);
        nodes[b].near.add(a);
        const pair = Math.min(a, b) * nodes.length + Math.max(a, b);
        const nth = pairs.get(pair) ?? 0;
        pairs.set(pair, nth + 1);
        const bend = (large ? 0 : 0.07) + 0.11 * Math.ceil(nth / 2);
        return { a, b, kind, quiet: !!quiet, word, bend: (nth % 2 ? -1 : 1) * (a < b ? 1 : -1) * bend };
    });
    const most = Math.max(...nodes.map(n => 1 + n.ties));
    for (const n of nodes) {
        const own = 1 + n.ties;
        n.busy = own > 8 && own > most * 0.35;
        n.told = n.busy || !!(n.signs & SIGN.focus);
        n.value = data.weg ? 1 : n.signs & SIGN.key ? Math.max(own, Math.round(most * KEY_SIZE)) : n.signs & SIGN.focus ? most : own;
    }
    const groups = new Map();
    if (data.gruppen) nodes.forEach((n, i) => groups.set(n.group, [...groups.get(n.group) ?? [], i]));
    return {
        nodes, ties, large, path: !!data.weg, groups: [...groups.values()].filter(g => g.length > 2),
        focus: nodes.findIndex(n => n.signs & SIGN.focus),
    };
}

const PHYSICS = {
    solver: 'forceAtlas2Based',
    forceAtlas2Based: { gravitationalConstant: -75, centralGravity: 0.006, springLength: 150, springConstant: 0.12, damping: 0.5, avoidOverlap: 0.4 },
};
function options(net, motion) {
    return {
        autoResize: true,
        layout: { improvedLayout: !net.large, randomSeed: 7 },
        // the page draws
        nodes: { shape: 'dot', opacity: 0, borderWidth: 0, scaling: { min: SMALL, max: LARGE, label: false }, chosen: false },
        edges: { smooth: false, chosen: false },
        physics: { ...PHYSICS, enabled: motion, stabilization: { enabled: true, iterations: net.nodes.length > 700 ? 220 : net.large ? 400 : 300, updateInterval: net.large ? 10 : 25, fit: false } },
        interaction: { hover: false, keyboard: false, navigationButtons: false, multiselect: false, selectConnectedEdges: false, tooltipDelay: 1e6 },
    };
}

/** The net of the page, arranged by vis-network; the page tells its state in attributes. */
export function network({ root, stage, labels, main, calm, phone }) {
    const end = new AbortController();
    const on = (target, type, handler, options) => target.addEventListener(type, handler, { signal: end.signal, ...options });
    const still = () => calm() || reduced.matches;
    const ruler = document.createElement('canvas').getContext('2d');

    let [source, told, version, net] = ['', '', 0, null];
    let [graph, box, ready] = [null, null, false];
    let [chosen, until, free, tying] = [-1, 0, false, false];
    let [pointed, touched] = [-1, -1];
    let [moved, held, rubber, restless] = [false, null, null, 0];
    let [checked, later, tapped] = [0, 0, -1e4];
    const written = new Map();

    /* ---------- places ---------- */
    let area = [0, 0];
    const measure = () => { area = [stage.offsetWidth, stage.offsetHeight]; };
    const scale = () => graph.getScale();
    const spot = n => {
        const { translation, scale: k } = graph.body.view;
        return [n.body.x * k + translation.x, n.body.y * k + translation.y];
    };
    const least = (n, k) => (n.busy ? 5 : 3.2) * Math.min(1, 0.35 + k * 2.4);
    const wide = n => Math.max(least(n, scale()), (n.body.shape.radius || SMALL) * scale());
    const late = n => until > 0 && n.at > until;
    // chosen record covers this
    const covered = () => phone.matches && !root.hasAttribute('data-voll') ? 0 : main.querySelector('.netz-tafel')?.offsetHeight ?? 0;
    const glide = duration => still() ? false : { duration, easingFunction: 'easeInOutQuad' };

    function fit(duration = 500) {
        if (!ready) return;
        measure();
        const [width, height] = area;
        const [side, top, foot] = phone.matches ? [30, 24, 34] : [70, 30, 34];
        const edge = [Infinity, Infinity, -Infinity, -Infinity];
        for (const n of net.nodes) {
            const { x, y, shape } = n.body;
            const r = shape.radius || SMALL;
            [edge[0], edge[1], edge[2], edge[3]] = [Math.min(edge[0], x - r), Math.min(edge[1], y - r), Math.max(edge[2], x + r), Math.max(edge[3], y + r)];
        }
        const k = Math.max(LOW, Math.min(1, (width - 2 * side) / (edge[2] - edge[0]), (height - top - foot) / (edge[3] - edge[1])));
        go([(edge[0] + edge[2]) / 2, (edge[1] + edge[3]) / 2], k, [0, (top - foot) / 2], duration);
        moved = false;
    }

    function go([x, y], k, [dx, dy] = [0, 0], duration = 400) {
        graph.moveTo({ position: { x, y }, scale: k, offset: { x: dx, y: dy }, animation: duration ? glide(duration) : false });
    }

    function centre(i, k, duration = 400) {
        const n = net?.nodes[i];
        if (!ready || !n) return;
        go([n.body.x, n.body.y], k ?? scale(), [0, -covered() / 2], duration);
        moved = true;
    }

    /** Never closer than its neighbours need. */
    function closeUp(i) {
        const { x, y } = net.nodes[i].body;
        const [width, height] = area;
        const [across, down] = [...net.nodes[i].near].map(k => net.nodes[k].body).reduce(([a, d], b) => [Math.max(a, Math.abs(b.x - x)), Math.max(d, Math.abs(b.y - y))], [1, 1]);
        return Math.max(scale(), Math.min(CHOSEN, (width / 2 - 70) / across, ((height - covered()) / 2 - 40) / down));
    }

    function zoom(factor) {
        if (!ready) return;
        graph.moveTo({ scale: Math.max(LOW, Math.min(HIGH, scale() * factor)), animation: glide(160) });
        moved = true;
    }

    /* ---------- arrangement ---------- */
    function clear() {
        if (graph) graph.destroy();
        box?.remove();
        clearTimeout(later);
        [graph, box, ready, later, held, rubber, restless] = [null, null, false, 0, null, null, 0];
        [pointed, touched, chosen] = [-1, -1, -1];
        stage.style.cursor = '';
        written.clear();
        labels.replaceChildren();
    }

    function build(before) {
        const kept = net.nodes.filter(n => before.has(n.id));
        // small changes stay put
        if (net.path) net.nodes.forEach((n, i) => { [n.x, n.y] = [i * 200, i % 2 * 60]; });
        else if (kept.length >= net.nodes.length * 0.8) kept.filter(n => !n.placed).forEach(n => { [n.x, n.y] = before.get(n.id); });
        const settled = net.nodes.every(n => n.placed);
        box = document.createElement('div');
        box.className = 'netz-flaeche';
        stage.append(box);
        const { DataSet, Network } = window.vis;
        const nodes = new DataSet(net.nodes.map(n => ({ id: n.id, value: n.value, x: n.x, y: n.y, fixed: n.placed })));
        const edges = new DataSet(net.ties.map((tie, i) => ({ id: i, from: net.nodes[tie.a].id, to: net.nodes[tie.b].id })));
        graph = new Network(box, { nodes, edges }, options(net, !settled));
        [net.data, net.links] = [nodes, edges];
        for (const n of net.nodes) n.body = graph.body.nodes[n.id];
        // hits as drawn
        graph.selectionHandler.getNodeAt = (pointer, whole = true) => {
            const i = hit(pointer.x, pointer.y, 8);
            return i < 0 ? undefined : whole ? net.nodes[i].body : net.nodes[i].id;
        };
        graph.on('afterDrawing', draw);
        graph.on('click', ({ pointer }) => pick(hit(pointer.DOM.x, pointer.DOM.y, 12)));
        graph.on('doubleClick', () => { if (net.nodes[touched] && !tying) tell('akte', net.nodes[touched].id); });
        graph.on('zoom', ({ pointer }) => {
            const k = scale();
            if (k < LOW || k > HIGH) graph.moveTo({ scale: Math.max(LOW, Math.min(HIGH, k)) });
            if (pointer) moved = true;
        });
        graph.on('dragStart', grab);
        graph.on('dragging', pull);
        graph.on('dragEnd', () => {
            if (held) restless = performance.now();
            held = null;
        });
        // library moves the view
        graph.on('resize', () => requestAnimationFrame(() => { if (ready && !moved) fit(0); }));
        if (settled) arrive();
        else graph.once('stabilizationIterationsDone', arrive);
    }

    /** Moves records apart until none lies on another or on the name of a busy one. */
    function spread(k) {
        const spots = net.nodes.map(n => ({ n, x: n.body.x, y: n.body.y, r: around(n, Math.max(n.body.shape.radius || SMALL, least(n, k) / k)) + marksOf(n) / k }));
        const signs = spots.filter(({ n }) => n.told).map(at => ({
            at, across: (measured(short(at.n), 600) * letter(at.n, k) / 2 + 5) / k, down: at.r + 2 / k, deep: (letter(at.n, k) * 1.25 + 7) / k,
        }));
        const air = Math.min(16, 5 / k);
        for (let round = 0; round < 60; round++) {
            let calmed = true;
            const cells = new Map();
            const cell = 2 * LARGE + air;
            spots.forEach((p, i) => {
                const key = `${Math.floor(p.x / cell)},${Math.floor(p.y / cell)}`;
                if (!cells.has(key)) cells.set(key, []);
                cells.get(key).push(i);
            });
            spots.forEach((p, i) => {
                const [cx, cy] = [Math.floor(p.x / cell), Math.floor(p.y / cell)];
                for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) for (const j of cells.get(`${cx + dx},${cy + dy}`) ?? []) {
                    if (j <= i) continue;
                    const q = spots[j];
                    const [ax, ay] = [q.x - p.x || 0.1, q.y - p.y];
                    const [far, least] = [Math.hypot(ax, ay), p.r + q.r + air];
                    if (far >= least) continue;
                    calmed = false;
                    const by = (least - far) / far * 0.55;
                    const heavy = p.r * p.r / (p.r * p.r + q.r * q.r);
                    [q.x, q.y, p.x, p.y] = [q.x + ax * by * heavy, q.y + ay * by * heavy, p.x - ax * by * (1 - heavy), p.y - ay * by * (1 - heavy)];
                }
            });
            for (const { at, across, down, deep } of signs) for (const p of spots) {
                const [side, middle] = [across + p.r - Math.abs(p.x - at.x), at.y + down + deep / 2];
                const over = deep / 2 + p.r - Math.abs(p.y - middle);
                if (p === at || side <= 0.5 || over <= 0.5) continue;
                calmed = false;
                if (side < over) p.x += (p.x < at.x ? -side : side);
                else if (p.y < middle && p.y > at.y) p.x += (p.x < at.x ? -1 : 1) * Math.min(side, 12);
                else p.y += p.y < middle ? -over : over;
            }
            if (calmed) break;
        }
        for (const { n, x, y } of spots) if (!n.placed) [n.body.x, n.body.y] = [x, y];
    }

    function arrive() {
        // library emits early
        requestAnimationFrame(() => {
            if (!graph || ready) return;
            net.links.update(net.ties.map((_, i) => ({ id: i, hidden: true })));
            graph.stopSimulation();
            const fixed = net.nodes.filter(n => n.placed);
            if (fixed.length) {
                graph.setOptions({ physics: false });
                net.data.update(fixed.map(n => ({ id: n.id, fixed: false })));
            }
            ready = true;
            fit(0);
            if (!fixed.length) {
                spread(Math.max(scale(), 0.26));
                fit(0);
            }
            motion();
            hide();
            box.classList.add('da');
            graph.redraw();
        });
    }

    function motion() {
        if (!ready) return;
        if (free) graph.setOptions({ physics: false });
        else if (!graph.physics.physicsEnabled) {
            graph.setOptions({ physics: { ...PHYSICS, enabled: true, stabilization: false } });
            graph.startSimulation();
            restless = performance.now();
        }
    }

    function hide() {
        const changed = net.nodes.filter(n => !!n.body.options.hidden !== late(n)).map(n => ({ id: n.id, hidden: late(n) }));
        if (!changed.length) return;
        net.data.update(changed);
        graph.stopSimulation();
    }

    /* ---------- free arranging pulls neighbours by hand ---------- */
    function grab({ nodes, pointer }) {
        const i = net.nodes.findIndex(n => n.id === nodes[0]);
        held = i < 0 ? null : { i, from: pointer.canvas, pull: [] };
        moved = true;
        if (!held || !free) return;
        const seen = new Set([i]);
        let edge = [i];
        for (const part of PULL) {
            edge = edge.flatMap(from => [...net.nodes[from].near].filter(to => !seen.has(to) && seen.add(to)));
            for (const to of edge) held.pull.push([net.nodes[to].body, part, net.nodes[to].body.x, net.nodes[to].body.y]);
        }
    }
    function pull({ pointer }) {
        if (!held?.pull.length) return;
        const [dx, dy] = [pointer.canvas.x - held.from.x, pointer.canvas.y - held.from.y];
        for (const [body, part, x, y] of held.pull) [body.x, body.y] = [x + dx * part, y + dy * part];
    }

    /* ---------- drawing ---------- */
    const attention = () => pointed >= 0 ? pointed : chosen;
    const lit = (tie, at) => tie.a === at || tie.b === at;

    function draw(g) {
        if (!ready) return;
        measure();
        const now = performance.now();
        // never drifts on
        if (!held && !graph.physics.stabilized && graph.physics.physicsEnabled) {
            restless ||= now;
            if (now - restless > PATIENCE) graph.stopSimulation();
        } else restless = 0;
        const { pixelRatio } = graph.canvas;
        g.save();
        g.setTransform(pixelRatio, 0, 0, pixelRatio, 0, 0);
        if (now - checked > 160) names();
        else {
            follow();
            later ||= setTimeout(refresh, 170);
        }
        paint(g);
        g.restore();
    }

    function way(tie) {
        const [from, to] = [net.nodes[tie.a], net.nodes[tie.b]];
        if (late(from) || late(to)) return null;
        const [[ax, ay], [bx, by], [width, height]] = [spot(from), spot(to), area];
        if (Math.max(ax, bx) < 0 || Math.min(ax, bx) > width || Math.max(ay, by) < 0 || Math.min(ay, by) > height) return null;
        const [dx, dy] = [bx - ax, by - ay];
        const long = Math.hypot(dx, dy) || 1;
        const [start, stop] = [(wide(from) + 3) / long, 1 - (wide(to) + 3) / long];
        if (stop <= start) return null;
        const lift = 4 * tie.bend;
        return {
            long, start, stop,
            at(t, aside = 0) {
                const up = lift * t * (1 - t) + aside / long;
                return [ax + dx * t - dy * up, ay + dy * t + dx * up];
            },
        };
    }

    function trace(g, line, tie) {
        const spread = net.large ? 1.5 : 2.4;
        const pieces = tie.kind === TORN ? [[line.start, TEAR[0]], [TEAR[1], line.stop]] : [[line.start, line.stop]];
        for (const aside of tie.kind === DOUBLED ? [-spread, spread] : [0]) for (const [from, to] of pieces) {
            if (to <= from) continue;
            const [[ax, ay], [mx, my], [bx, by]] = [line.at(from, aside), line.at((from + to) / 2, aside), line.at(to, aside)];
            g.moveTo(ax, ay);
            if (!tie.bend) g.lineTo(bx, by);
            else g.quadraticCurveTo(2 * mx - (ax + bx) / 2, 2 * my - (ay + by) / 2, bx, by);
            if (tie.kind !== TORN || line.long < 60) continue;
            const tear = from === line.start ? to : from;
            g.moveTo(...line.at(tear, -6));
            g.lineTo(...line.at(tear, 6));
        }
    }

    function threads(g, at) {
        const k = scale();
        const faint = net.large ? 0.2 + 0.2 * Math.min(1, k) : 0.62;
        const styles = {
            quiet: [faint * 0.85, 1.1, [1.1, 3.4]], plain: [faint, 1.1, [1.4, 2.6]], kind: [Math.min(0.9, faint * 1.7), 1.4, [1.6, 1.8]], lit: [0.95, 1.6, [1.6, 1.4]],
        };
        const stacks = { quiet: [], plain: [], kind: [], lit: [] };
        for (const tie of net.ties) stacks[lit(tie, at) || net.path || tie === edged ? 'lit' : tie.kind ? 'kind' : tie.quiet ? 'quiet' : 'plain'].push(tie);
        for (const [key, stack] of Object.entries(stacks)) {
            if (!stack.length) continue;
            const [alpha, thick, grain] = styles[key];
            [g.globalAlpha, g.lineWidth] = [alpha, thick];
            g.setLineDash(grain);
            g.beginPath();
            for (const tie of stack) {
                const line = way(tie);
                if (line) trace(g, line, tie);
            }
            g.stroke();
        }
        g.setLineDash([]);
    }

    function shell(g, x, y, r, outline) {
        if (outline === 'blatt') return g.rect(x - r * 0.78, y - r * 1.1, r * 1.56, r * 2.2);
        const [count, turn, far] = TURNS[outline] ?? [];
        if (!count) {
            g.moveTo(x + r, y);
            return g.arc(x, y, r, 0, TAU);
        }
        for (let k = 0; k < count; k++) {
            const angle = turn + k * TAU / count;
            g[k ? 'lineTo' : 'moveTo'](x + Math.cos(angle) * r * far, y + Math.sin(angle) * r * far);
        }
        g.closePath();
    }

    function records(g, at) {
        const [width, height] = area;
        const seen = [];
        // far off, names win
        const over = scale() < 0.5 ? [...written.values()].flatMap(([, what]) => what?.[4] ? [what.box] : []) : [];
        g.beginPath();
        for (const [i, n] of net.nodes.entries()) {
            if (late(n)) continue;
            const [[x, y], r] = [spot(n), wide(n)];
            const far = r * 1.5 + 30;
            if (x < -far || y < -far || x > width + far || y > height + far) continue;
            if (!n.told && over.some(([l, t, w, h]) => x > l && x < l + w && y > t && y < t + h)) continue;
            seen.push([n, x, y, r, i === at]);
            shell(g, x, y, r + 1.5, n.outline);
        }
        g.globalAlpha = 1;
        g.fillStyle = GROUND;
        g.fill();
        for (const [n, x, y, r] of seen) if (n.photo && r >= 13) portrait(g, n, x, y, r - 3);

        // one fill per brightness
        const grains = new Map();
        const put = (x, y, light, grain = 1.6) => {
            const key = Math.round(light * 10);
            if (!grains.has(key)) grains.set(key, []);
            grains.get(key).push(x - grain / 2, y - grain / 2, grain);
        };
        const lines = new Map();
        for (const [n, x, y, r, strong] of seen) {
            const old = n.signs & SIGN.old;
            const light = old && !strong ? 0.4 : strong ? 1 : 0.9;
            const full = n.signs & SIGN.full;
            if (r < 8) {
                const key = `${Math.round(light * 10)}|${full || strong ? 1 : 0}`;
                if (!lines.has(key)) lines.set(key, []);
                lines.get(key).push([n, x, y, r]);
            } else {
                const count = Math.round(TAU * r * 1.1 / 2.7);
                for (let k = 0; k < count; k++) {
                    const angle = k * TAU / count;
                    if (old && Math.floor(k / 4) % 2) continue;
                    const far = r * n.rim(angle);
                    put(x + Math.cos(angle) * far, y + Math.sin(angle) * far, light, strong ? 2.2 : 1.7);
                }
                const inside = n.face && r >= 13 ? 0 : Math.round(r * r * (full ? 0.55 : 0.12));
                for (let k = 0; k < inside; k++) {
                    const angle = k * GOLDEN;
                    const far = (r - 3) * n.rim(angle) * Math.sqrt((k + 0.5) / inside);
                    put(x + Math.cos(angle) * far, y + Math.sin(angle) * far, full ? light : light * (strong ? 0.6 : 0.32), full ? 1.7 : 1.3);
                }
            }
            if (n.signs & SIGN.rim) ring(put, n, x, y, r + Math.max(3, Math.min(5, r * 0.4)), light);
            const beam = Math.max(0.6, Math.min(1, r / 24));
            if (n.signs & SIGN.key) for (let k = 0; k < 64; k++) {
                const [angle, far] = [Math.floor(k / 4) * TAU / 16, r * 1.12 + (6 + (k % 4) * 3) * beam];
                put(x + Math.cos(angle) * far, y + Math.sin(angle) * far, light * (1 - (k % 4) * 0.2));
            }
            if (n.signs & SIGN.focus) for (const [far, grain] of [[r * 1.12 + 9, 2], [r * 1.12 + 14, 1.4]]) {
                const reach = far + (n.signs & SIGN.key ? 16 * beam : 0);
                const count = Math.round(TAU * reach / 6);
                for (let k = 0; k < count; k++) put(x + Math.cos(k * TAU / count) * reach, y + Math.sin(k * TAU / count) * reach, light, grain);
            }
        }
        g.fillStyle = g.strokeStyle = NEAR;
        g.lineWidth = 1.3;
        for (const [key, stack] of lines) {
            const [light, full] = key.split('|').map(Number);
            g.globalAlpha = light / 10;
            g.beginPath();
            for (const [n, x, y, r] of stack) shell(g, x, y, r, n.outline);
            if (full) g.fill();
            g.stroke();
        }
        for (const [light, list] of grains) {
            g.globalAlpha = Math.min(1, light / 10);
            g.beginPath();
            for (let k = 0; k < list.length; k += 3) g.rect(list[k], list[k + 1], list[k + 2], list[k + 2]);
            g.fill();
        }
    }
    function ring(put, n, x, y, r, light) {
        const count = Math.round(TAU * r * 1.1 / 3.4);
        for (let k = 0; k < count; k++) {
            const [angle, far] = [k * TAU / count, r * n.rim(k * TAU / count)];
            put(x + Math.cos(angle) * far, y + Math.sin(angle) * far, light, 1.5);
        }
    }

    function portrait(g, n, x, y, r) {
        if (n.face === undefined) {
            n.face = null;
            const image = new Image();
            image.onload = () => {
                const face = document.createElement('canvas');
                face.width = face.height = 128;
                const f = face.getContext('2d');
                const cut = Math.min(image.width, image.height);
                f.arc(64, 64, 64, 0, TAU);
                f.clip();
                f.drawImage(image, (image.width - cut) / 2, (image.height - cut) / 4, cut, cut, 0, 0, 128, 128);
                f.globalCompositeOperation = 'saturation';
                f.fillStyle = VOID;
                f.fillRect(0, 0, 128, 128);
                n.face = face;
                refresh();
            };
            image.src = `${n.photo}?w=128`;
        }
        if (!n.face) return;
        g.globalAlpha = n.signs & SIGN.old ? 0.45 : 1;
        g.drawImage(n.face, x - r, y - r, 2 * r, 2 * r);
    }

    function halo(g, group) {
        const members = group.map(i => net.nodes[i]).filter(n => !late(n)).map(n => [n, ...spot(n)]);
        if (members.length < 3) return;
        const middle = k => members.map(m => m[k]).sort((a, b) => a - b)[members.length >> 1];
        const [mx, my] = [middle(1), middle(2)];
        const ways = members.map(([, x, y]) => Math.hypot(x - mx, y - my));
        const reach = 2.2 * [...ways].sort((a, b) => a - b)[members.length >> 1] + 1;
        // strays stay outside
        const round = members.filter((_, k) => ways[k] <= reach).flatMap(([n, x, y]) => {
            const far = wide(n) + 12;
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
        g.globalAlpha = 0.035;
        g.fill();
        [g.globalAlpha, g.lineWidth] = [0.5, 1.2];
        g.setLineDash([1.2, 5]);
        g.stroke();
        g.setLineDash([]);
    }

    function paint(g) {
        const at = attention();
        g.strokeStyle = g.fillStyle = NEAR;
        threads(g, at);
        g.globalCompositeOperation = 'destination-out';
        g.globalAlpha = 1;
        g.beginPath();
        for (const [, what] of written.values()) if (what?.box) g.roundRect(what.box[0], what.box[1], what.box[2], what.box[3], 6);
        g.fill();
        g.globalCompositeOperation = 'source-over';
        for (const group of net.groups) halo(g, group);
        if (rubber) {
            [g.globalAlpha, g.lineWidth, g.strokeStyle] = [0.95, 1.8, NEAR];
            g.setLineDash([1.8, 4]);
            g.beginPath();
            g.moveTo(...spot(net.nodes[rubber.i]));
            g.lineTo(rubber.x, rubber.y);
            g.stroke();
            g.setLineDash([]);
        }
        records(g, at);
    }

    /* ---------- names ---------- */
    const short = n => {
        if (n.name.length <= 28) return n.name;
        const gap = n.name.lastIndexOf(' ', 27);
        return `${n.name.slice(0, gap > 12 ? gap : 27).trimEnd()}…`;
    };
    // as large as before
    const letter = (n, k = scale()) => {
        const share = ((n.body.shape.radius || SMALL) - SMALL) / (LARGE - SMALL);
        return Math.round(Math.max(!n.told ? 12.5 : k < 0.2 ? 13 : 15, Math.min(26, (13 + 10 * share) * k)) * 2) / 2;
    };
    const measured = (text, weight) => {
        ruler.font = `${weight} 100px ${FACE}`;
        return ruler.measureText(text).width / 100;
    };
    const around = (n, r) => n.outline === 'dreieck' ? r * 0.8 : n.outline === 'blatt' || n.outline === 'eck' ? r * 1.12 : r;
    const marksOf = n => n.signs & SIGN.focus ? (n.signs & SIGN.key ? 32 : 17) : n.signs & SIGN.key ? 16 : n.signs & SIGN.rim ? 6 : 0;
    function corner(n, side, wideText, tall) {
        const [[x, y], r] = [spot(n), around(n, wide(n)) + marksOf(n) + 4];
        const slant = r * 0.72;
        return [
            [x - wideText / 2, y + r], [x - wideText / 2, y - r - tall], [x + r + 2, y - tall / 2], [x - r - 2 - wideText, y - tall / 2],
            [x + slant, y + slant - 2], [x - slant - wideText, y + slant - 2], [x + slant, y - slant - tall + 2], [x - slant - wideText, y - slant - tall + 2],
        ][side];
    }

    function names() {
        clearTimeout(later);
        [checked, later] = [performance.now(), 0];
        if (!ready) return;
        const [[width, height], at, k] = [area, attention(), scale()];
        const near = at < 0 ? new Set() : net.nodes[at].near;
        const floor = height - 2 - covered();
        const inside = ([l, t, r, b]) => l >= 2 && r <= width - 2 && t >= 2 && b <= floor;
        const cells = new Map();
        const bodies = [];
        net.nodes.forEach((n, i) => {
            if (late(n)) return;
            const [[x, y], r] = [spot(n), wide(n) + marksOf(n)];
            if (x < 0 || y < 0 || x > width || y > height) return;
            bodies.push(i);
            const far = around(n, r);
            for (let cx = Math.floor((x - far) / 64); cx <= (x + far) / 64; cx++) for (let cy = Math.floor((y - far) / 64); cy <= (y + far) / 64; cy++) {
                const cell = cx * 4096 + cy;
                if (!cells.has(cell)) cells.set(cell, []);
                cells.get(cell).push([i, x, y, far, n.told]);
            }
        });
        const blocked = ([l, t, r, b], own, clear = 0, last = false) => {
            for (let cx = Math.floor(l / 64); cx <= r / 64; cx++) for (let cy = Math.floor(t / 64); cy <= b / 64; cy++)
                for (const [i, x, y, far, told] of cells.get(cx * 4096 + cy) ?? [])
                    if (i !== own && (told || !last) && x + far > l - clear && x - far < r + clear && y + far > t - clear && y - far < b + clear) return true;
            return false;
        };
        const kept = [];
        const crossed = (a, air) => kept.some(b => a[0] - air < b[2] && b[0] < a[2] + air && a[1] - air / 3 < b[3] && b[1] < a[3] + air / 3);
        const wanted = new Map();

        const strong = net.nodes[at];
        if (strong && !late(strong)) {
            const element = write(`k${at}`, 'lab knoten aktiv', strong.name, strong.line);
            element.style.fontSize = `${Math.max(16, letter(strong))}px`;
            wanted.set(`k${at}`, [strong, element.offsetWidth, element.offsetHeight, 0]);
            const [x, y] = bounded(corner(strong, 0, element.offsetWidth, element.offsetHeight), element.offsetWidth, element.offsetHeight);
            kept.push([x, y, x + element.offsetWidth, y + element.offsetHeight]);
        }

        const rank = i => (net.nodes[i].signs & SIGN.focus ? 1e6 : 0) + (net.path ? 1e5 : 0) + (near.has(i) ? 1e4 : 0) + net.nodes[i].value;
        const most = phone.matches ? 45 : 150;
        const air = k < 0.5 ? 12 : 4;
        for (const i of bodies.sort((a, b) => rank(b) - rank(a) || a - b)) {
            if (wanted.size >= most) break;
            if (i === at) continue;
            const n = net.nodes[i];
            const px = letter(n);
            const [long, tall] = [(n.long ||= measured(short(n), n.told ? 600 : 500)) * px + 4, px * 1.25];
            const sides = new Set([n.side, 0, 1, 2, 3, 4, 5, 6, 7]);
            const clear = n.told || near.has(i) ? 0 : k < 0.5 ? 5 : 1;
            // busy names always stand
            for (const [side, last] of [...[...sides].map(s => [s, false]), ...(n.told && k < 0.5 ? [...sides].map(s => [s, true]) : [])]) {
                const [x, y] = corner(n, side, long, tall);
                const box = [x, y, x + long, y + tall];
                if (!inside(box) || crossed(box, last || near.has(i) ? 4 : air) || blocked(box, i, clear, last)) continue;
                n.side = side;
                kept.push(box);
                write(`k${i}`, `lab knoten${near.has(i) ? ' nah' : ''}${n.told ? ' haupt' : net.large ? ' blass' : ''}`, short(n)).style.fontSize = `${px}px`;
                wanted.set(`k${i}`, [n, long, tall, side, last]);
                break;
            }
        }
        for (const [e, tie] of net.ties.entries()) {
            const loud = net.path || tie === edged || (lit(tie, at) && (!net.large || near.size <= 12));
            if (!tie.word || (!loud && (k < 0.7 || (net.large && tie.quiet))) || wanted.size > most * 1.5) continue;
            const line = way(tie);
            const long = line && (tie.long ||= measured(tie.word, 400)) * 12 + 8;
            if (!line || line.long * (line.stop - line.start) < long + 16) continue;
            const [x, y] = line.at(0.5);
            const box = [x - long / 2, y - 8, x + long / 2, y + 8];
            if (!inside(box) || crossed(box, 3) || blocked(box, -1)) continue;
            kept.push(box);
            write(`f${e}`, 'lab wort', tie.word);
            wanted.set(`f${e}`, [tie, long, 16]);
        }
        for (const [key, [element]] of written) if (!wanted.has(key)) {
            element.remove();
            written.delete(key);
        }
        for (const [key, what] of wanted) written.get(key)[1] = what;
        follow();
    }

    function write(key, kind, text, line = '') {
        let element = written.get(key)?.[0];
        if (!element) {
            element = document.createElement('span');
            written.set(key, [element, null]);
            labels.append(element);
        }
        if (element.className === kind && element.dataset.t === text) return element;
        [element.className, element.dataset.t, element.textContent] = [kind, text, text];
        if (line) {
            const small = document.createElement('small');
            small.textContent = line;
            element.append(small);
        }
        return element;
    }
    const bounded = ([x, y], long, tall) => {
        const [width, height] = area;
        return [Math.max(2, Math.min(width - long - 2, x)), Math.max(2, Math.min(height - tall - 2, y))];
    };
    function follow() {
        for (const [key, [element, what]] of written) {
            if (!what) continue;
            const [of, long, tall, side] = what;
            let at = [-999, -999];
            if (key[0] === 'f') {
                const line = way(of);
                if (line) at = [line.at(0.5)[0] - long / 2, line.at(0.5)[1] - tall / 2];
            } else at = element.classList.contains('aktiv') ? bounded(corner(of, 0, long, tall), long, tall) : corner(of, side, long, tall);
            what.box = [at[0] - 2, at[1], long + 4, tall];
            element.style.transform = `translate(${at[0].toFixed(1)}px, ${at[1].toFixed(1)}px)`;
        }
    }

    /* ---------- the hand ---------- */
    let edged = null;
    function hit(x, y, extra) {
        if (!ready) return -1;
        let [best, least] = [-1, Infinity];
        net.nodes.forEach((n, i) => {
            if (late(n)) return;
            const [nx, ny] = spot(n);
            const far = Math.hypot(nx - x, ny - y) - wide(n);
            if (far < extra && far < least) [best, least] = [i, far];
        });
        return best;
    }
    function threadAt(x, y) {
        let [best, least] = [null, 6];
        for (const tie of net.ties) {
            const line = way(tie);
            if (!line) continue;
            for (let k = 0; k < (tie.bend ? 8 : 1); k++) {
                const count = tie.bend ? 8 : 1;
                const [[ax, ay], [bx, by]] = [line.at(k / count), line.at((k + 1) / count)];
                const [dx, dy] = [bx - ax, by - ay];
                const t = Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy || 1)));
                const far = Math.hypot(ax + dx * t - x, ay + dy * t - y);
                if (far < least) [best, least] = [tie, far];
            }
        }
        return best;
    }
    const inStage = event => {
        const { left, top } = stage.getBoundingClientRect();
        return [event.clientX - left, event.clientY - top];
    };

    // bridge to Blazor
    function tell(word, value = '') {
        const ear = main.querySelector('[data-netz-ruf]');
        if (!ear) return;
        ear.value = `${word} ${value}`;
        ear.dispatchEvent(new Event('change', { bubbles: true }));
    }

    function pick(i) {
        const now = performance.now();
        // second of two
        if (now - tapped < 350) return;
        [touched, tapped] = [i, now];
        if (i >= 0 || chosen >= 0) tell('wahl', net.nodes[i]?.id);
    }

    function point(i, tie = null) {
        if (i === pointed && tie === edged) return;
        [pointed, edged] = [i, tie];
        stage.style.cursor = i >= 0 ? 'pointer' : '';
        mark();
        refresh();
    }
    function refresh() {
        checked = 0;
        // once per frame
        if (ready) graph.body.emitter.emit('_requestRedraw');
    }
    function mark() {
        const id = net?.nodes[attention()]?.id;
        for (const row of main.querySelectorAll('[data-knoten]')) row.classList.toggle('aktiv', row.dataset.knoten === id);
    }

    on(stage, 'pointermove', event => {
        if (!ready || event.pointerType === 'touch' || held) return;
        const [x, y] = inStage(event);
        const i = hit(x, y, rubber ? 14 : 8);
        point(i, i < 0 && !event.buttons ? threadAt(x, y) : null);
    });
    on(stage, 'pointerleave', () => point(-1));

    // threads start here
    on(stage, 'pointerdown', event => {
        if (!ready || !tying || event.button) return;
        const [x, y] = inStage(event);
        const i = hit(x, y, event.pointerType === 'touch' ? 16 : 8);
        if (i < 0) return;
        event.stopPropagation();
        try {
            stage.setPointerCapture(event.pointerId);
        } catch { /* already gone */ }
        rubber = { i, x, y, from: [x, y], id: event.pointerId };
        refresh();
    }, { capture: true });
    on(stage, 'pointermove', event => {
        if (event.pointerId !== rubber?.id) return;
        event.stopPropagation();
        [rubber.x, rubber.y] = inStage(event);
        point(hit(rubber.x, rubber.y, 14));
        refresh();
    }, { capture: true });
    for (const type of ['pointerup', 'pointercancel']) on(stage, type, event => {
        if (event.pointerId !== rubber?.id) return;
        event.stopPropagation();
        const { i, x, y, from } = rubber;
        rubber = null;
        const to = hit(x, y, 14);
        if (type === 'pointerup' && Math.hypot(x - from[0], y - from[1]) <= 5) tell('wahl', net.nodes[i].id);
        else if (type === 'pointerup' && to >= 0 && to !== i) tell('faden', JSON.stringify([net.nodes[i].id, net.nodes[to].id]));
        refresh();
    }, { capture: true });

    /* ---------- names beside it ---------- */
    const row = event => event.target.closest?.('[data-knoten]');
    const place = id => net ? net.nodes.findIndex(n => n.id === id) : -1;
    on(main, 'pointerover', event => { if (net && event.pointerType !== 'touch' && row(event)) point(place(row(event).dataset.knoten)); });
    on(main, 'pointerout', event => { if (net && row(event) && !row(event).contains(event.relatedTarget)) point(-1); });
    on(main, 'focusin', event => { if (net && row(event) && event.target.matches(':focus-visible')) point(place(row(event).dataset.knoten)); });
    on(main, 'focusout', event => { if (net && row(event)) point(-1); });

    /* ---------- tools ---------- */
    const TOOLS = {
        passen: () => fit(),
        mitte: () => centre(net.focus, Math.max(scale(), 0.9), 500),
        naeher: () => zoom(1.3),
        weiter: () => zoom(1 / 1.3),
        voll: () => large(!root.hasAttribute('data-voll')),
        bild: keep,
        merken: () => tell('merken', JSON.stringify(Object.fromEntries(net.nodes.map(n => [n.id, { x: Math.round(n.body.x), y: Math.round(n.body.y) }])))),
    };
    on(root, 'click', event => {
        const tool = event.target.closest?.('[data-netz-tu]')?.dataset.netzTu;
        if (ready && tool) TOOLS[tool]?.();
    });
    function large(wanted) {
        root.toggleAttribute('data-voll', wanted);
        if (wanted) document.documentElement.requestFullscreen?.().catch(() => { /* ignore */ });
        else if (document.fullscreenElement) document.exitFullscreen().catch(() => { /* ignore */ });
        moved = false;
    }
    on(document, 'fullscreenchange', () => { if (!document.fullscreenElement) large(false); });
    on(window, 'keydown', event => {
        if (!ready || event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return;
        if (document.querySelector('.mud-dialog') || event.target.matches?.('input, textarea, select')) return;
        const by = { '+': 1.3, '-': 1 / 1.3 }[event.key];
        if (by) zoom(by);
        else if (event.key === '0') fit();
        else if (event.key === 'Escape' && root.hasAttribute('data-voll')) large(false);
        else if (event.key === 'Escape' && chosen >= 0) tell('wahl');
        else return;
        event.preventDefault();
    });

    function keep() {
        const [width, height] = area;
        const sheet = document.createElement('canvas');
        [sheet.width, sheet.height] = [width * 2, height * 2];
        const g = sheet.getContext('2d');
        g.scale(2, 2);
        paint(g);
        g.globalCompositeOperation = 'destination-over';
        g.fillStyle = VOID;
        g.globalAlpha = 1;
        g.fillRect(0, 0, width, height);
        g.globalCompositeOperation = 'source-over';
        const from = stage.getBoundingClientRect();
        [g.globalAlpha, g.textBaseline, g.lineJoin, g.strokeStyle] = [1, 'top', 'round', VOID];
        const say = (text, font, colour, x, y) => {
            [g.font, g.fillStyle, g.lineWidth] = [font, colour, 4];
            g.strokeText(text, x, y);
            g.fillText(text, x, y);
        };
        for (const [element] of written.values()) {
            const { left, top } = element.getBoundingClientRect();
            const { fontSize, fontWeight, color, paddingLeft } = getComputedStyle(element);
            const [x, y] = [left - from.left + parseFloat(paddingLeft), top - from.top + 2];
            say(element.dataset.t, `${fontWeight} ${fontSize} ${FACE}`, color, x, y);
            const small = element.querySelector('small');
            if (small) say(small.textContent, `400 13px ${FACE}`, MID, x, y + parseFloat(fontSize) * 1.25);
        }
        const link = document.createElement('a');
        [link.href, link.download] = [sheet.toDataURL('image/png'), 'fib-beziehungsgraph.png'];
        link.click();
    }

    /* ---------- page state ---------- */
    function read() {
        const page = main.querySelector('[data-netz]');
        const json = page?.getAttribute('data-netz') ?? '';
        if (json !== source) {
            const before = new Map(ready ? net.nodes.map(n => [n.id, [n.body.x, n.body.y]]) : []);
            clear();
            [source, net, told] = [json, json ? load(json) : null, ''];
            const mine = ++version;
            if (!net && !json && root.hasAttribute('data-voll')) large(false);
            // widths need the font
            const font = document.fonts.load(`500 14px ${FACE}`).catch(() => { /* ignore */ });
            if (net) Promise.all([library(), font]).then(() => {
                if (mine !== version || end.signal.aborted) return;
                build(before);
            }).catch(() => { if (mine === version) tell('fehlt'); });
        }
        const state = page?.getAttribute('data-stand') ?? '';
        if (net && state !== told) {
            told = state;
            const { wahl, bis, frei, knuepfen } = JSON.parse(state || '{}');
            const next = place(wahl);
            if (next >= 0 && next !== chosen && !knuepfen) centre(next, ready ? closeUp(next) : CHOSEN);
            const loosened = !!frei !== free;
            [chosen, until, free, tying] = [next, bis ?? 0, !!frei, !!knuepfen];
            if (ready) {
                if (loosened) motion();
                hide();
            }
            refresh();
        }
        if (net) mark();
        return net ? version : 0;
    }

    return {
        read,
        // particles step back
        shape: { kind: 'statistik', net: true, reichweite: 1, punkte: (w, h) => Array.from({ length: 7200 }, () => [w * Math.random(), h * Math.random(), 0]) },
        get there() { return !!net; },
        end() {
            end.abort();
            clear();
            if (root.hasAttribute('data-voll')) large(false);
            stage.style.touchAction = '';
        },
    };
}
