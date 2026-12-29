const N = 6000;
const TAU = Math.PI * 2;
const HIGH = 9 / 16;
const FLIGHT = 1.35;
const RASTER = 1200;
const LEVELS = 10;

const SHORE = 0.38;
const PATIENCE = 12;

const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const noise = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
const ease = u => u < 0.5 ? 4 * u * u * u : 1 - Math.pow(-2 * u + 2, 3) / 2;
const reduced = matchMedia('(prefers-reduced-motion: reduce)');
const isCalm = () => reduced.matches || !!document.querySelector('.nr.calm');

/* ---------- slide dots ---------- */
function letters(element, box, budget) {
    const k = RASTER / box.width;
    const area = element.getBoundingClientRect();
    if (!area.width || !area.height) return null;
    const style = getComputedStyle(element);
    const size = parseFloat(style.fontSize) * k;
    const pad = size * 0.3;
    const sheet = Object.assign(document.createElement('canvas'), { width: Math.ceil(area.width * k + pad * 2), height: Math.ceil(area.height * k + pad * 2) });
    const g = sheet.getContext('2d', { willReadFrequently: true });
    g.font = `${style.fontWeight} ${size}px ${style.fontFamily}`;
    const { fontBoundingBoxAscent: up } = g.measureText('H');
    const range = document.createRange();
    const walker = document.createTreeWalker(element, NodeFilter.SHOW_TEXT);
    for (let node = walker.nextNode(); node; node = walker.nextNode()) {
        let at = 0;
        for (const letter of node.data) {
            const from = at;
            at += letter.length;
            if (!letter.trim()) continue;
            range.setStart(node, from);
            range.setEnd(node, at);
            const r = range.getBoundingClientRect();
            g.fillText(letter, (r.left - area.left) * k + pad, (r.top - area.top) * k + pad + up);
        }
    }
    const { data } = g.getImageData(0, 0, sheet.width, sheet.height);
    const ink = (x, y) => data[(Math.round(y) * sheet.width + Math.round(x)) * 4 + 3] > 110;
    let filled = 0;
    for (let y = 2; y < sheet.height; y += 4) for (let x = 2; x < sheet.width; x += 4) if (ink(x, y)) filled++;
    const step = Math.max(3.4, Math.sqrt(filled * 16 / budget / 0.866));
    const dots = [];
    const [left, top] = [(area.left - box.left) * k - pad, (area.top - box.top) * k - pad];
    let row = 0;
    for (let y = step / 2; y < sheet.height - 1; y += step * 0.866, row++)
        for (let x = step * (row % 2 ? 1 : 0.5); x < sheet.width - 1; x += step)
            if (ink(x, y)) dots.push([(left + x) / RASTER, (top + y) / RASTER, 1, step * 0.95 / RASTER]);
    return { dots, readable: size * 0.15 / step >= 2.6 };
}

function pixels(image, box, budget) {
    const area = image.getBoundingClientRect();
    if (!area.width || !area.height) return [];
    const step = Math.sqrt(area.width * area.height / budget);
    const [cols, rows] = [Math.max(1, Math.round(area.width / step)), Math.max(1, Math.round(area.height / step))];
    const sheet = Object.assign(document.createElement('canvas'), { width: cols, height: rows });
    const g = sheet.getContext('2d', { willReadFrequently: true });
    g.drawImage(image, 0, 0, cols, rows);
    const { data } = g.getImageData(0, 0, cols, rows);
    const dots = [];
    for (let y = 0; y < rows; y++) for (let x = 0; x < cols; x++) {
        const at = (y * cols + x) * 4;
        const light = (data[at] * 0.3 + data[at + 1] * 0.59 + data[at + 2] * 0.11) / 255 * (data[at + 3] / 255);
        if (light > 0.05) dots.push([(area.left - box.left + (x + 0.5) * step) / box.width, (area.top - box.top + (y + 0.5) * step) / box.width,
            0.15 + 0.85 * light, step * (0.45 + 0.5 * light) / box.width]);
    }
    return dots;
}

const disc = (x, y, radius, count, light, size) => Array.from({ length: count }, (_, i) => {
    const [angle, far] = [i * 2.399963, radius * Math.sqrt((i + 0.5) / count)];
    return [x + Math.cos(angle) * far, y + Math.sin(angle) * far, light, size];
});
const line = (ax, ay, bx, by, count, light, size) => Array.from({ length: count }, (_, i) =>
    [ax + (bx - ax) * i / (count - 1), ay + (by - ay) * i / (count - 1), light, size]);

const SEA = { titel: [15, 0.42, 0.0105, 0.016], schluss: [15, 0.42, 0.0105, 0.016], kapitel: [8, 0.488, 0.0095, 0.009], zahl: [8, 0.488, 0.0095, 0.009], zitat: [6, 0.505, 0.0095, 0.006] };
function wave(i, count, kind, phase, t) {
    const [rows, top, gap, amp] = SEA[kind];
    const cols = Math.ceil(count / rows);
    const [row, col] = [i % rows, Math.floor(i / rows)];
    const x = (col + (row % 2 ? 0.5 : 0)) / cols;
    const swell = Math.sin(x * 6.5 + row * 0.34 + phase + t * 0.42) + 0.5 * Math.sin(x * 13 - row * 0.22 + phase * 1.7 + t * 0.27);
    return [x, top + row * gap + swell * amp, (0.12 + 0.3 * (swell + 1.5) / 3) * (0.45 + 0.55 * row / rows), 0.0019 + 0.0011 * row / rows];
}

/* ---------- large slide stages ---------- */
function stage(frame) {
    const make = () => new Float32Array(N);
    const [x, y, b, s, fx, fy, fb, fs, tx, ty, tb, ts, wait, bend] = Array.from({ length: 14 }, make);
    const after = make();
    // -1: stands
    const sea = new Int32Array(N).fill(-1);
    let [slide, canvas, g, still] = [null, null, null, null];
    let [kind, phase, seaSize, lives, born] = ['', 0, 0, false, false];
    let [began, length, request, reveal, last, slow, stride, tired] = [0, FLIGHT, 0, 0, 0, 0, 1, false];
    let [shown, settled] = [null, false];
    let sprites = [];

    const alive = () => canvas?.isConnected;

    function size() {
        const width = canvas.clientWidth;
        const density = Math.min(2, devicePixelRatio || 1, 2560 / Math.max(1, width));
        const [w, h] = [Math.round(width * density), Math.round(canvas.clientHeight * density)];
        if (canvas.width === w && canvas.height === h) return;
        [canvas.width, canvas.height] = [w, h];
        still = null;
        sprites = [];
    }

    function sprite(level) {
        return sprites[level] ??= (() => {
            const dot = Object.assign(document.createElement('canvas'), { width: 24, height: 24 });
            const d = dot.getContext('2d');
            d.fillStyle = `rgba(250, 250, 251, ${(level + 1) / LEVELS})`;
            d.beginPath();
            d.arc(12, 12, 11, 0, TAU);
            d.fill();
            return dot;
        })();
    }

    function draw(to, i) {
        if (b[i] < 0.03) return;
        const w = canvas.width;
        const wide = Math.max(1, s[i] * w * (stride > 1 ? 1.3 : 1));
        to.drawImage(sprite(clamp(Math.ceil(b[i] * LEVELS) - 1, 0, LEVELS - 1)), x[i] * w - wide / 2, y[i] * w - wide / 2, wide, wide);
    }

    function fit() {
        const text = slide.querySelector('.slide-body');
        if (!text) return;
        const over = () => text.scrollHeight > text.clientHeight + 2 || text.scrollWidth > text.clientWidth + 2;
        const scale = by => { text.style.fontSize = by === 1 ? '' : `calc(var(--schrift) * ${by.toFixed(3)})`; };
        scale(1);
        for (let i = 1; i < 12 && over(); i++) scale(Math.pow(0.94, i));
        if (!text.classList.contains('slide-body--zwei') || text.style.fontSize) return;
        for (let by = 1.35; by > 1; by -= 0.05) {
            scale(by);
            if (!over()) return;
        }
        scale(1);
    }

    /* dots per slide */
    function targets(box) {
        const out = [];
        const later = [];
        const inside = slide.querySelector('.slide-inhalt');
        const all = name => [...inside.querySelectorAll(`[data-punkte="${name}"]`)];
        for (const word of all('wort')) {
            const found = letters(word, box, kind === 'kapitel' ? 2300 : 3500);
            word.classList.toggle('punktet', !!found?.readable);
            if (found) (found.readable ? out : later).push(...found.dots);
        }
        for (const image of inside.querySelectorAll('[data-punkte="bild"] img')) {
            if (image.complete && image.naturalWidth) later.push(...pixels(image, box, 4300));
            else {
                image.addEventListener('load', () => folie(frame), { once: true });
                image.addEventListener('error', () => image.classList.add('da'), { once: true });
            }
        }
        for (const bar of all('balken')) {
            const r = bar.getBoundingClientRect();
            const [bx, by, bw, bh] = [(r.left - box.left) / box.width, (r.top - box.top) / box.width, r.width / box.width, r.height / box.width];
            for (let row = 0; row < 3; row++) out.push(...line(bx, by + bh * row / 2, bx + bw, by + bh * row / 2, 34, 1 - row * 0.28, 0.0026));
        }
        const points = [...inside.querySelectorAll('.slide-body ul > li')];
        slide.classList.toggle('slide--gepunktet', points.length > 0);
        for (const point of points.slice(0, 40)) {
            const r = point.getClientRects()[0];
            const high = parseFloat(getComputedStyle(point).lineHeight) || r.height;
            out.push(...disc((r.left - box.left - high * 0.62) / box.width, (r.top - box.top + high * 0.5) / box.width, high * 0.15 / box.width, 26, 1, 0.0021));
        }
        const sheet = inside.querySelector('[data-punkte="rahmen"]')?.getBoundingClientRect();
        if (sheet) {
            const [l, t, r, d] = [sheet.left - box.left, sheet.top - box.top, sheet.right - box.left, sheet.bottom - box.top].map(v => v / box.width);
            out.push(...line(l, t, r, t, 190, 0.5, 0.0019), ...line(l, d, r, d, 190, 0.5, 0.0019), ...line(l, t, l, d, 106, 0.5, 0.0019), ...line(r, t, r, d, 106, 0.5, 0.0019));
        }
        const [at, of] = [+slide.dataset.nummer || 0, +slide.dataset.von || 0];
        if (at && of > 1) {
            const done = (at - 1) / (of - 1);
            for (let i = 0; i < 150; i++) out.push([0.06 + 0.84 * i / 149, 0.5475, i / 149 <= done ? 0.85 : 0.22, 0.0019]);
            out.push(...disc(0.06 + 0.84 * done, 0.5475, 0.0052, 34, 1, 0.0022));
        }
        return { out, later };
    }

    function place(now) {
        const box = slide.getBoundingClientRect();
        if (!box.width) return;
        fit();
        const { out, later } = targets(box);
        const fixed = [...out.map(p => [...p, p[2]]), ...later.map(p => [...p, 0])].slice(0, N);
        const from = fixed.length;
        const spare = N - from;
        seaSize = SEA[kind] ? Math.min(spare, kind === 'titel' || kind === 'schluss' ? 2400 : 1500) : 0;
        for (let i = 0; i < seaSize; i++) fixed.push([...wave(i, seaSize, kind, phase, 0), i]);
        while (fixed.length < N) fixed.push([noise(fixed.length), HIGH + 0.01, 0, 0.002, 0]);
        const order = Array.from({ length: N }, (_, i) => [i, x[i] + 0.12 * noise(i + 5)]).sort((p, q) => p[1] - q[1]);
        const goals = fixed.map((p, i) => [p, i, p[0] + 0.12 * noise(i + 9000)]).sort((p, q) => p[2] - q[2]);
        for (let k = 0; k < N; k++) {
            const [i, [p, at]] = [order[k][0], goals[k]];
            [fx[i], fy[i], fb[i], fs[i]] = [x[i], y[i], b[i], s[i]];
            [tx[i], ty[i], tb[i], ts[i]] = p;
            sea[i] = at >= from && at < from + seaSize ? at - from : -1;
            after[i] = sea[i] < 0 ? p[4] : p[2];
            wait[i] = 0.22 * p[0] + 0.18 * noise(i + 77);
            bend[i] = (noise(i + 333) - 0.5) * 0.16;
        }
        began = now;
        settled = false;
        still = null;
    }

    function move(t) {
        const clock = lives && !tired ? t : 0;
        for (let i = 0; i < N; i += stride) {
            const u = ease(clamp((t - wait[i] * length) / (length * 0.6), 0, 1));
            let [gx, gy, gb, gs] = [tx[i], ty[i], tb[i], ts[i]];
            if (sea[i] >= 0) [gx, gy, gb, gs] = wave(sea[i], seaSize, kind, phase, clock);
            const swing = Math.sin(u * Math.PI) * bend[i];
            x[i] = fx[i] + (gx - fx[i]) * u - (gy - fy[i]) * swing;
            y[i] = fy[i] + (gy - fy[i]) * u + (gx - fx[i]) * swing;
            b[i] = fb[i] + (gb - fb[i]) * u;
            s[i] = fs[i] + (gs - fs[i]) * u;
        }
    }

    function settle() {
        settled = true;
        for (let i = 0; i < N; i++) if (sea[i] < 0) [x[i], y[i], b[i], s[i]] = [tx[i], ty[i], after[i], ts[i]];
    }
    function paint(t) {
        if (!settled) {
            g.clearRect(0, 0, canvas.width, canvas.height);
            for (let i = 0; i < N; i += stride) draw(g, i);
            return;
        }
        let top = Math.floor(canvas.width * SHORE);
        if (!still) {
            top = 0;
            still = Object.assign(document.createElement('canvas'), { width: canvas.width, height: canvas.height });
            const layer = still.getContext('2d');
            for (let i = 0; i < N; i++) if (sea[i] < 0) draw(layer, i);
        }
        const high = canvas.height - top;
        g.clearRect(0, top, canvas.width, high);
        g.drawImage(still, 0, top, canvas.width, high, 0, top, canvas.width, high);
        const clock = lives && !tired ? t : 0;
        for (let i = 0; i < N; i += stride) {
            if (sea[i] < 0) continue;
            [x[i], y[i], b[i], s[i]] = wave(sea[i], seaSize, kind, phase, clock);
            draw(g, i);
        }
    }

    function frameOf(now) {
        request = 0;
        if (!alive()) return end();
        if (settled && still && now - last < 30) return void (request = requestAnimationFrame(frameOf));
        slow = last && now - last > (settled ? 55 : 27) ? slow + 1 : Math.max(0, slow - 1);
        last = now;
        if (slow > PATIENCE) [slow, tired, stride] = [0, stride > 1, 2];
        const t = (now - began) / 1000;
        size();
        if (!settled) {
            move(t);
            if (t > length) settle();
        }
        paint(t);
        if (!settled || (lives && !tired)) request = requestAnimationFrame(frameOf);
        else last = 0;
    }
    const wake = () => { request ||= requestAnimationFrame(frameOf); };

    function letIn(element, calm, wait) {
        if (element.classList.contains('da')) return;
        element.classList.add('da');
        if (!calm) element.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 400, delay: wait, fill: 'backwards', easing: 'ease-out' });
    }
    function uncover(calm) {
        clearTimeout(reveal);
        letIn(slide.querySelector('.slide-inhalt'), calm, 380);
        const images = [...slide.querySelectorAll('[data-punkte="bild"] img')].filter(i => i.complete);
        const show = () => images.forEach(i => letIn(i, calm, 0));
        if (calm) show();
        else reveal = setTimeout(show, length * 820);
    }

    const resized = new ResizeObserver(() => { if (alive()) { size(); wake(); } });
    resized.observe(frame);
    function end() {
        resized.disconnect();
        cancelAnimationFrame(request);
        clearTimeout(reveal);
        stages.delete(frame);
    }

    return {
        show() {
            slide = frame.querySelector('.slide');
            const found = slide?.querySelector('.slide-punkte');
            if (!found) return;
            if (found !== canvas) [canvas, g, still, sprites] = [found, found.getContext('2d'), null, []];
            const key = slide.dataset.folie;
            length = shown === key ? FLIGHT * 0.55 : FLIGHT;
            shown = key;
            [kind, phase] = [slide.dataset.bild ?? '', (+slide.dataset.nummer || 1) * 0.8];
            const calm = isCalm();
            lives = !calm && (kind === 'titel' || kind === 'schluss');
            size();
            if (!born) {
                born = true;
                for (let i = 0; i < N; i++) [x[i], y[i], b[i], s[i]] = [noise(i), noise(i + 4000) * HIGH, 0, 0.0022];
            }
            place(performance.now());
            slide.classList.add('slide--an');
            uncover(calm);
            if (calm) {
                move(FLIGHT * 9);
                settle();
            }
            wake();
        },
    };
}

const stages = new WeakMap();
const fonts = () => Promise.race([document.fonts.load('800 80px "Roboto Flex"', 'A1'), new Promise(done => setTimeout(done, 1200))]).catch(() => { });

/** Shows what the slide in this frame holds now; called after every change of it. */
export async function folie(frame) {
    await fonts();
    if (!frame?.isConnected) return;
    if (!stages.has(frame)) stages.set(frame, stage(frame));
    stages.get(frame).show();
}
