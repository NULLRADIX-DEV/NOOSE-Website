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

/* ---------- ways from slide to slide ---------- */
const COME = 'cubic-bezier(0.2, 1, 0.3, 1)';
const CROSS = 'cubic-bezier(0.65, 0, 0.35, 1)';
const PACE = { ruhig: 1.6, schnell: 0.6 };
const STRIPES = 12;

const RED = 'drop-shadow(7px 0 0 rgba(255, 60, 60, 0.55))';
const CYAN = 'drop-shadow(-7px 0 0 rgba(60, 220, 255, 0.55))';
const clear = 'drop-shadow(0 0 0 transparent) drop-shadow(0 0 0 transparent)';
const torn = (element, duration, delay = 0) => element.animate([{ filter: `${RED} ${CYAN}` }, { filter: clear }], { duration, delay, easing: 'ease-out' });

/* bars fall one after the other */
function stripes(at, forward) {
    const edge = [];
    for (let i = 0; i < STRIPES; i++) {
        const turn = (forward ? i : STRIPES - 1 - i) / (STRIPES - 1);
        const deep = (ease(clamp((at - turn * 0.5) / 0.5, 0, 1)) * 100).toFixed(2);
        const [l, r] = [i / STRIPES * 100, (i + 1) / STRIPES * 100 + 0.05];
        edge.push(`${l.toFixed(2)}% ${deep}%`, `${r.toFixed(2)}% ${deep}%`);
    }
    return `polygon(0% 0%, ${edge.join(', ')}, 100% 0%)`;
}

const WAYS = {
    schieben: (next, old, pace, forward) => {
        const by = forward ? 100 : -100;
        const timing = { duration: 760 * pace, easing: CROSS, fill: 'both' };
        next.animate([{ transform: `translateX(${by}%)` }, { transform: 'none' }], timing);
        return old.animate([{ transform: 'none' }, { transform: `translateX(${-by}%)` }], timing);
    },
    vorhang: (next, old, pace, forward) => {
        const timing = { duration: 950 * pace, easing: CROSS, fill: 'both' };
        old.classList.add('slide-geist--hinten');
        next.animate([{ clipPath: forward ? 'inset(0 0 0 100%)' : 'inset(0 100% 0 0)' }, { clipPath: 'inset(0)' }], timing);
        return old.animate([{ transform: 'none', opacity: 1 }, { transform: `translateX(${forward ? -22 : 22}%)`, opacity: 0.35 }], timing);
    },
    streifen: (next, old, pace, forward) => {
        old.classList.add('slide-geist--hinten');
        const frames = Array.from({ length: 25 }, (_, i) => ({ clipPath: stripes(i / 24, forward) }));
        next.animate(frames, { duration: 1000 * pace, fill: 'both' });
        return old.animate([{ opacity: 1 }, { opacity: 0.4 }], { duration: 1000 * pace, fill: 'both' });
    },
    durchflug: (next, old, pace, forward) => {
        const timing = { duration: 850 * pace, easing: CROSS, fill: 'both' };
        next.animate([{ transform: `scale(${forward ? 0.6 : 1.7})`, opacity: 0 }, { transform: 'none', opacity: 1 }], timing);
        return old.animate([{ transform: 'none', opacity: 1 }, { opacity: 0, offset: 0.75 }, { transform: `scale(${forward ? 2.6 : 0.6})`, opacity: 0 }], timing);
    },
    blende: (next, old, pace) => old.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 650 * pace, easing: 'ease-in-out', fill: 'both' }),
    stoerung: (next, old, pace) => {
        const duration = 700 * pace;
        const cuts = Array.from({ length: 9 }, (_, i) => {
            const top = noise(i * 7 + 3) * 80;
            const high = 12 + noise(i * 13 + 5) * 45 * (1 - i / 10);
            return { clipPath: `inset(${top.toFixed(1)}% 0 ${Math.max(0, 100 - top - high).toFixed(1)}% 0)`, transform: `translateX(${((noise(i * 17) - 0.5) * 14).toFixed(2)}%)`, easing: 'steps(1)' };
        });
        next.animate([...cuts.map((_, i) => ({ transform: `translateX(${((noise(i * 29 + 1) - 0.5) * 5 * (1 - i / 9)).toFixed(2)}%)`, easing: 'steps(1)' })), { transform: 'none' }], { duration });
        for (const layer of next.querySelectorAll('.slide-punkte, .slide-inhalt')) torn(layer, duration * 1.25);
        return old.animate([{ clipPath: 'inset(0)', transform: 'none', easing: 'steps(1)' }, ...cuts, { clipPath: 'inset(50% 0)' }], { duration, fill: 'both' });
    },
    einschlag: (next, old, pace) => {
        const hit = 210 * pace;
        for (const layer of next.querySelectorAll('.slide-inhalt, .slide-grundbild')) {
            layer.animate([{ transform: 'scale(1.55)', opacity: 0 }, { transform: 'none', opacity: 1 }], { duration: hit, easing: 'cubic-bezier(0.7, 0, 1, 0.6)', fill: 'backwards' });
            torn(layer, 420 * pace, hit);
        }
        const jolt = [1, -0.8, 0.55, -0.35, 0.2, -0.1, 0].map((by, i) => ({ transform: `translate(${(by * 0.9).toFixed(2)}%, ${(by * (i % 2 ? -1.3 : 1.5)).toFixed(2)}%)` }));
        next.animate(jolt, { duration: 380 * pace, delay: hit });
        return old.animate([{ transform: 'none', opacity: 1 }, { transform: 'scale(1.1)', opacity: 0 }], { duration: hit, easing: 'ease-in', fill: 'both' });
    },
};

/* same blocks as SlideSteps */
const blocksOf = body => !body ? [] : [...body.children].flatMap(c => /^(UL|OL)$/.test(c.tagName) ? [...c.children] : [c])
    .filter(c => c.textContent.trim() || c.querySelector('img'));

/* ---------- slide dots ---------- */
const STRETCH = { '62.5%': 'extra-condensed', '150%': 'extra-expanded' };
function letters(element, box, budget) {
    const k = RASTER / box.width;
    const area = element.getBoundingClientRect();
    if (!area.width || !area.height) return null;
    const style = getComputedStyle(element);
    const size = parseFloat(style.fontSize) * k;
    const pad = size * 0.3;
    const sheet = Object.assign(document.createElement('canvas'), { width: Math.ceil(area.width * k + pad * 2), height: Math.ceil(area.height * k + pad * 2) });
    const g = sheet.getContext('2d', { willReadFrequently: true });
    g.font = `${style.fontWeight} ${STRETCH[style.fontStretch] ?? ''} ${size}px ${style.fontFamily}`;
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
    let [ink, nummer, pace] = ['', 0, 1];
    // kept for leaving
    let [inside, behind, shell, sign, ghost, ground, hidden] = [null, null, null, null, null, '', false];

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
            d.fillStyle = `rgb(${ink} / ${(level + 1) / LEVELS})`;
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
        const points = [...inside.querySelectorAll('.slide-body ul > li')].filter(p => !p.classList.contains('spaeter'));
        slide.classList.toggle('slide--gepunktet', !!inside.querySelector('.slide-body ul > li'));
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
        hidden = !box.width;
        if (hidden) return;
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

    /* ---------- old slide leaves ---------- */
    function keep() {
        inside = slide.querySelector('.slide-inhalt');
        behind = slide.querySelector('.slide-grundbild');
        sign = slide.querySelector('.slide-nummer')?.cloneNode(true);
        shell = slide.cloneNode(false);
        ground = getComputedStyle(slide).getPropertyValue('--grund').trim();
    }

    function copyOf(source) {
        const copy = source.cloneNode(false);
        [copy.width, copy.height] = [source.width, source.height];
        if (source.width && source.height) copy.getContext('2d').drawImage(source, 0, 0);
        return copy;
    }

    function drop() {
        ghost?.remove();
        ghost = null;
        slide?.getAnimations().filter(a => a.id !== 'grund').forEach(a => a.cancel());
    }

    function hold(again) {
        drop();
        if (!shell || !canvas || !frame.getBoundingClientRect().width) return;
        ghost = shell.cloneNode(false);
        ghost.classList.add('slide-geist');
        ghost.setAttribute('aria-hidden', 'true');
        ghost.setAttribute('inert', '');
        const old = part => part && (part.isConnected || again ? part.cloneNode(true) : part);
        ghost.append(...[old(behind), copyOf(canvas), old(inside), sign?.cloneNode(true)].filter(Boolean));
        frame.append(ghost);
    }

    const leaves = new MutationObserver(() => {
        const now = frame.querySelector('.slide:not(.slide-geist)');
        if (ghost || !now || !inside || inside.isConnected || now.dataset.folie === shown) return;
        if (isCalm()) return;
        if (now.dataset.uebergang === 'punkte')
            now.animate([{ backgroundColor: ground }, { backgroundColor: getComputedStyle(now).getPropertyValue('--grund').trim() }], { id: 'grund', duration: 700, easing: CROSS });
        else if (now.dataset.uebergang !== 'schnitt') hold(false);
    });
    leaves.observe(frame, { childList: true, subtree: true });

    function mark() {
        const upTo = slide.dataset.schritt;
        const fresh = [];
        blocksOf(slide.querySelector('.slide-body')).forEach((block, i) => {
            const later = upTo !== undefined && upTo !== '' && i >= +upTo;
            if (!later && block.classList.contains('spaeter')) fresh.push(block);
            block.classList.toggle('spaeter', later);
        });
        return fresh;
    }

    const rise = (block, delay) => block.animate([{ opacity: 0, transform: 'translateY(0.9em)' }, { opacity: 1, transform: 'none' }],
        { duration: 620 * pace, delay, easing: COME, fill: 'backwards' });

    function letIn(element, calm, wait) {
        if (element.classList.contains('da')) return;
        element.classList.add('da');
        if (!calm) element.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 400, delay: wait, fill: 'backwards', easing: 'ease-out' });
    }
    function words(wait) {
        const content = slide.querySelector('.slide-inhalt');
        if (content.classList.contains('da')) return;
        content.classList.add('da');
        const blocks = [...content.querySelectorAll('.slide-kopf, .slide-titel:not(.punktet), .slide-wer, .slide-unterschrift, .slide-pdf'),
            ...blocksOf(content.querySelector('.slide-body')).filter(b => !b.classList.contains('spaeter'))];
        blocks.forEach((block, i) => rise(block, wait + Math.min(i, 12) * 75 * pace));
    }
    function uncover(calm, wait) {
        clearTimeout(reveal);
        if (calm) letIn(slide.querySelector('.slide-inhalt'), true, 0);
        else words(wait);
        const images = [...slide.querySelectorAll('[data-punkte="bild"] img')].filter(i => i.complete);
        const show = () => images.forEach(i => letIn(i, calm, 0));
        if (calm) show();
        else reveal = setTimeout(show, length * 820);
    }

    const resized = new ResizeObserver(() => {
        if (!alive()) return;
        // was hidden before
        if (hidden && frame.getBoundingClientRect().width) return show();
        size();
        wake();
    });
    resized.observe(frame);
    function end() {
        resized.disconnect();
        leaves.disconnect();
        drop();
        cancelAnimationFrame(request);
        clearTimeout(reveal);
        stages.delete(frame);
    }

    /* every dot where it belongs */
    function jump() {
        move(FLIGHT * 9);
        settle();
    }

    function scatter(middle) {
        for (let i = 0; i < N; i++) {
            const [angle, far] = [i * 2.399963, middle ? 0.02 * noise(i) : 0.2 + 0.5 * noise(i + 60)];
            [x[i], y[i], b[i], s[i]] = [0.5 + Math.cos(angle) * far, HIGH / 2 + Math.sin(angle) * far, middle ? 0.9 : 0, 0.0024];
        }
    }

    function show(again = false) {
        slide = frame.querySelector('.slide:not(.slide-geist)');
        const found = slide?.querySelector('.slide-punkte');
        if (!found) return;
        if (found !== canvas) [canvas, g, still, sprites] = [found, found.getContext('2d'), null, []];
        const key = slide.dataset.folie;
        const number = +slide.dataset.nummer || 0;
        const turned = again || (shown !== null && shown !== key);
        const forward = again || number >= nummer;
        const way = turned ? slide.dataset.uebergang : 'punkte';
        pace = PACE[slide.dataset.tempo] ?? 1;
        length = (turned || shown === null ? FLIGHT : FLIGHT * 0.55) * pace;
        [shown, nummer] = [key, number];
        const tint = getComputedStyle(slide).getPropertyValue('--punkt').trim();
        if (tint !== ink) [ink, sprites, still] = [tint, [], null];
        [kind, phase] = [slide.dataset.bild ?? '', (+slide.dataset.nummer || 1) * 0.8];
        const calm = isCalm();
        lives = !calm && (kind === 'titel' || kind === 'schluss');
        size();
        if (!born) {
            born = true;
            for (let i = 0; i < N; i++) [x[i], y[i], b[i], s[i]] = [noise(i), noise(i + 4000) * HIGH, 0, 0.0022];
        }
        const moves = turned && !calm && WAYS[way];
        if (moves && !ghost) hold(again);
        if (turned && !moves) drop();
        if (again) slide.querySelector('.slide-inhalt').classList.remove('da');
        if (turned && !calm && way === 'einschlag') scatter(true);
        else if (again && way === 'punkte') scatter(false);
        mark();
        if (!calm) drift();
        place(performance.now());
        if (turned && way === 'einschlag') for (let i = 0; i < N; i++) wait[i] = 0.18 * noise(i + 77);
        slide.classList.add('slide--an');
        const cut = turned && way !== 'punkte' && way !== 'einschlag';
        if (calm || cut) jump();
        uncover(calm || way === 'schnitt' || (turned && (way === 'einschlag' || way === 'stoerung')), cut ? 220 * pace : 380 * pace);
        if (moves && ghost) {
            const leaving = ghost;
            moves(slide, leaving, pace, forward).finished.then(() => { if (ghost === leaving) drop(); }, () => { });
        }
        keep();
        wake();
    }

    function drift() {
        const image = slide.querySelector('.slide-grundbild img');
        if (image && !image.getAnimations().length)
            image.animate([{ transform: 'scale(1.02)' }, { transform: 'scale(1.14) translate(-1.2%, -1%)' }], { duration: 24000, direction: 'alternate', iterations: Infinity, easing: 'ease-in-out' });
    }

    return {
        show,
        step() {
            if (!slide?.isConnected) return;
            const fresh = mark();
            place(performance.now());
            if (hidden) return;
            jump();
            still = null;
            if (!isCalm()) fresh.forEach((block, i) => rise(block, i * 60));
            wake();
        },
    };
}

const stages = new WeakMap();
const faces = () => Promise.all([document.fonts.load('800 80px "Roboto Flex"', 'A1'), document.fonts.load('600 80px "Space Grotesk"', 'A1')]);
const fonts = () => Promise.race([faces(), new Promise(done => setTimeout(done, 1200))]).catch(() => { });

async function stageOf(frame) {
    await fonts();
    if (!frame?.isConnected) return null;
    if (!stages.has(frame)) stages.set(frame, stage(frame));
    return stages.get(frame);
}

/** Shows what the slide in this frame holds now; called after every change of it. */
export async function folie(frame) {
    (await stageOf(frame))?.show();
}

/** Lets in the points up to the one the slide names. */
export async function schritt(frame) {
    (await stageOf(frame))?.step();
}

/** Plays the way into this slide once more. */
export async function abspielen(frame) {
    (await stageOf(frame))?.show(true);
}
