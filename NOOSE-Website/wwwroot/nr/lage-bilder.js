// The dashboard statistics as swarm shapes. A point is [x, y, brightness, size]. The figures come from the page.
const TAU = Math.PI * 2;
const GOLD = 2.399963;
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
export const zahl = n => n.toLocaleString('de-DE');
export const summe = rows => rows.reduce((sum, [, n]) => sum + n, 0);

/* ---------- the inventory: one particle is one record in every order ---------- */
export const ORDNUNGEN = {
    art: { name: 'Art', gruppen: [['personen', 'Personen'], ['organisationen', 'Organisationen'], ['operationen', 'Operationen'], ['offen', 'Offene Vorgänge'], ['fertig', 'Erledigte Vorgänge'], ['sonstige', 'Taskforces und Routen']] },
    einstufung: { name: 'Einstufung', gruppen: [['0', 'Unbekannt'], ['1', 'Prüffall'], ['2', 'Verdachtsfall'], ['3', 'Gesichert'], ['ohne', 'Ohne Einstufung']] },
    gefahr: { name: 'Gefährdung', gruppen: [['4', 'Kritisch'], ['3', 'Hoch'], ['2', 'Mittel'], ['1', 'Niedrig'], ['0', 'Keine'], ['ohne', 'Nicht bewertet']] },
    alter: { name: 'Aktualität', gruppen: [['0', 'Aktuell'], ['1', 'Wird älter'], ['2', 'Veraltet']] },
    zu: { name: 'Freigabe', gruppen: [['1', 'Eingestuft'], ['0', 'Offen im Dienst']] },
};
// one entry per record, from the counts per kind
export const akten = typen => typen.flatMap(t => {
    // features are scattered, the sums stay
    const spread = (counts, step) => {
        const values = counts.flatMap((n, i) => Array(n).fill(String(i)));
        const gcd = (a, b) => b ? gcd(b, a % b) : a;
        while (gcd(step, t.zahl) !== 1) step++;
        return values.map((_, i) => values[(i * step) % t.zahl]);
    };
    const none = Array(t.zahl).fill('ohne');
    const zu = t.zu ?? 0;
    const [einstufung, gefahr, alter, closed] = [t.einstufung ? spread(t.einstufung, 7) : none, t.gefahr ? spread(t.gefahr, 11) : none, spread(t.alter, 5), spread([t.zahl - zu, zu], 3)];
    return none.map((_, i) => ({ art: t.art, einstufung: einstufung[i], gefahr: gefahr[i], alter: alter[i], zu: closed[i] }));
});
export const anzahl = (records, key, id) => records.filter(a => a[key] === id).length;

// circles sized by count, set in rows like words
const memos = new WeakMap();
function kreise(records, ordnung, w, h) {
    const memo = memos.get(records) ?? memos.set(records, new Map()).get(records);
    const key = [ordnung, Math.round(w), Math.round(h)].join();
    if (memo.has(key)) return memo.get(key);
    const [LABEL, GAP] = [h < 420 ? 24 : 52, w < 420 ? 8 : 22];
    const counts = ORDNUNGEN[ordnung].gruppen.map(([id]) => [id, anzahl(records, ordnung, id)]);
    let [rows, step] = [[], 0];
    for (step = 16; step > 1.6; step -= 0.1) {
        rows = [{ items: [], w: 0, h: 0 }];
        for (const [id, n] of counts) {
            const r = step * Math.sqrt(n / Math.PI) + 3;
            const wide = Math.max(w < 420 ? 56 : 128, 2 * r);
            if (rows.at(-1).items.length && rows.at(-1).w + GAP + wide > w - 16) rows.push({ items: [], w: 0, h: 0 });
            const row = rows.at(-1);
            row.w += (row.items.length ? GAP : 0) + wide;
            row.h = Math.max(row.h, 2 * r + LABEL);
            row.items.push({ id, n, r, wide });
        }
        if (rows.every(row => row.w <= w - 16) && rows.reduce((sum, row) => sum + row.h, 0) <= h - 12) break;
    }
    const groups = [];
    let top = (h - rows.reduce((sum, row) => sum + row.h, 0)) / 2;
    for (const row of rows) {
        let left = (w - row.w) / 2;
        for (const item of row.items) {
            groups.push({ ...item, x: left + item.wide / 2, y: top + LABEL + (row.h - LABEL) / 2 });
            left += item.wide + GAP;
        }
        top += row.h;
    }
    const where = new Map(groups.map(g => [g.id, { ...g, k: 0 }]));
    const dots = records.map(a => {
        const g = where.get(a[ordnung]);
        const far = (g.r - 3) * Math.sqrt((g.k + 0.5) / g.n);
        const angle = g.k++ * GOLD;
        return [g.x + Math.cos(angle) * far, g.y + Math.sin(angle) * far];
    });
    const result = { groups, dots, size: Math.max(1.6, Math.min(5, step * 0.6)) };
    memo.set(key, result);
    return result;
}

/** hell: which records glow, as [feature, value]; may differ from the order. */
export function bestand(records, ordnung, hell) {
    const gruppen = ORDNUNGEN[ordnung].gruppen;
    const current = hell?.[0] === ordnung ? gruppen.findIndex(([id]) => id === hell[1]) : -1;
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const { dots, size } = kreise(records, ordnung, w, h);
            return dots.map(([x, y], i) => [x, y, !hell ? 0.8 : records[i][hell[0]] === hell[1] ? 1 : 0.17, size]);
        },
        orte: (w, h) => kreise(records, ordnung, w, h).groups.map(g => [g.x, g.y - g.r]),
        treffer: (x, y, w, h) => kreise(records, ordnung, w, h).groups.findIndex(g => Math.hypot(x - g.x, y - g.y) < g.r + 6 || (Math.abs(x - g.x) < g.wide / 2 && y < g.y - g.r && y > g.y - g.r - 50)),
    }, `bestand-${ordnung}`, gruppen.map(([id, name]) => ({ side: 'o wert', value: zahl(anzahl(records, ordnung, id)), text: name }))];
}

/* ---------- threat: each trace is a history ---------- */
// reihen: [{ verlauf: eight values }]
export function verlauf(reihen, current) {
    const box = (w, h) => ({ l: 12, r: w - (w < 420 ? 40 : 76), t: h * 0.1, b: h * 0.9 });
    const at = (values, t, { l, r, t: top, b }) => {
        const [j, f] = [Math.min(6, Math.floor(t * 7)), t * 7 - Math.min(6, Math.floor(t * 7))];
        // the window spans 15 to 95
        return [l + (r - l) * t, b - (b - top) * ((values[j] + (values[j + 1] - values[j]) * f) - 15) / 80];
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const area = box(w, h);
            const out = [];
            reihen.forEach(({ verlauf: values }, k) => {
                const [on, off] = [k === current, current >= 0 && k !== current];
                for (let i = 0; i < 230; i++) {
                    const t = i / 229;
                    const [x, y] = at(values, t, area);
                    const spread = on ? 2.4 : 1.2;
                    out.push([x, y + (noise(k * 999 + i) - 0.5) * spread * 2, on ? 1 : off ? 0.13 : 0.25 + 0.45 * t, on ? 2.4 : 1.6]);
                }
                const [x, y] = at(values, 1, area);
                for (let i = 0; i < 36; i++) {
                    const far = (on ? 9 : 4.5) * Math.sqrt((i + 0.5) / 36);
                    out.push([x + Math.cos(i * GOLD) * far, y + Math.sin(i * GOLD) * far, off ? 0.2 : 1, on ? 2.4 : 1.5]);
                }
            });
            for (const limit of [25, 50, 75]) for (let i = 0; i < 90; i++) out.push([area.l + (area.r - area.l) * i / 89, area.b - (area.b - area.t) * (limit - 15) / 80, 0.2, 1.5]);
            return out;
        },
        orte(w, h) {
            const area = box(w, h);
            const y = v => area.b - (area.b - area.t) * (v - 15) / 80;
            return [[area.l, y(75)], [area.l, y(50)], [area.l, y(25)], ...(current >= 0 ? [at(reihen[current].verlauf, 1, area)] : [])];
        },
        treffer(x, y, w, h) {
            const area = box(w, h);
            const t = Math.max(0, Math.min(1, (x - area.l) / (area.r - area.l)));
            const near = reihen.map((g, i) => [Math.abs(at(g.verlauf, t, area)[1] - y), i]).sort((a, b) => a[0] - b[0])[0];
            return near && near[0] < 26 ? near[1] : -1;
        },
    }, 'verlauf', [...['Kritisch ab 75', 'Hoch ab 50', 'Mittel ab 25'].map(text => ({ side: 'schwelle', text })), ...(current >= 0 ? [{ side: 'r wert gross', value: String(reihen[current].verlauf.at(-1)), text: '' }] : [])]];
}

/* ---------- pulse: one dot is one change ---------- */
export function puls(werte, day, datum) {
    const max = Math.max(1, ...werte);
    const grid = (w, h) => {
        const column = (w - 16) / werte.length;
        // one bead wide, the strongest day fills the height
        const step = h * 0.68 / max;
        return { column, step, size: Math.min(column * 0.62, step * 0.72), base: h * 0.86 };
    };
    return [{
        kind: 'statistik', current: 0,
        punkte(w, h) {
            const { column, step, size, base } = grid(w, h);
            const dots = werte.flatMap((n, d) => Array.from({ length: n }, (_, i) => [8 + (d + 0.5) * column, base - i * step, d === day ? 1 : 0.4, Math.max(1.6, size)]));
            for (let i = 0; i < 160; i++) dots.push([8 + (w - 16) * i / 159, base + 14, 0.22, 1.5]);
            for (let i = 0; i < 50; i++) dots.push([8 + (day + 0.5) * column + Math.cos(i * GOLD) * 5 * Math.sqrt(i / 50), base + 14 + Math.sin(i * GOLD) * 5 * Math.sqrt(i / 50), 1, 1.5]);
            return dots;
        },
        orte(w, h) {
            const { column, step, base } = grid(w, h);
            return [[Math.max(44, Math.min(w - 44, 8 + (day + 0.5) * column)), base - Math.max(0, ...werte.slice(Math.max(0, day - 2), day + 3)) * step - 4]];
        },
        tag: (x, w) => Math.max(0, Math.min(werte.length - 1, Math.floor((x - 8) / (w - 16) * werte.length))),
    }, 'puls', [{ side: 'o wert gross', value: String(werte[day]), text: datum }]];
}

/* ---------- requests: balls in a jar ---------- */
// antraege: [[name, count]]
export function glas(antraege, current) {
    const kinds = antraege.flatMap(([, n], i) => Array(n).fill(i));
    const form = (w, h) => {
        const wide = Math.min(w * 0.72, h * 0.62);
        const r = wide / 8.6;
        return { r, l: (w - wide) / 2, right: (w + wide) / 2, b: h * 0.86, t: h * 0.86 - r * 9.4 };
    };
    const place = (i, f) => {
        // four and three per layer in turn
        let [row, left] = [0, i];
        while (left >= (row % 2 ? 3 : 4)) left -= row++ % 2 ? 3 : 4;
        return [f.l + f.r * 1.3 + (left + (row % 2 ? 0.5 : 0)) * f.r * 2.02 * 0.99, f.b - f.r * 1.15 - row * f.r * 1.76];
    };
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const f = form(w, h);
            const out = kinds.flatMap((kind, i) => {
                const [cx, cy] = place(i, f);
                const light = current < 0 ? 0.72 : kind === current ? 1 : 0.16;
                return Array.from({ length: 170 }, (_, k) => {
                    const far = f.r * 0.9 * Math.sqrt((k + 0.5) / 170);
                    // lit from top left, balls not discs
                    const [dx, dy] = [Math.cos(k * GOLD) * far, Math.sin(k * GOLD) * far];
                    return [cx + dx, cy + dy, Math.max(0.08, light * (0.72 - (dx + dy) / f.r * 0.32)), Math.max(1.5, f.r * 0.085)];
                });
            });
            const path = [[f.l, f.t], [f.l, f.b - 22], [f.l + 22, f.b], [f.right - 22, f.b], [f.right, f.b - 22], [f.right, f.t]];
            const lengths = path.slice(1).map((p, i) => Math.hypot(p[0] - path[i][0], p[1] - path[i][1]));
            const total = lengths.reduce((a, b) => a + b);
            for (let i = 0; i < 900; i++) {
                let d = total * i / 899;
                let j = 0;
                while (j < lengths.length - 1 && d > lengths[j]) d -= lengths[j++];
                const t = d / lengths[j];
                out.push([path[j][0] + (path[j + 1][0] - path[j][0]) * t + (noise(i) - 0.5) * 2.4, path[j][1] + (path[j + 1][1] - path[j][1]) * t + (noise(i + 5000) - 0.5) * 2.4, 0.75, 1.5]);
            }
            return out;
        },
        orte(w, h) { const f = form(w, h); return [[w / 2, f.t + f.r * 0.4]]; },
        treffer(x, y, w, h) { const f = form(w, h); return kinds[kinds.findIndex((_, i) => { const [cx, cy] = place(i, f); return Math.hypot(x - cx, y - cy) < f.r; })] ?? -1; },
    }, 'glas', [{ side: 'o wert gross', value: String(current < 0 ? kinds.length : antraege[current][1]), text: current < 0 ? 'offene Anträge' : antraege[current][0] }]];
}

/* ---------- measures: ring of parts ---------- */
// massnahmen: [[name, count]]
export function ring(massnahmen, current) {
    const total = summe(massnahmen) || 1;
    const GAP = 0.07;
    let from = -Math.PI / 2;
    const parts = massnahmen.map(([, n]) => { const start = from; from += TAU * n / total; return [start + GAP / 2, from - GAP / 2]; });
    const radius = (w, h) => Math.min(w * 0.36, h * 0.34);
    return [{
        kind: 'statistik', current,
        punkte(w, h) {
            const r = radius(w, h);
            return massnahmen.flatMap(([, n], k) => {
                const on = k === current;
                const count = Math.round(3600 * n / total);
                return Array.from({ length: count }, (_, i) => {
                    const angle = parts[k][0] + (parts[k][1] - parts[k][0]) * noise(k * 7777 + i);
                    const far = r + (noise(k * 3333 + i + 0.5) - 0.5) * r * (on ? 0.4 : 0.28) + (on ? r * 0.04 : 0);
                    return [w / 2 + Math.cos(angle) * far, h / 2 + Math.sin(angle) * far, current < 0 ? 0.35 + 0.6 * noise(i) : on ? 0.6 + 0.4 * noise(i) : 0.13, on ? 2 : 1.7];
                });
            });
        },
        orte: (w, h) => [[w / 2, h / 2]],
        treffer(x, y, w, h) {
            const [r, far] = [radius(w, h), Math.hypot(x - w / 2, y - h / 2)];
            if (Math.abs(far - r) > r * 0.24) return -1;
            const angle = (Math.atan2(y - h / 2, x - w / 2) + Math.PI / 2 + TAU) % TAU - Math.PI / 2;
            return parts.findIndex(([a, b]) => angle >= a && angle <= b);
        },
    }, 'ring', [{ side: 'mittig wert riesig', value: String(current < 0 ? summe(massnahmen) : massnahmen[current][1]), text: current < 0 ? 'Maßnahmen' : massnahmen[current][0] }]];
}

/* ---------- upkeep: what is stale crumbles off the block ---------- */
export function pflege(records, current) {
    const order = records.map((a, i) => [+a.alter, i]).sort((a, b) => a[0] - b[0] || a[1] - b[1]);
    const rank = [];
    order.forEach(([, i], k) => { rank[i] = k; });
    const solid = records.length - anzahl(records, 'alter', '2');
    const COLS = 46;
    const form = (w, h) => {
        const cell = Math.min((w - 24) / COLS, h * 0.52 / Math.ceil(solid / COLS));
        return { cell, l: (w - cell * COLS) / 2, t: h * 0.14, floor: h * 0.9 };
    };
    return [{
        kind: 'statistik', current: 0,
        punkte(w, h) {
            const { cell, l, t, floor } = form(w, h);
            return records.map((a, i) => {
                const light = current >= 0 ? (a.alter === String(current) ? 1 : 0.14) : [0.34, 0.62, 1][a.alter];
                if (a.alter !== '2') return [l + (rank[i] % COLS + 0.5) * cell, t + (Math.floor(rank[i] / COLS) + 0.5) * cell, light, cell * 0.62];
                // a flat heap, highest in the middle, a few still falling
                const [u, v] = [(noise(i) + noise(i + 77) + noise(i + 154)) / 3 * 2 - 1, noise(i + 999)];
                const falling = i % 9 === 0 && Math.abs(u) > 0.2;
                return [w / 2 + u * cell * COLS * 0.62, falling ? floor - h * 0.24 * v : floor - cell * 7 * (1 - Math.abs(u)) * v, falling ? light * 0.7 : light, cell * 0.7];
            });
        },
        orte: (w, h) => { const f = form(w, h); return [[w / 2, f.t + Math.ceil(solid / COLS) * f.cell + h * 0.085]]; },
        treffer(x, y, w, h) {
            const { cell, l, t } = form(w, h);
            if (x < l || x > l + cell * COLS || y < t) return -1;
            const k = Math.floor((y - t) / cell) * COLS + Math.floor((x - l) / cell);
            return k >= solid ? (y > h * 0.78 ? 2 : -1) : k < anzahl(records, 'alter', '0') ? 0 : 1;
        },
    }, 'pflege', [{ side: 'mittig wert gross', value: zahl(anzahl(records, 'alter', String(current < 0 ? 2 : current))), text: ['Aktuell', 'Wird älter', 'Veraltet'][current < 0 ? 2 : current] }]];
}
