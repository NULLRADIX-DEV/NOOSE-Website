// A small swarm for notices outside the stage: a torn line, an hourglass, a word. Runs without the server.
const COUNT = 1100;
const TAU = Math.PI * 2;
const mix = (a, b, t) => a + (b - a) * t;

// two knots and the line between them; gap 0 is whole
function line(i, w, h, t, gap, speed) {
    const [left, right, y, r] = [w * 0.2, w * 0.8, h / 2, Math.min(w * 0.13, h * 0.24)];
    const knot = i % 5;
    if (knot < 2) {
        const ring = 0.55 + 0.45 * ((i * 7) % 3) / 2;
        const turn = i * 2.39996 + t * (knot ? -0.5 : 0.5) * speed / ring;
        const tilt = 0.35 + 0.65 * Math.abs(Math.sin(i % 3 + t * 0.2 * speed));
        return [(knot ? right : left) + Math.cos(turn) * r * ring, y + Math.sin(turn) * r * ring * tilt, 0.85];
    }
    const from = i % 2;
    const way = (i * 0.61803 + t * 0.16 * speed) % 1;
    // both halves run to the middle and fray where the line is torn
    const reach = way * (0.5 - gap / 2);
    const x = mix(left + r, right - r, from ? 1 - reach : reach);
    const loose = gap ? Math.max(0, way - 0.6) / 0.4 : 0;
    const wave = Math.sin(reach * 9 + (from ? 2 : 0) - t * 1.4 * speed) * h * 0.035;
    const away = loose * loose * h * 0.3 * Math.sin(i * 12.9898);
    // sparks jump into the gap
    const jump = loose * loose * w * gap * 0.32 * ((i * 0.7548776) % 1) * (from ? -1 : 1);
    return [x + jump, y + wave + away * 0.6, 0.95 - loose * 0.7];
}

// runs out once and stays empty
function glass(i, w, h, t) {
    const [cx, cy, half] = [w / 2, h / 2, h * 0.42];
    const wide = Math.min(w * 0.4, half * 0.62);
    const edge = v => Math.max(0.05, Math.abs(v)) * wide;
    if (i % 3 === 0) {
        const at = ((i / 3) * 0.61803) % 1;
        if (i % 4 === 0) return [cx + (at * 2 - 1) * wide * 1.08, cy + (i % 8 ? -half : half), 0.9];
        const v = at * 2 - 1;
        return [cx + (i % 2 ? 1 : -1) * (edge(v) + 3), cy + v * half, 0.7];
    }
    const [rank, across] = [(i * 0.7548776) % 1, ((i * 0.5698402) % 1) * 2 - 1];
    const run = Math.min(1.1, t / 7);
    const fall = (run - rank) * 7;
    if (fall <= 0) {
        // the sand above sinks as it runs
        const v = -Math.sqrt((1 - rank) * 0.72) * (1 - run * 0.25);
        return [cx + across * edge(v) * 0.92, cy + v * half, 0.95];
    }
    if (fall < 0.5) return [cx + across * 2, cy + mix(0, half * 0.9, fall / 0.5), 1];
    const depth = Math.sqrt(rank * 0.6);
    return [cx + across * wide * 0.92 * (1 - depth * 0.55), cy + half * (1 - depth * 0.62 * (1 - Math.abs(across) * 0.6)) - 2, 0.95];
}

// places on the letters of a word
function letters(word, w, h) {
    const sheet = document.createElement('canvas');
    [sheet.width, sheet.height] = [Math.ceil(w), Math.ceil(h)];
    const ink = sheet.getContext('2d', { willReadFrequently: true });
    let size = h * 0.92;
    const face = px => `800 ${px}px "Roboto Flex", system-ui, sans-serif`;
    ink.font = face(size);
    size *= Math.min(1, w * 0.98 / ink.measureText(word).width);
    ink.font = face(size);
    ink.textBaseline = 'middle';
    ink.fillText(word, 0, h / 2);
    const { data } = ink.getImageData(0, 0, sheet.width, sheet.height);
    const spots = [];
    for (let y = 0; y < sheet.height; y += 2) {
        for (let x = 0; x < sheet.width; x += 2) if (data[(y * sheet.width + x) * 4 + 3] > 128) spots.push([x, y]);
    }
    return spots;
}

/// figure: 'bruch', 'ruhe' (torn and slow), 'heil', 'sand', 'wort'
export function funken(canvas, figure, word = '') {
    const ink = canvas.getContext('2d');
    const calm = !!document.querySelector('.calm');
    const dots = Array.from({ length: COUNT }, () => ({ x: NaN, y: 0, vx: 0, vy: 0 }));
    let [w, h, running, begin, gap, spots, spotsFor] = [0, 0, 0, performance.now(), 0.34, [], ''];

    function measure() {
        const [nw, nh] = [canvas.clientWidth, canvas.clientHeight];
        const scale = Math.min(2, devicePixelRatio || 1);
        if (nw === w && nh === h) return;
        [w, h] = [nw, nh];
        [canvas.width, canvas.height] = [w * scale, h * scale];
        ink.setTransform(scale, 0, 0, scale, 0, 0);
        ink.fillStyle = '#fafafb';
        spotsFor = '';
    }
    function target(i, t) {
        if (figure === 'sand') return glass(i, w, h, calm ? 9 : t);
        if (figure === 'wort') {
            if (spotsFor !== word) [spots, spotsFor] = [letters(word, w, h), word];
            if (!spots.length) return [w / 2, h / 2, 0];
            const [x, y] = spots[Math.floor((i * 0.61803 % 1) * spots.length)];
            return [x + Math.sin(t * 1.3 + i) * 0.7, y + Math.cos(t * 1.1 + i * 1.7) * 0.7, 0.95];
        }
        return line(i, w, h, calm ? 1 : t, gap, figure === 'ruhe' ? 0.35 : 1);
    }
    function frame(now) {
        running = 0;
        if (!canvas.isConnected) return;
        measure();
        if (w && h) {
            const t = (now - begin) / 1000;
            gap += ((figure === 'heil' ? 0 : figure === 'ruhe' ? 0.5 : 0.34) - gap) * 0.14;
            ink.clearRect(0, 0, w, h);
            dots.forEach((dot, i) => {
                const [x, y, light] = target(i, t);
                if (Number.isNaN(dot.x) || calm) [dot.x, dot.y] = calm ? [x, y] : [w * Math.random(), h * Math.random()];
                dot.vx = (dot.vx + (x - dot.x) * 0.045) * 0.76;
                dot.vy = (dot.vy + (y - dot.y) * 0.045) * 0.76;
                dot.x += dot.vx;
                dot.y += dot.vy;
                ink.globalAlpha = Math.max(0, light) * (0.45 + 0.55 * ((i * 0.37) % 1));
                ink.fillRect(dot.x, dot.y, 1.6, 1.6);
            });
        }
        if (!calm || !w) running = requestAnimationFrame(frame);
    }
    running = requestAnimationFrame(frame);
    return {
        zeig(next) {
            if (next === figure) return;
            [figure, begin] = [next, performance.now()];
            running ||= requestAnimationFrame(frame);
        },
        ende() {
            cancelAnimationFrame(running);
            running = 0;
        },
    };
}

/// from .NET: writes a word and ends with its canvas
export async function wort(canvas, word) {
    if (!canvas) return;
    // the letters are measured, so their font has to be there
    try { await document.fonts.load('800 40px "Roboto Flex"', word); } catch { /* the fallback draws */ }
    funken(canvas, 'wort', word);
}
