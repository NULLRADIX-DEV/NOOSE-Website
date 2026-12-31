// the full stop, share of the picture
const POINT = [0.698, 0.589];
const TURN = 2700;
const LEAD = 2.5;

const wait = ms => new Promise(done => setTimeout(done, ms));
const clamp = (value, from = 0, to = 1) => Math.min(to, Math.max(from, value));
const ease = u => u < 0.5 ? 4 * u * u * u : 1 - (-2 * u + 2) ** 3 / 2;
const still = () => !!document.querySelector('.nr.calm');

export function start(root, page, first) {
    const video = root.querySelector('video');
    const end = new AbortController();
    let [ahead, over] = [false, false];

    const call = name => page.invokeMethodAsync(name).catch(() => { /* circuit gone */ });
    async function close() {
        if (over) return;
        over = true;
        await fade(root);
        await call('Done');
    }
    video.addEventListener('timeupdate', () => {
        if (ahead || !(video.duration - video.currentTime < LEAD)) return;
        ahead = true;
        call('ToDashboard');
    }, { signal: end.signal });
    video.addEventListener('ended', async () => {
        if (over) return;
        over = true;
        if (!ahead) { ahead = true; await call('ToDashboard'); }
        root.dataset.ende = '';
        await arrived();
        try {
            await (still() ? fade(root) : turn(root, video));
        } catch { /* closes anyway */ }
        await call('Done');
    }, { signal: end.signal });
    video.addEventListener('error', close, { signal: end.signal });
    (async () => { if (first || !await play(video)) await gate(root, video); })();

    return {
        skip: close,
        dispose() { end.abort(); video.pause(); },
    };
}

// false means sound needs a click
async function play(video) {
    try { await video.play(); } catch (e) { return e.name !== 'NotAllowedError'; }
    return true;
}

// the first click brings the sound
function gate(root, video) {
    const [button, canvas] = [root.querySelector('.los'), root.querySelector('canvas')];
    const calm = still();
    const gone = () => 'ende' in root.dataset || !root.isConnected;
    root.dataset.wartet = '';
    button.focus({ preventScroll: true });

    let [width, height, ctx, dots, sparks, mouse, fired, heart] = [0, 0, null, [], [], null, 0, [0, 0]];
    function measure() {
        [width, height] = [root.clientWidth, root.clientHeight];
        ctx = fit(canvas, width, height);
        if (!fired) heart = middle();
        const size = Math.min(width * 0.155, height * 0.24, 210);
        const word = sheet(width, height);
        word.fillStyle = '#fff';
        word.textAlign = 'center';
        word.font = `800 ${size}px ${getComputedStyle(root).getPropertyValue('--display') || 'sans-serif'}`;
        word.fillText('Willkommen', width / 2, height * 0.33, width * 0.92);
        const homes = bright(word, width, height, width < 900 ? 2600 : 7500, 120);
        dots = homes.map(([hx, hy], i) => {
            const old = dots[i];
            return { hx, hy, x: old?.x ?? Math.random() * width, y: old?.y ?? Math.random() * height, vx: 0, vy: 0, own: Math.random() };
        });
    }
    function rocket(x, y, many, force) {
        for (let i = 0; i < many; i++) {
            const [angle, speed] = [Math.random() * Math.PI * 2, force * (0.25 + Math.random() * 0.75)];
            sparks.push({ x, y, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed, life: 1, fade: 0.6 + Math.random() * 0.8, size: 1 + Math.random() * 1.6 });
        }
    }
    const middle = () => { const at = button.getBoundingClientRect(); return [at.left + at.width / 2, at.top + at.height / 2]; };
    const end = new AbortController();
    addEventListener('resize', measure, { signal: end.signal });
    root.addEventListener('pointermove', event => { mouse = [event.clientX, event.clientY]; }, { signal: end.signal });
    measure();

    return new Promise(done => {
        async function light(event) {
            if (fired || event.target.closest('.ueberspringen')) return;
            fired = performance.now();
            const [x, y] = middle();
            delete root.dataset.wartet;
            for (const dot of dots) {
                const [dx, dy] = [dot.x - x, dot.y - y];
                const away = Math.hypot(dx, dy) || 1;
                const force = 500 + Math.random() * 1500;
                [dot.vx, dot.vy] = [dx / away * force + (Math.random() - 0.5) * 500, dy / away * force + (Math.random() - 0.5) * 500];
            }
            if (!calm) {
                rocket(x, y, 700, 1500);
                for (let i = 0; i < 7; i++) setTimeout(() => rocket(width * (0.1 + Math.random() * 0.8), height * (0.12 + Math.random() * 0.6), 170, 620), 70 + i * 95);
            }
            // inside the click
            await play(video);
            done();
        }
        root.addEventListener('click', light, { signal: end.signal });

        let [last, next] = [performance.now(), performance.now() + 900];
        const step = now => {
            const dt = Math.min(0.034, (now - last) / 1000);
            last = now;
            const since = fired ? (now - fired) / 1000 : 0;
            if (gone() || since > 2) {
                end.abort();
                ctx.clearRect(0, 0, width, height);
                return done();
            }
            ctx.globalCompositeOperation = 'destination-out';
            ctx.globalAlpha = 1;
            ctx.fillStyle = 'rgba(0,0,0,0.3)';
            ctx.fillRect(0, 0, width, height);
            ctx.globalCompositeOperation = 'source-over';
            ctx.fillStyle = '#fafafa';
            if (!fired && !calm && now > next) {
                next = now + 700 + Math.random() * 900;
                rocket(width * (0.06 + Math.random() * 0.88), height * (0.08 + Math.random() * 0.7), 90, 330);
            }
            // the button beats
            if (!fired && !calm) {
                const beat = now % 1900 / 1900;
                ctx.globalAlpha = 0.13 * (1 - beat) ** 2;
                ctx.beginPath();
                ctx.arc(...heart, 68 + 80 * (1 - (1 - beat) ** 3), 0, Math.PI * 2);
                ctx.fill();
            }
            for (const dot of dots) {
                if (fired) {
                    dot.vx *= 1 - 1.4 * dt;
                    dot.vy = dot.vy * (1 - 1.4 * dt) + 260 * dt;
                } else if (calm) {
                    [dot.x, dot.y] = [dot.hx, dot.hy];
                } else {
                    const pull = 26 + dot.own * 30;
                    dot.vx += (dot.hx - dot.x) * pull * dt;
                    dot.vy += (dot.hy - dot.y) * pull * dt;
                    if (mouse) {
                        const [dx, dy] = [dot.x - mouse[0], dot.y - mouse[1]];
                        const away = Math.hypot(dx, dy);
                        if (away < 110 && away > 0) {
                            const push = (1 - away / 110) * 5200 * dt / away;
                            dot.vx += dx * push;
                            dot.vy += dy * push;
                        }
                    }
                    dot.vx *= 1 - Math.min(0.9, 6.5 * dt);
                    dot.vy *= 1 - Math.min(0.9, 6.5 * dt);
                }
                dot.x += dot.vx * dt;
                dot.y += dot.vy * dt;
                ctx.globalAlpha = clamp((0.62 + 0.38 * Math.sin(now / 480 + dot.own * 40)) * (1 - since / 1.5));
                ctx.fillRect(dot.x, dot.y, 1.7, 1.7);
            }
            sparks = sparks.filter(spark => (spark.life -= spark.fade * dt) > 0);
            for (const spark of sparks) {
                spark.vx *= 1 - 1.5 * dt;
                spark.vy = spark.vy * (1 - 1.5 * dt) + 190 * dt;
                spark.x += spark.vx * dt;
                spark.y += spark.vy * dt;
                ctx.globalAlpha = spark.life;
                ctx.fillRect(spark.x, spark.y, spark.size, spark.size);
            }
            ctx.globalAlpha = 1;
            requestAnimationFrame(step);
        };
        requestAnimationFrame(step);
    });
}

function fade(root) {
    root.dataset.ende = '';
    return root.animate({ opacity: [1, 0] }, { duration: 380, easing: 'ease-out', fill: 'forwards' }).finished;
}

// the dashboard stands below
async function arrived() {
    for (let i = 0; i < 60; i++) {
        if (location.pathname === '/dashboard' && document.querySelector('#inhalt h1')?.getClientRects().length) break;
        await wait(50);
    }
    scrollTo({ top: 0, behavior: 'instant' });
    await wait(120);
}

function fit(canvas, width, height) {
    const ratio = Math.min(devicePixelRatio || 1, 2);
    [canvas.width, canvas.height] = [width * ratio, height * ratio];
    const ctx = canvas.getContext('2d');
    ctx.scale(ratio, ratio);
    return ctx;
}

function sheet(width, height) {
    const canvas = document.createElement('canvas');
    [canvas.width, canvas.height] = [width, height];
    return canvas.getContext('2d', { willReadFrequently: true });
}

// where the film lies in the window
function frame(video, width, height) {
    const [w, h] = [video.videoWidth || 16, video.videoHeight || 9];
    const cover = getComputedStyle(video).objectFit === 'cover';
    const by = (cover ? Math.max : Math.min)(width / w, height / h);
    return [(width - w * by) / 2, (height - h * by) / 2, w * by, h * by];
}

function bright(ctx, width, height, limit, floor) {
    const data = ctx.getImageData(0, 0, width, height).data;
    for (let step = 2; ; step++) {
        const found = [];
        for (let y = 0; y < height; y += step) {
            for (let x = 0; x < width; x += step) {
                const at = (y * width + x) * 4;
                const light = data[at] * data[at + 3] / 255;
                if (light > floor) found.push([x, y, light / 255]);
            }
        }
        found.step = step;
        if (found.length <= limit || step > 12) return found;
    }
}

// every visible word of the page
function words(width, height) {
    const ctx = sheet(width, height);
    ctx.fillStyle = '#fff';
    const range = document.createRange();
    for (const part of document.querySelectorAll('#kopf, #register, #inhalt, .leiste, #labels')) {
        const walk = document.createTreeWalker(part, NodeFilter.SHOW_TEXT);
        for (let node = walk.nextNode(); node; node = walk.nextNode()) {
            const box = node.parentElement;
            if (!node.data.trim() || !box.checkVisibility?.({ opacityProperty: true, visibilityProperty: true })) continue;
            const look = getComputedStyle(box);
            ctx.font = `${look.fontWeight} ${look.fontSize} ${look.fontFamily}`;
            for (const word of node.data.matchAll(/\S+/g)) {
                range.setStart(node, word.index);
                range.setEnd(node, word.index + word[0].length);
                const at = range.getBoundingClientRect();
                if (at.width < 2 || at.bottom < 0 || at.top > height || at.left > width) continue;
                ctx.fillText(word[0], at.left, at.top + at.height * 0.77, at.width);
            }
        }
    }
    return ctx;
}

// the letters burst and land as the dashboard
function turn(root, video) {
    const canvas = root.querySelector('canvas');
    const ground = root.querySelector('.grund');
    const [width, height] = [root.clientWidth, root.clientHeight];
    const ctx = fit(canvas, width, height);

    const limit = width < 900 ? 5000 : 13000;
    const lies = frame(video, width, height);
    const film = sheet(width, height);
    film.drawImage(video, ...lies);
    const from = bright(film, width, height, limit, 70);
    const goals = bright(words(width, height), width, height, limit, 90);
    if (!from.length || !goals.length) return fade(root);

    const [cx, cy] = [lies[0] + lies[2] * POINT[0], lies[1] + lies[3] * POINT[1]];
    const far = Math.hypot(width, height);
    const loose = list => list.map(one => [one[0] + Math.random() * width * 0.35, one]).sort((a, b) => a[0] - b[0]).map(pair => pair[1]);
    const [starts, ends] = [loose(from), loose(goals)];
    const count = Math.max(starts.length, ends.length);
    const dots = Array.from({ length: count }, (_, i) => {
        const [x, y, light] = starts[Math.floor(i * starts.length / count)];
        const [tx, ty] = ends[Math.floor(i * ends.length / count)];
        const away = Math.hypot(x - cx, y - cy);
        const angle = Math.atan2(y - cy, x - cx) + 0.7 + Math.random() * 0.9;
        const reach = far * (0.16 + Math.random() * 0.4);
        return {
            x, y, tx, ty, light,
            vx: cx + Math.cos(angle) * reach, vy: cy + Math.sin(angle) * reach,
            late: away / far * 620 + Math.random() * 90,
            long: 1450 + Math.random() * 480,
            near: Math.random() ** 5 * 4.5,
        };
    });

    video.style.transition = 'none';
    return new Promise(done => {
        let begun = 0;
        const guard = setTimeout(done, TURN + 3000);
        const step = now => {
            begun ||= now;
            const t = now - begun;
            // trails that stay see-through
            ctx.globalCompositeOperation = 'destination-out';
            ctx.fillStyle = `rgba(0,0,0,${t < 60 ? 1 : 0.34})`;
            ctx.fillRect(0, 0, width, height);
            ctx.globalCompositeOperation = 'source-over';
            video.style.opacity = clamp(1 - t / 180);

            const open = ease(clamp((t - 950) / 1250));
            const hole = open * far * 1.15;
            const mask = open > 0 ? `radial-gradient(circle at ${cx}px ${cy}px, transparent ${hole}px, #000 ${hole + 60 + open * 420}px)` : 'none';
            ground.style.maskImage = mask;

            const pulse = clamp(t / 520);
            if (pulse < 1) {
                const glow = ctx.createRadialGradient(cx, cy, 0, cx, cy, 30 + pulse * 260);
                glow.addColorStop(0, `rgba(255,255,255,${0.85 * (1 - pulse)})`);
                glow.addColorStop(1, 'rgba(255,255,255,0)');
                ctx.fillStyle = glow;
                ctx.fillRect(cx - 300, cy - 300, 600, 600);
            }
            const ring = clamp(t / 900);
            if (ring < 1) {
                ctx.strokeStyle = `rgba(255,255,255,${0.5 * (1 - ring) ** 2})`;
                ctx.lineWidth = 1 + 5 * (1 - ring);
                ctx.beginPath();
                ctx.arc(cx, cy, 12 + ring * far * 0.85, 0, Math.PI * 2);
                ctx.stroke();
            }

            ctx.fillStyle = '#fafafa';
            for (const dot of dots) {
                const u = clamp((t - dot.late) / dot.long);
                const e = ease(u);
                const [a, b, c] = [(1 - e) * (1 - e), 2 * (1 - e) * e, e * e];
                const size = from.step * 0.95 * (1 - e) + 1.15 * e + Math.sin(Math.PI * e) * dot.near;
                const alpha = (dot.light + (0.92 - dot.light) * e) * (u > 0.86 ? (1 - u) / 0.14 : 1) / (1 + Math.sin(Math.PI * e) * dot.near * 0.3);
                if (alpha < 0.02) continue;
                ctx.globalAlpha = alpha;
                ctx.fillRect(a * dot.x + b * dot.vx + c * dot.tx - size / 2, a * dot.y + b * dot.vy + c * dot.ty - size / 2, size, size);
            }
            ctx.globalAlpha = 1;
            if (t < TURN) return void requestAnimationFrame(step);
            clearTimeout(guard);
            done();
        };
        requestAnimationFrame(step);
    });
}
