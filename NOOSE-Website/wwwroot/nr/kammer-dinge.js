// The things of the evidence room, made of dots: every kind is a small body one can walk around.
// A body lies between -0.5 and 0.5; its dots are mixed, so any first part of them is a rougher one.
const TAU = Math.PI * 2;
export const DOTS = 1800;

// same body every time
export function seeded(a) {
    return () => {
        a = a + 0x6D2B79F5 | 0;
        let t = Math.imul(a ^ a >>> 15, 1 | a);
        t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
        return ((t ^ t >>> 14) >>> 0) / 4294967296;
    };
}

function inside(path, x, y) {
    let odd = false;
    for (let i = 0, j = path.length - 1; i < path.length; j = i++) {
        const [[ax, ay], [bx, by]] = [path[i], path[j]];
        if (ay > y !== by > y && x < (bx - ax) * (y - ay) / (by - ay) + ax) odd = !odd;
    }
    return odd;
}

/** Collects the dots of one body; weights share them out. */
function body(seed) {
    const r = seeded(seed);
    const parts = [];
    const part = (weight, dot) => parts.push([weight, dot]);
    // an even walk along a line
    const walk = points => {
        const ways = [0];
        for (let i = 1; i < points.length; i++) ways.push(ways[i - 1] + Math.hypot(...points[i].map((v, k) => v - points[i - 1][k])));
        const long = ways.at(-1);
        return [long, t => {
            const at = t * long;
            let i = 1;
            while (i < ways.length - 1 && ways[i] < at) i++;
            const share = (at - ways[i - 1]) / (ways[i] - ways[i - 1] || 1);
            return points[i].map((v, k) => points[i - 1][k] + (v - points[i - 1][k]) * share);
        }];
    };
    const self = {
        r,
        line(points, light = 1, weight = 1) {
            const [long, at] = walk(points);
            part(long * weight, () => [...at(r()), light]);
            return self;
        },
        ring(cx, cy, cz, radius, light = 1, axis = 'y', weight = 1) {
            part(TAU * radius * weight, () => {
                const a = r() * TAU;
                const [u, v] = [Math.cos(a) * radius, Math.sin(a) * radius];
                return axis === 'y' ? [cx + u, cy, cz + v, light] : axis === 'z' ? [cx + u, cy + v, cz, light] : [cx, cy + u, cz + v, light];
            });
            return self;
        },
        // a flat shape with a front, a back and a rim
        plate(path, depth, { face = 0.3, dense = 1, z = 0 } = {}) {
            const closed = [...path, path[0]];
            const [long, at] = walk(closed);
            for (const side of [0.5, -0.5]) part(long * 1.5, () => [...at(r()), z + side * depth, 1]);
            part(long * 0.45, () => [...at(r()), z + (r() - 0.5) * depth, 0.55]);
            const [xs, ys] = [path.map(p => p[0]), path.map(p => p[1])];
            const [l, b, w, h] = [Math.min(...xs), Math.min(...ys), Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys)];
            part(Math.sqrt(w * h) * 2.4 * dense, () => {
                for (let k = 0; k < 40; k++) {
                    const [x, y] = [l + r() * w, b + r() * h];
                    if (inside(path, x, y)) return [x, y, z + (r() < 0.5 ? 0.5 : -0.5) * depth, face];
                }
                return [...at(r()), z, face];
            });
            return self;
        },
        // turned on a lathe: [radius, height] from the bottom up
        lathe(profile, light = 0.5) {
            const [long, at] = walk(profile);
            part(long * 4.5, () => {
                const [radius, y] = at(r());
                const a = r() * TAU;
                return [Math.cos(a) * radius, y, Math.sin(a) * radius, light];
            });
            return self;
        },
        box(cx, cy, cz, w, h, d, face = 0.28, dense = 1) {
            const [x, y, z] = [w / 2, h / 2, d / 2];
            for (const [s, t] of [[1, 1], [1, -1], [-1, 1], [-1, -1]]) {
                self.line([[cx - x, cy + s * y, cz + t * z], [cx + x, cy + s * y, cz + t * z]]);
                self.line([[cx + s * x, cy - y, cz + t * z], [cx + s * x, cy + y, cz + t * z]]);
                self.line([[cx + s * x, cy + t * y, cz - z], [cx + s * x, cy + t * y, cz + z]]);
            }
            part((w * h + h * d + w * d) * 5 * dense, () => {
                const [u, v, side] = [r() * 2 - 1, r() * 2 - 1, r() < 0.5 ? 1 : -1];
                const which = r() * (w * h + h * d + w * d);
                return which < w * h ? [cx + u * x, cy + v * y, cz + side * z, face]
                    : which < w * h + h * d ? [cx + side * x, cy + u * y, cz + v * z, face] : [cx + u * x, cy + side * y, cz + v * z, face];
            });
            return self;
        },
        torus(cx, cy, cz, big, small, light = 0.6, weight = 1) {
            part(big * 9 * weight, () => {
                const [a, b] = [r() * TAU, r() * TAU];
                const far = big + Math.cos(b) * small;
                return [cx + Math.cos(a) * far, cy + Math.sin(a) * far, cz + Math.sin(b) * small, light];
            });
            return self;
        },
        ball(cx, cy, cz, rx, ry, rz, light = 0.5, weight = 1) {
            part((rx + ry + rz) * 3 * weight, () => {
                const [u, a] = [r() * 2 - 1, r() * TAU];
                const far = Math.sqrt(1 - u * u);
                return [cx + Math.cos(a) * far * rx, cy + u * ry, cz + Math.sin(a) * far * rz, light];
            });
            return self;
        },
        done(count = DOTS) {
            const all = parts.reduce((sum, [weight]) => sum + weight, 0);
            const out = [];
            for (const [weight, dot] of parts) for (let k = Math.max(3, Math.round(weight / all * count)); k > 0; k--) out.push(dot());
            // the outline comes first, it tells what a small one is
            const keyed = out.map(dot => [r() * (dot[3] > 0.78 ? 1 : 2.6), dot]).sort((a, b) => a[0] - b[0]);
            return new Float32Array(keyed.flatMap(([, dot]) => dot));
        },
    };
    return self;
}

const arc = (cx, cy, radius, from, to, steps = 14) =>
    Array.from({ length: steps + 1 }, (_, i) => {
        const a = from + (to - from) * i / steps;
        return [cx + Math.cos(a) * radius, cy + Math.sin(a) * radius];
    });
const mirrored = half => [...half, ...half.filter(([x]) => x !== 0).reverse().map(([x, y]) => [-x, y])];
const flat = (path, z) => path.map(([x, y]) => [x, y, z]);

const MAKERS = {
    waffe: b => b
        .plate([[-0.5, 0.31], [0.38, 0.31], [0.44, 0.25], [0.44, 0.13], [0.38, 0.06], [0.46, -0.3], [0.41, -0.36], [0.21, -0.36], [0.18, -0.3], [0.13, 0], [-0.02, 0.02], [-0.06, 0.1], [-0.5, 0.12]], 0.13)
        .line([...flat(arc(0.05, -0.02, 0.1, Math.PI * 0.95, Math.PI * 2.02), 0)], 0.9, 1.6)
        .line([[0.08, 0.02, 0], [0.05, -0.07, 0]], 0.9)
        .line([[-0.5, 0.2, 0.066], [0.42, 0.2, 0.066]], 0.7).line([[-0.5, 0.2, -0.066], [0.42, 0.2, -0.066]], 0.7)
        .line([[-0.46, 0.31, 0], [-0.46, 0.35, 0]], 1, 2),
    gewehr: b => b
        .plate([[-0.18, 0.1], [0.2, 0.1], [0.3, 0.06], [0.5, 0.06], [0.5, -0.12], [0.44, -0.12], [0.28, -0.01], [0.21, -0.02], [0.24, -0.18], [0.16, -0.2], [0.11, -0.02], [0.04, -0.02], [-0.02, -0.24], [-0.12, -0.22], [-0.08, 0], [-0.18, 0]], 0.08)
        .line([[-0.5, 0.055, 0.012], [-0.18, 0.055, 0.012]], 1, 2.2).line([[-0.5, 0.055, -0.012], [-0.18, 0.055, -0.012]], 1, 2.2)
        .line([[-0.36, 0.02, 0], [-0.18, 0.02, 0]], 0.7, 2).line([[-0.46, 0.055, 0], [-0.46, 0.12, 0]], 1, 2)
        .line([[-0.08, 0.17, 0.03], [0.14, 0.17, 0.03]], 1, 1.6).line([[-0.08, 0.17, -0.03], [0.14, 0.17, -0.03]], 1, 1.6)
        .line([[0, 0.1, 0], [0, 0.17, 0]], 0.7).line([[0.1, 0.1, 0], [0.1, 0.17, 0]], 0.7),
    messer: b => b
        .plate([[-0.5, 0.02], [-0.42, 0.09], [-0.28, 0.12], [0.1, 0.12], [0.1, -0.03], [-0.34, -0.03]], 0.03, { face: 0.42 })
        .plate([[0.1, 0.15], [0.15, 0.15], [0.15, -0.09], [0.1, -0.09]], 0.14)
        .plate([[0.15, 0.1], [0.46, 0.1], [0.5, 0.04], [0.46, -0.03], [0.15, -0.03]], 0.09, { face: 0.5 }),
    munition: b => {
        for (const [x, z] of [[-0.24, 0.05], [0, -0.06], [0.24, 0.05]]) {
            b.ring(x, -0.42, z, 0.105).ring(x, -0.37, z, 0.09, 0.6).ring(x, 0.12, z, 0.09);
            const [wall, tip] = [[[0.105, -0.42], [0.105, -0.39], [0.09, -0.36], [0.09, 0.12]], [[0.08, 0.12], [0.078, 0.2], [0.055, 0.33], [0.02, 0.41], [0, 0.42]]];
            for (const [profile, light] of [[wall, 0.42], [tip, 0.85]]) b.turn(x, z, profile, light);
        }
        return b;
    },
    droge: b => {
        // a hemp leaf
        for (const [way, long] of [[-1.85, 0.27], [-1.15, 0.42], [-0.55, 0.52], [0, 0.6], [0.55, 0.52], [1.15, 0.42], [1.85, 0.27]]) {
            const [c, s] = [Math.cos(way), Math.sin(way)];
            const at = ([x, y]) => [x * c + y * s, y * c - x * s - 0.12];
            const edge = [0, 0.1, 0.24, 0.27, 0.42, 0.46, 0.6, 0.65, 0.8, 1].map((t, i) => [Math.sin(Math.PI * t ** 0.8) * long * (i % 2 ? 0.17 : 0.12), t * long]);
            b.plate([...edge, ...edge.slice(1, -1).reverse().map(([x, y]) => [-x, y])].map(at), 0.03, { face: 0.4 });
            b.line([[...at([0, 0.02]), 0.017], [...at([0, long * 0.9]), 0.017]], 0.9);
        }
        return b.line([[0, -0.12, 0], [0.03, -0.3, 0], [0.02, -0.46, 0]], 1, 3);
    },
    geld: b => {
        for (const [y, turn] of [[-0.24, 0.06], [-0.06, -0.05], [0.12, 0.03]]) {
            const at = (x, z) => [x * Math.cos(turn) - z * Math.sin(turn), x * Math.sin(turn) + z * Math.cos(turn)];
            const corners = [[-0.46, -0.22], [0.46, -0.22], [0.46, 0.22], [-0.46, 0.22], [-0.46, -0.22]];
            for (const h of [0, 0.07, 0.14]) b.line(corners.map(([x, z]) => { const [u, v] = at(x, z); return [u, y + h, v]; }), h === 0.07 ? 0.4 : 1);
            // the band around the bundle
            for (const x of [-0.07, 0.07]) b.line([[-0.22], [0.22]].flatMap(([z], i) => (i ? [y + 0.14, y] : [y, y + 0.14]).map(h => { const [u, v] = at(x, z); return [u, h, v]; })), 1, 1.4);
        }
        b.ring(0, 0.262, 0, 0.13, 1, 'y', 1.4).ring(0, 0.262, 0, 0.09, 0.5);
        for (const x of [-0.3, 0.3]) b.ring(x, 0.262, 0, 0.05, 0.8);
        return b;
    },
    telefon: b => {
        const [w, h, c] = [0.235, 0.48, 0.05];
        const frame = [...arc(w - c, h - c, c, 0, TAU / 4, 5), ...arc(-w + c, h - c, c, TAU / 4, TAU / 2, 5), ...arc(-w + c, -h + c, c, TAU / 2, TAU * 0.75, 5), ...arc(w - c, -h + c, c, TAU * 0.75, TAU, 5)];
        b.plate(frame, 0.07, { face: 0.14 });
        b.line([[-0.2, -0.38, 0.036], [0.2, -0.38, 0.036], [0.2, 0.4, 0.036], [-0.2, 0.4, 0.036], [-0.2, -0.38, 0.036]], 0.6);
        b.ring(0, -0.43, 0.036, 0.025, 1, 'z', 2).line([[-0.05, 0.44, 0.036], [0.05, 0.44, 0.036]], 1, 2);
        for (let i = 0; i < 12; i++) {
            const [x, y] = [-0.13 + (i % 3) * 0.13, 0.28 - Math.floor(i / 3) * 0.15];
            b.line([[x - 0.035, y - 0.035, 0.037], [x + 0.035, y - 0.035, 0.037], [x + 0.035, y + 0.035, 0.037], [x - 0.035, y + 0.035, 0.037], [x - 0.035, y - 0.035, 0.037]], 0.85, 0.9);
        }
        return b.ring(-0.13, 0.36, -0.036, 0.05, 1, 'z', 2);
    },
    papier: b => {
        for (const [z, dx, dy] of [[0.03, 0, 0], [-0.03, 0.05, 0.03]]) {
            const page = [[-0.34 + dx, -0.47 + dy], [0.3 + dx, -0.47 + dy], [0.3 + dx, 0.28 + dy], [0.14 + dx, 0.44 + dy], [-0.34 + dx, 0.44 + dy]];
            b.plate(page, 0.008, { face: 0.12, z });
        }
        b.line([[0.14, 0.44, 0.034], [0.14, 0.28, 0.034], [0.3, 0.28, 0.034]], 1);
        b.line([[-0.25, 0.32, 0.036], [0.04, 0.32, 0.036]], 1, 2.4);
        for (let i = 0; i < 7; i++) b.line([[-0.25, 0.19 - i * 0.075, 0.036], [i === 6 ? -0.02 : 0.21, 0.19 - i * 0.075, 0.036]], 0.62, 1.1);
        return b.ring(0.15, -0.36, 0.036, 0.06, 1, 'z', 1.3);
    },
    teil: b => {
        // a wheel
        b.torus(0, 0, 0, 0.36, 0.125, 0.55, 1.5);
        for (const z of [0.09, -0.09]) b.ring(0, 0, z, 0.25, 1, 'z', 1.3).ring(0, 0, z, 0.07, 1, 'z', 1.4);
        for (let i = 0; i < 5; i++) {
            const a = TAU / 4 + i * TAU / 5;
            for (const s of [-0.09, 0.09]) for (const z of [0.09, -0.09]) b.line([[Math.cos(a + s * 3) * 0.07, Math.sin(a + s * 3) * 0.07, z], [Math.cos(a + s) * 0.25, Math.sin(a + s) * 0.25, z]], 0.95);
        }
        for (let i = 0; i < 26; i++) {
            const a = i * TAU / 26;
            b.line([[Math.cos(a) * 0.485, Math.sin(a) * 0.485, -0.07], [Math.cos(a + 0.08) * 0.485, Math.sin(a + 0.08) * 0.485, 0.07]], 0.9);
        }
        return b;
    },
    werkzeug: b => {
        // a spanner, lying across
        const turn = ([x, y]) => [(x - y) * Math.SQRT1_2, (x + y) * Math.SQRT1_2];
        const jaw = [...arc(0.44, 0, 0.17, 0.62, Math.PI - 0.38, 8), [-0.27, 0.07]];
        const upper = [...arc(-0.42, 0, 0.13, 0.5, Math.PI, 7)];
        const half = [...jaw, ...upper];
        const lower = half.map(([x, y]) => [x, -y]).reverse();
        b.plate([...half, ...lower, [0.42, -0.07], [0.36, 0], [0.42, 0.07]].map(turn), 0.08);
        const hole = arc(-0.42, 0, 0.065, 0, TAU, 12).map(turn);
        for (const z of [0.04, -0.04]) b.line(flat(hole, z), 1, 1.4);
        return b;
    },
    kleidung: b => b
        .plate(mirrored([[0, 0.36], [0.1, 0.39], [0.17, 0.45], [0.5, 0.26], [0.41, 0.04], [0.28, 0.11], [0.28, -0.45]]), 0.12, { face: 0.24, dense: 1.3 })
        .line([...flat(arc(0, 0.46, 0.13, Math.PI * 1.08, Math.PI * 1.92), 0.062)], 1, 1.2)
        .line([[0, 0.33, 0.062], [0, 0.1, 0.062]], 0.8).ring(0, 0.24, 0.063, 0.014, 1, 'z', 3).ring(0, 0.14, 0.063, 0.014, 1, 'z', 3)
        .line([[-0.28, -0.38, 0.062], [0.28, -0.38, 0.062]], 0.6),
    schmuck: b => {
        // a ring with a stone
        b.torus(0, -0.14, 0, 0.3, 0.035, 0.85, 1.6);
        const [low, girdle, table] = [0.17, 0.33, 0.43];
        const rim = (radius, y) => Array.from({ length: 9 }, (_, i) => [Math.cos(i * TAU / 8) * radius, y, Math.sin(i * TAU / 8) * radius]);
        b.line(rim(0.2, girdle), 1, 2).line(rim(0.12, table), 1, 2);
        for (let i = 0; i < 8; i++) b.line([[0, low, 0], rim(0.2, girdle)[i], rim(0.12, table)[i]], 0.9, 1.3);
        return b;
    },
    rechner: b => {
        b.box(0, -0.31, 0.06, 0.94, 0.045, 0.6, 0.16);
        for (let row = 0; row < 4; row++) for (let i = 0; i < 11; i++) b.line([[-0.39 + i * 0.075, -0.285, -0.14 + row * 0.075], [-0.345 + i * 0.075, -0.285, -0.14 + row * 0.075]], 0.8, 1.2);
        b.line([[-0.13, -0.285, 0.18], [0.13, -0.285, 0.18], [0.13, -0.285, 0.31], [-0.13, -0.285, 0.31], [-0.13, -0.285, 0.18]], 0.7);
        // the lid leans back
        const lid = (x, y) => [x, -0.285 + y * 0.96, -0.24 - y * 0.27];
        b.line([lid(-0.47, 0), lid(0.47, 0), lid(0.47, 0.64), lid(-0.47, 0.64), lid(-0.47, 0)], 1, 1.8);
        b.line([lid(-0.42, 0.05), lid(0.42, 0.05), lid(0.42, 0.59), lid(-0.42, 0.59), lid(-0.42, 0.05)], 0.6, 1.2);
        for (const [y, to] of [[0.48, 0.1], [0.4, 0.26], [0.32, -0.05], [0.24, 0.18], [0.16, -0.16]]) b.line([lid(-0.35, y), lid(to, y)], 0.9, 1.5);
        return b;
    },
    flasche: b => b
        .lathe([[0, -0.48], [0.16, -0.48], [0.17, -0.45], [0.17, 0.02], [0.15, 0.1], [0.07, 0.2], [0.06, 0.24], [0.06, 0.42]], 0.4)
        .lathe([[0.072, 0.38], [0.072, 0.48], [0, 0.48]], 0.95).ring(0, -0.48, 0, 0.165, 1, 'y', 1.2).ring(0, 0.38, 0, 0.072, 1, 'y', 1.6)
        .ring(0, -0.32, 0, 0.174, 1, 'y', 1.4).ring(0, -0.04, 0, 0.174, 1, 'y', 1.4)
        .lathe([[0.174, -0.32], [0.174, -0.04]], 0.75),
    schluessel: b => {
        for (const z of [0.03, -0.03]) b.ring(0, 0.27, z, 0.2, 1, 'z', 1.6).ring(0, 0.27, z, 0.1, 1, 'z', 1.3);
        b.torus(0, 0.27, 0, 0.15, 0.05, 0.35, 0.8);
        return b.plate([[-0.045, 0.08], [0.045, 0.08], [0.045, -0.24], [0.16, -0.24], [0.16, -0.31], [0.045, -0.31], [0.045, -0.36], [0.13, -0.36], [0.13, -0.43], [0.045, -0.43], [0.045, -0.48], [-0.045, -0.48]], 0.06);
    },
    medizin: b => {
        b.box(0, -0.06, 0, 0.92, 0.62, 0.34, 0.18);
        b.line([[-0.17, 0.25, 0], [-0.17, 0.37, 0], [0.17, 0.37, 0], [0.17, 0.25, 0]], 1, 3);
        for (const z of [0.172, -0.172]) b.line([[-0.06, 0.13], [0.06, 0.13], [0.06, 0], [0.19, 0], [0.19, -0.12], [0.06, -0.12], [0.06, -0.25], [-0.06, -0.25], [-0.06, -0.12], [-0.19, -0.12], [-0.19, 0], [-0.06, 0], [-0.06, 0.13]].map(([x, y]) => [x, y, z]), 1, 1.8);
        return b;
    },
    schutz: b => {
        const vest = mirrored([[0, 0.2], [0.12, 0.26], [0.15, 0.45], [0.28, 0.45], [0.29, 0.2], [0.4, 0.08], [0.4, -0.42], [0, -0.45]]);
        b.plate(vest, 0.24, { face: 0.26, dense: 1.3 });
        for (const x of [-0.27, -0.09, 0.09]) b.line([[x, -0.32, 0.125], [x + 0.16, -0.32, 0.125], [x + 0.16, -0.1, 0.125], [x, -0.1, 0.125], [x, -0.32, 0.125]], 0.9);
        return b.line([[-0.2, 0.06, 0.125], [0.2, 0.06, 0.125]], 1, 2).line([[-0.2, 0, 0.125], [0.2, 0, 0.125]], 0.7);
    },
    essen: b => {
        // an apple
        b.lathe([[0, -0.36], [0.1, -0.41], [0.22, -0.38], [0.33, -0.22], [0.38, 0], [0.34, 0.17], [0.22, 0.26], [0.1, 0.24], [0, 0.18]], 0.5);
        b.line([[0, 0.18, 0], [0.02, 0.32, 0], [0.07, 0.42, 0]], 1, 5);
        return b.plate([[0.05, 0.31], [0.14, 0.4], [0.27, 0.43], [0.33, 0.38], [0.24, 0.29], [0.13, 0.27]], 0.01, { face: 0.7 });
    },
    kiste: b => {
        b.box(0, -0.06, 0, 0.86, 0.7, 0.62, 0.16);
        for (const z of [0.312, -0.312]) {
            for (const x of [-0.075, 0.075]) b.line([[x, 0.29, z], [x, 0.08, z]], 0.8);
            b.line([[-0.32, -0.3, z], [-0.12, -0.3, z]], 0.9, 1.4).line([[-0.32, -0.24, z], [-0.18, -0.24, z]], 0.9, 1.4);
        }
        for (const x of [-0.075, 0.075]) b.line([[x, 0.292, -0.31], [x, 0.292, 0.31]], 0.8);
        return b.line([[-0.43, 0.292, 0], [0.43, 0.292, 0]], 1, 1.3);
    },
};

/** Every kind the room can draw; the names stand in EvidenceSymbols.cs too. */
export const KINDS = Object.keys(MAKERS);

const made = new Map();
/** The dots of a kind as x, y, z, light; anything unknown is the box. */
export function thing(kind) {
    const name = Object.hasOwn(MAKERS, kind) ? kind : 'kiste';
    if (!made.has(name)) {
        const b = body(name.length * 97 + name.charCodeAt(0));
        // a small lathe beside the middle
        b.turn = (x, z, profile, light) => {
            for (let i = 1; i < profile.length; i++) {
                const [[r0, y0], [r1, y1]] = [profile[i - 1], profile[i]];
                for (let k = 0; k < 6; k++) b.ring(x, y0 + (y1 - y0) * (k + 0.5) / 6, z, r0 + (r1 - r0) * (k + 0.5) / 6, light, 'y', Math.hypot(r1 - r0, y1 - y0) * 1.6);
            }
            return b;
        };
        made.set(name, MAKERS[name](b).done());
    }
    return made.get(name);
}

/** A thing in the shape of its own picture: two layers of dots and a rim; null for a plain rectangle. */
export function relief(image, count = 3600) {
    const size = 112;
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = size;
    const g = canvas.getContext('2d', { willReadFrequently: true });
    const zoom = size / Math.max(image.naturalWidth, image.naturalHeight, 1);
    const [w, h] = [image.naturalWidth * zoom, image.naturalHeight * zoom];
    g.drawImage(image, (size - w) / 2, (size - h) / 2, w, h);
    const { data } = g.getImageData(0, 0, size, size);
    const solid = (x, y) => x >= 0 && y >= 0 && x < size && y < size && data[(y * size + x) * 4 + 3] > 110;
    const [skin, rim] = [[], []];
    for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
        if (!solid(x, y)) continue;
        const i = (y * size + x) * 4;
        const light = (data[i] * 0.3 + data[i + 1] * 0.59 + data[i + 2] * 0.11) / 255;
        (solid(x - 1, y) && solid(x + 1, y) && solid(x, y - 1) && solid(x, y + 1) ? skin : rim).push([x, y, light]);
    }
    const drawn = skin.length + rim.length;
    // a photo without a cut-out has no shape of its own
    if (drawn < 120 || drawn > w * h * 0.93) return null;
    const all = [...skin, ...rim];
    const [xs, ys] = [all.map(p => p[0]), all.map(p => p[1])];
    const [l, r, t, b] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
    const scale = 1 / Math.max(r - l, b - t, 1);
    const random = seeded(23);
    const out = [];
    const put = (from, z, low, high) => {
        const [x, y, light] = from[Math.floor(random() * from.length)];
        out.push([(x + random() - 0.5 - (l + r) / 2) * scale, -(y + random() - 0.5 - (t + b) / 2) * scale, z, low + (high - low) * light]);
    };
    for (let k = 0; k < count; k++) {
        const share = random();
        const side = random() < 0.62 ? 1 : -1;
        if (share < 0.7 && skin.length) put(skin, side * 0.055, 0.1, 1);
        else if (share < 0.88) put(rim, side * 0.055, 0.9, 1);
        else put(rim, (random() - 0.5) * 0.11, 0.4, 0.7);
    }
    return new Float32Array(out.flat());
}
