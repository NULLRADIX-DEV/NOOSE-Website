// The particle clock. Each full minute it swaps particles with the big picture, a click adds the seconds.
const [STEP, SIZE, FONT] = [1.15, 1.05, 23];
const [SPRING, DAMP, PUSH, REACH] = [90, 9, 6000, 34];
const TAU = Math.PI * 2;
const ease = t => t < 0.5 ? 4 * t ** 3 : 1 - (-2 * t + 2) ** 3 / 2;

export function uhr(button, canvas, swarm, isCalm) {
    const g = canvas.getContext('2d');
    let seconds = false;
    try { seconds = localStorage.getItem('uhr-sekunden') === 'ja'; } catch { /* without then */ }
    const end = new AbortController();
    let [slots, strays, request, last, split] = [[], [], 0, 0, 0];
    const pointer = { x: 0, y: 0, on: false };
    const glyphs = new Map();

    // a digit as dot grid, sampled from the brand font
    function glyph(char) {
        if (glyphs.has(char)) return glyphs.get(char);
        const [w, h] = [FONT, FONT * 1.2];
        const scale = 4;
        const c = Object.assign(document.createElement('canvas'), { width: w * scale, height: h * scale });
        const q = c.getContext('2d', { willReadFrequently: true });
        q.scale(scale, scale);
        q.font = `640 ${FONT}px "Roboto Flex", sans-serif`;
        [q.textAlign, q.textBaseline] = ['center', 'middle'];
        q.fillText(char, w / 2, h / 2);
        const data = q.getImageData(0, 0, c.width, c.height).data;
        const points = [];
        for (let y = STEP / 2; y < h; y += STEP) for (let x = STEP / 2; x < w; x += STEP) if (data[(Math.floor(y * scale) * c.width + Math.floor(x * scale)) * 4 + 3] > 110) points.push([x - w / 2, y - h / 2]);
        points.sort(() => Math.random() - 0.5);
        glyphs.set(char, points);
        return points;
    }
    const wide = char => char === ':' ? FONT * 0.3 : FONT * 0.58;
    const text = () => { const d = new Date(); return [d.getHours(), d.getMinutes(), ...(seconds ? [d.getSeconds()] : [])].map(n => String(n).padStart(2, '0')).join(':'); };

    // centre of each place, set right to left so the corner stays
    function centers(chars) {
        const box = button.getBoundingClientRect();
        let right = box.right;
        const at = [];
        for (let i = chars.length - 1; i >= 0; i--) {
            right -= wide(chars[i]);
            at[i] = [right + wide(chars[i]) / 2, box.top + box.height / 2];
        }
        return at;
    }

    const dot = (x, y, a = 1) => ({ x, y, tx: x, ty: y, ox: 0, oy: 0, vx: 0, vy: 0, a, ta: a, fly: null });
    // arc to the target, the further the higher
    function fly(p, tx, ty, { wait = 0, time = 0.5, arc = 0.3, gone = false } = {}) {
        const [x, y] = [p.x + p.ox, p.y + p.oy];
        const [dx, dy] = [tx - x, ty - y];
        const bend = (Math.random() - 0.35) * arc * 2;
        Object.assign(p, { tx, ty, ox: 0, oy: 0, vx: 0, vy: 0, fly: { x, y, cx: x + dx / 2 + dy * bend, cy: y + dy / 2 - Math.abs(dx) * bend - 9 * Math.random(), t: -wait, time: time * (0.8 + 0.4 * Math.random()), gone } });
    }

    // big: particles come from the large picture and old ones return
    function fill(slot, char, [cx, cy], big) {
        const points = glyph(char);
        const old = slot.dots;
        slot.dots = [];
        slot.char = char;
        const far = big ? swarm.orte(points.length + old.length) : [];
        if (big && far.length) {
            for (const p of old) {
                const [x, y] = far.pop();
                fly(p, x, y, { wait: 0.25 + Math.random() * 0.6, time: 1.25, arc: 0.34, gone: true });
                strays.push(p);
            }
            for (const [dx, dy] of points) {
                const [x, y] = far.pop();
                const p = dot(x, y);
                fly(p, cx + dx, cy + dy, { wait: Math.random() * 0.5, time: 1.15, arc: 0.34 });
                slot.dots.push(p);
            }
            return;
        }
        points.forEach(([dx, dy], i) => {
            // short of dots: borrow from a neighbour
            const near = slots[Math.floor(Math.random() * slots.length)]?.dots;
            const from = old[i] ?? near?.[Math.floor(Math.random() * near.length)];
            const p = old[i] ?? dot(from ? from.x : cx, from ? from.y : cy);
            fly(p, cx + dx, cy + dy, { wait: Math.random() * 0.06, time: 0.34, arc: 0.6 });
            slot.dots.push(p);
        });
        for (const p of old.slice(points.length)) {
            const near = slots[Math.floor(Math.random() * slots.length)];
            const at = near?.dots[Math.floor(Math.random() * near.dots.length)] ?? p;
            fly(p, at.tx, at.ty, { time: 0.42, arc: 0.55, gone: true });
            strays.push(p);
        }
    }

    function set(next, { still = false, big = false } = {}) {
        const chars = [...next];
        const at = centers(chars);
        const calm = still || isCalm() || !swarm.orte(1).length;
        while (slots.length > chars.length) {
            const { dots } = slots.pop();
            const far = swarm.orte(dots.length);
            if (!calm) dots.forEach((p, i) => { fly(p, ...far[i], { wait: Math.random() * 0.25, time: 1.1, arc: 0.34, gone: true }); strays.push(p); });
        }
        chars.forEach((char, i) => {
            const fresh = !slots[i];
            const slot = slots[i] ??= { char: '', dots: [], at: at[i] };
            const moved = slot.at[0] !== at[i][0] || slot.at[1] !== at[i][1];
            if (calm) {
                Object.assign(slot, { char, at: at[i], dots: glyph(char).map(([dx, dy]) => dot(at[i][0] + dx, at[i][1] + dy)) });
                return;
            }
            const [dx, dy] = [at[i][0] - slot.at[0], at[i][1] - slot.at[1]];
            slot.at = at[i];
            if (slot.char !== char) fill(slot, char, at[i], big || fresh);
            else if (moved) for (const p of slot.dots) fly(p, p.tx + dx, p.ty + dy, { wait: i * 0.03 + Math.random() * 0.08, time: 0.7, arc: 0.25 });
        });
        if (calm) strays = [];
        if (big && !calm) swarm.hit(0.22);
        wake();
    }

    function advance(p, dt) {
        if (p.fly) {
            const f = p.fly;
            f.t += dt;
            if (f.t < 0) return true;
            const t = Math.min(1, f.t / f.time);
            const e = ease(t);
            const [px, py] = [p.x, p.y];
            p.x = (1 - e) ** 2 * f.x + 2 * e * (1 - e) * f.cx + e * e * p.tx;
            p.y = (1 - e) ** 2 * f.y + 2 * e * (1 - e) * f.cy + e * e * p.ty;
            [p.dx, p.dy] = [p.x - px, p.y - py];
            if (f.gone) p.a = 1 - Math.max(0, t - 0.7) / 0.3;
            if (t < 1) return true;
            [p.dx, p.dy] = [0, 0];
            p.dead = f.gone;
            p.fly = null;
            return true;
        }
        let [ax, ay] = [-SPRING * p.ox, -SPRING * p.oy];
        if (pointer.on) {
            const [dx, dy] = [p.x + p.ox - pointer.x, p.y + p.oy - pointer.y];
            const far = Math.hypot(dx, dy) || 1;
            if (far < REACH) {
                const push = PUSH * (1 - far / REACH) ** 2 / far;
                [ax, ay] = [ax + dx * push, ay + dy * push];
            }
        }
        const damp = Math.exp(-DAMP * dt);
        p.vx = (p.vx + ax * dt) * damp;
        p.vy = (p.vy + ay * dt) * damp;
        p.ox += p.vx * dt;
        p.oy += p.vy * dt;
        return Math.abs(p.vx) + Math.abs(p.vy) > 1.5 || Math.abs(p.ox) + Math.abs(p.oy) > 0.15;
    }

    function paint(color, shift) {
        g.fillStyle = color;
        g.strokeStyle = color;
        g.lineWidth = SIZE;
        for (const p of [...slots.flatMap(s => s.dots), ...strays]) {
            const [x, y] = [p.x + p.ox + shift, p.y + p.oy];
            const speed = p.fly ? Math.hypot(p.dx ?? 0, p.dy ?? 0) : 0;
            if (p.fly && p.fly.t < 0 && Math.hypot(p.x - p.tx, p.y - p.ty) > 200) continue;
            g.globalAlpha = p.a;
            if (speed > 2.5) {
                // flying dots draw a short streak
                const long = Math.min(18, speed * 1.6) / speed;
                g.globalAlpha = p.a * 0.75;
                g.beginPath();
                g.moveTo(x - p.dx * long, y - p.dy * long);
                g.lineTo(x, y);
                g.stroke();
            } else g.fillRect(x - SIZE / 2, y - SIZE / 2, SIZE, SIZE);
        }
        g.globalAlpha = 1;
    }

    function frame(now) {
        request = 0;
        const [w, h] = [innerWidth, innerHeight];
        const density = Math.min(2, devicePixelRatio || 1);
        if (canvas.width !== Math.round(w * density) || canvas.height !== Math.round(h * density)) [canvas.width, canvas.height] = [Math.round(w * density), Math.round(h * density)];
        const passed = Math.min(0.6, last ? (now - last) / 1000 : 1 / 60);
        last = now;
        const steps = Math.max(1, Math.ceil(passed * 60));
        let busy = false;
        const flying = strays.length + slots.reduce((n, s) => n + s.dots.filter(p => p.fly).length, 0);
        for (let k = 0; k < steps; k++) {
            busy = false;
            for (const slot of slots) for (const p of slot.dots) busy = advance(p, passed / steps) || busy;
            for (const p of strays) busy = advance(p, passed / steps) || busy;
        }
        strays = strays.filter(p => !p.dead);
        const landed = flying > 60 && !strays.length && !slots.some(s => s.dots.some(p => p.fly));
        if (landed) split = 1;
        split = Math.max(0, split - passed * 5);
        g.setTransform(density, 0, 0, density, 0, 0);
        g.clearRect(0, 0, w, h);
        if (split > 0.02 && !isCalm()) {
            paint('rgba(255,60,60,0.55)', -1.8 * split);
            paint('rgba(60,220,255,0.55)', 1.8 * split);
        }
        paint('#fafafb', 0);
        if (busy || split > 0) request = requestAnimationFrame(frame);
        else last = 0;
    }
    function wake() { request ||= requestAnimationFrame(frame); }

    function name() {
        const d = new Date();
        button.setAttribute('aria-label', `${d.getHours()}:${String(d.getMinutes()).padStart(2, '0')} Uhr, Sekunden ${seconds ? 'ausblenden' : 'einblenden'}`);
        button.setAttribute('aria-pressed', String(seconds));
        button.style.width = `${[...text()].reduce((sum, char) => sum + wide(char), 0)}px`;
    }
    let shown = '';
    function tick() {
        clearTimeout(tick.timer);
        // nothing runs while hidden
        if (end.signal.aborted || document.hidden) return;
        const now = text();
        if (now !== shown && button.offsetParent) {
            const minute = shown.slice(0, 5) !== now.slice(0, 5);
            name();
            set(now, { big: minute });
            shown = now;
        }
        tick.timer = setTimeout(tick, 1000 - new Date().getMilliseconds() + 8);
    }
    button.onclick = () => {
        seconds = !seconds;
        try { localStorage.setItem('uhr-sekunden', seconds ? 'ja' : ''); } catch { /* until reload */ }
        name();
        // one breath, then the seconds fly in
        if (!isCalm()) for (const slot of slots) for (const p of slot.dots) {
            const [angle, force] = [Math.random() * TAU, 160 * Math.random()];
            [p.vx, p.vy] = [Math.cos(angle) * force, Math.sin(angle) * force];
        }
        shown = text();
        set(shown);
    };
    addEventListener('pointermove', event => {
        const box = button.getBoundingClientRect();
        const inside = event.pointerType !== 'touch' && event.clientX > box.left - 30 && event.clientY > box.top - 30;
        if (!inside && !pointer.on) return;
        Object.assign(pointer, { x: event.clientX, y: event.clientY, on: inside });
        wake();
    }, { passive: true, signal: end.signal });
    addEventListener('resize', () => { if (button.offsetParent) set(text(), { still: true }); }, { signal: end.signal });
    document.addEventListener('visibilitychange', () => {
        if (document.hidden || !button.offsetParent) return;
        shown = text();
        set(shown, { still: true });
        tick();
    }, { signal: end.signal });
    name();
    // wait for font and picture, the clock is made of them
    document.fonts.load(`640 ${FONT}px "Roboto Flex"`, '0123456789:').then(() => setTimeout(tick, 700));
    return {
        neu: () => { if (button.offsetParent) set(text(), { still: isCalm() }); },
        end() {
            end.abort();
            clearTimeout(tick.timer);
            cancelAnimationFrame(request);
            g.setTransform(1, 0, 0, 1, 0, 0);
            g.clearRect(0, 0, canvas.width, canvas.height);
            button.onclick = null;
            button.style.width = '';
        },
    };
}
