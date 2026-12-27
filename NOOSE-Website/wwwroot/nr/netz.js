// The network of the records on the large stage: a layout kept per data, drawn by the swarm, moved and zoomed.
const TAU = Math.PI * 2;
const GOLDEN = 2.399963;
const NODE_LIMIT = 500;
// particles the swarm can spare for nodes and ties
const [NODE_DOTS, TIE_DOTS] = [4500, 2000];
// names beyond this count only for the busiest and the chosen
const NAMED = 40;
const BUSY = 30;
const [LOW, HIGH] = [0.5, 8];

export const home = () => ({ x: 0, y: 0, k: 1 });

// positions in -1..1, the same for the same data
function arrange(nodes, edges) {
    const count = nodes.length;
    nodes.forEach((n, i) => {
        const far = count <= 16 ? 0.2 + i * 0.05 : 0.2 + 0.8 * Math.sqrt(i / count);
        n.x = Math.cos(i * 2.4) * far;
        n.y = Math.sin(i * 2.4) * far;
    });
    // fewer rounds for a large net
    const rounds = count <= 40 ? 400 : Math.max(80, Math.round(48000 / count));
    const push = 0.06 * Math.min(1, 12 / count);
    const [fx, fy] = [new Float64Array(count), new Float64Array(count)];
    for (let round = 0; round < rounds; round++) {
        const heat = 0.03 * (1 - round / rounds);
        for (let i = 0; i < count; i++) [fx[i], fy[i]] = [-nodes[i].x * 0.35, -nodes[i].y * 0.35];
        for (let i = 0; i < count; i++) {
            for (let j = i + 1; j < count; j++) {
                const [dx, dy] = [nodes[i].x - nodes[j].x, nodes[i].y - nodes[j].y];
                const apart = dx * dx + dy * dy || 0.0001;
                const [px, py] = [dx / apart * push, dy / apart * push];
                fx[i] += px;
                fy[i] += py;
                fx[j] -= px;
                fy[j] -= py;
            }
        }
        for (const [a, b] of edges) {
            const [px, py] = [(nodes[b].x - nodes[a].x) * 0.9, (nodes[b].y - nodes[a].y) * 0.9];
            fx[a] += px;
            fy[a] += py;
            fx[b] -= px;
            fy[b] -= py;
        }
        for (let i = 0; i < count; i++) {
            const force = Math.hypot(fx[i], fy[i]) || 1;
            const step = Math.min(force, 1) * heat / force;
            nodes[i].x += fx[i] * step;
            nodes[i].y += fy[i] * step;
        }
    }
    const widest = axis => nodes.reduce((most, n) => Math.max(most, Math.abs(n[axis])), 0) || 1;
    const [mx, my] = [widest('x'), widest('y')];
    for (const n of nodes) [n.x, n.y] = [n.x / mx, n.y / my];
}

/** The graph of a data-netz value; null when there is nothing to draw. */
export function read(json) {
    let data = null;
    try {
        data = JSON.parse(json);
    } catch {
        return null;
    }
    const nodes = (data?.nodes ?? []).slice(0, NODE_LIMIT).map(n => ({ name: String(n.name ?? ''), full: !!n.full, ties: [] }));
    if (!nodes.length) return null;
    const edges = (data.edges ?? []).filter(([a, b]) => a !== b && nodes[a] && nodes[b]);
    for (const [a, b] of edges) {
        nodes[a].ties.push(b);
        nodes[b].ties.push(a);
    }
    arrange(nodes, edges);
    const busiest = nodes.map((_, i) => i).sort((a, b) => nodes[b].ties.length - nodes[a].ties.length).slice(0, BUSY);
    return { nodes, edges, busiest };
}

const spot = (n, w, h, view) => [
    w / 2 + n.x * (w / 2 - Math.min(90, w * 0.12)) * view.k + view.x,
    h / 2 + n.y * (h / 2 - Math.min(60, h * 0.12)) * view.k + view.y,
];
// smaller dots for a crowded net
const radius = (graph, n, view) => Math.max(3, Math.min(34, 8 + n.ties.length * 3.2) * Math.min(1, Math.sqrt(NAMED / graph.nodes.length)))
    * Math.sqrt(Math.min(2, Math.max(1, view.k)));

/** Zooms by a factor, the point under the pointer stays where it is. */
export function zoom(view, factor, px, py, w, h) {
    const k = Math.max(LOW, Math.min(HIGH, view.k * factor));
    const [dx, dy] = [px - w / 2, py - h / 2];
    view.x = dx - (dx - view.x) * k / view.k;
    view.y = dy - (dy - view.y) * k / view.k;
    view.k = k;
}

/** Brings a node that left the picture back into its middle. */
export function reveal(graph, i, view, w, h) {
    const node = graph.nodes[i];
    if (!node) return;
    const [x, y] = spot(node, w, h, view);
    if (x >= 0 && x <= w && y >= 0 && y <= h) return;
    view.x += w / 2 - x;
    view.y += h / 2 - y;
}

/** The shape the swarm draws; the view is read anew on every drawing. */
export function net(graph, chosen, view) {
    const { nodes, edges } = graph;
    const current = nodes[chosen] ? chosen : -1;
    const around = current < 0 ? null : new Set([current, ...nodes[current].ties]);
    let shown = [];
    const shape = {
        kind: 'statistik',
        net: true,
        current: -1,
        punkte(w, h) {
            const out = [];
            const put = (x, y, light, size) => {
                if (x >= 0 && x <= w && y >= 0 && y <= h) out.push([x, y, light, size]);
            };
            // only ties that can be seen share the particles
            const ties = [];
            let total = 0;
            edges.forEach(([a, b], e) => {
                const [[ax, ay], [bx, by]] = [spot(nodes[a], w, h, view), spot(nodes[b], w, h, view)];
                if (Math.max(ax, bx) < 0 || Math.min(ax, bx) > w || Math.max(ay, by) < 0 || Math.min(ay, by) > h) return;
                const long = Math.min(Math.hypot(bx - ax, by - ay), w + h);
                total += long;
                ties.push({ a, b, ax, ay, bx, by, long, bend: (e % 2 ? 1 : -1) * 0.08 });
            });
            const gap = Math.max(3, total / TIE_DOTS);
            for (const { a, b, ax, ay, bx, by, long, bend } of ties) {
                const lit = current < 0 || a === current || b === current;
                const dots = long / gap;
                for (let k = 0; k < dots; k++) {
                    const t = k / dots;
                    const lift = Math.sin(t * Math.PI) * bend;
                    put(ax + (bx - ax) * t - (by - ay) * lift, ay + (by - ay) * t + (bx - ax) * lift,
                        current >= 0 && lit ? 0.9 : lit ? 0.4 : 0.12, current >= 0 && lit ? 1.8 : 1.4);
                }
            }
            const share = Math.max(6, Math.floor(NODE_DOTS / nodes.length));
            nodes.forEach((n, i) => {
                const [x, y] = spot(n, w, h, view);
                const r = radius(graph, n, view);
                const lit = !around || around.has(i);
                const full = n.full || i === current;
                const dots = Math.min(share, Math.round(40 + r * 9));
                for (let k = 0; k < dots; k++) {
                    const far = full ? r * Math.sqrt((k + 0.5) / dots) : r;
                    put(x + Math.cos(k * GOLDEN) * far, y + Math.sin(k * GOLDEN) * far, lit ? 1 : 0.2, 1.7);
                }
            });
            return out;
        },
        // the names in view; call before orte
        namen(w, h) {
            const wanted = nodes.length <= NAMED ? nodes.map((_, i) => i)
                : [...new Set([...graph.busiest, ...(current < 0 ? [] : [current, ...nodes[current].ties.slice(0, BUSY)])])];
            shown = wanted.filter(i => {
                const [x, y] = spot(nodes[i], w, h, view);
                return x >= 0 && x <= w && y >= 0 && y <= h;
            });
            shape.current = shown.indexOf(current);
            return shown.map(i => ({ side: 'u', text: nodes[i].name }));
        },
        orte: (w, h) => shown.map(i => {
            const [x, y] = spot(nodes[i], w, h, view);
            return [x, y + radius(graph, nodes[i], view) - 8];
        }),
        treffer(x, y, w, h) {
            let [best, near] = [-1, Infinity];
            nodes.forEach((n, i) => {
                const [nx, ny] = spot(n, w, h, view);
                const far = Math.hypot(nx - x, ny - y);
                if (far < radius(graph, n, view) + 10 && far < near) [best, near] = [i, far];
            });
            return best;
        },
    };
    return shape;
}
