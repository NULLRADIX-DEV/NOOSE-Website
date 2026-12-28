// The globe above the quick search: the land as dots, turning slowly while the search is open.

// one bit for each cell of 2.5 degrees, from the north pole down, land is set
const LAND = 'AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAf5//8AAAAAAAAAAAAAAAAAAA/v//8AA4AAAAAAAAAAAAAAAAAB//8AAAAAwAPgAAAAAAAAAAAAf/8AAAADgH/+AAAAAAAAfjfgP/4AAAAGD/////wAA///fjx4P/wAAfwB////////B/////4+H+DAB///////////A/////gMHwHADz//////////A////+BgBgAAPn/////////8AGD//+B+AAAAPn////////+AAIA///h/AAACFH///////wOAAAAP//7/gAAPH////////gMAAAAH////gAAD/////////8AAAAAD///8AAAB/////////4AAAAAD//v+AAAB/////////gAAAAAD//n8AAAB//Dn/////MAAAAAD///wAAAPhv/3////8MAAAAAB///AAAAPAt/z////IIAAAAAB///AAAAH8AP/////IwAAAAAA//+AAAAH+AP/////DgAAAAAAP/8AAAAP//P/////gAAAAAAAH/EAAAAf////////gAAAAAAAD4EAAAA////z////AAAAAAAAB4AAAAA////+H//+AAAAAAAAB8nAAAB////+D+/wAAAAAAAAAdg4AAB///78B8fgAAAAAAAAADgAAAB////4A4PggAAAAAAAAA4AAAB////AAwHgwAAAAAAAAAYeAAA////wAwFgQAAAAAAAAAP/gAA////wAAEAQAAAAAAAAAB/wAAP///wAAAAAAAAAAAAAAB/8AAAH//gAACHAAAAAAAAAAD/8AAAH//AAAEOgAAAAAAAAAD/+AAAD/+AAACOgAAAAAAAAAD//wAAD/8AAABEh4AAAAAAAAD//8AAB/8AAAAAA+AAAAAAAAD//8AAB/8AAAAAADAAAAAAAAB//4AAB/8AAAAAAAAAAAAAAAB//4AAB/8QAAAABsAAAAAAAAAf/4AAB/8wAAAAPsAAAAAAAAAP/wAAB/5wAAAA/+AAAAAAAAAP/wAAB/xgAAAD//AAAAAAAAAP/gAAB/wgAAAD//gAAAAAAAAP+AAAA/gAAAAD//gAAAAAAAAf+AAAA/gAAAAD//gAAAAAAAAf8AAAAfAAAAAD//gAAAAAAAAf4AAAAeAAAAACAfgAAAAAAAAfgAAAAAAAAAAAAPAAAAAAAAAfAAAAAAAAAAAAAEACAAAAAAA8AAAAAAAAAAAAACAEAAAAAAA8AAAAAAAAAAAAAAAIAAAAAAA8AAAAAAAAAAAAAAAAAAAAAAA4AAAAAAAAAAAAAAAAAAAAAAA4AAAAAAAAAAAAAAAAAAAAAAAYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADAAAAAAAAAf/gAAAAAAAAAAAHAAAAAP////////gAAAAAAAAfAAAD///////////gAAAAD///AAA////////////4AAH//////AP////////////+////////////////////////////////////////////////////////////////////////////////////////////////////////////////////////';
const [COLUMNS, ROWS] = [144, 72];
const RAD = Math.PI / 180;
// one turn in 48 seconds
const PACE = 360 / 48 * RAD;
const TILT = 18 * RAD;
const START = -20 * RAD;
// as many frames as a slow turn needs
const FRAME = 1000 / 40;

let dots = null;
function land() {
    if (dots) return dots;
    const bytes = Uint8Array.from(atob(LAND), c => c.charCodeAt(0));
    dots = [];
    for (let lat = -88; lat <= 88; lat += 3.2) {
        const around = Math.round(Math.cos(lat * RAD) * 112);
        for (let k = 0; k < around; k++) {
            const lon = k / around * 360;
            const cell = Math.floor((90 - lat) / 2.5) * COLUMNS + Math.floor(lon / 2.5);
            if (cell < ROWS * COLUMNS && bytes[cell >> 3] >> (7 - (cell & 7)) & 1) {
                dots.push([(lon - 180) * RAD, Math.cos(lat * RAD), Math.sin(lat * RAD)]);
            }
        }
    }
    return dots;
}

function draw(canvas, turn) {
    const [w, h] = [canvas.clientWidth, canvas.clientHeight];
    if (!w || !h) return;
    const density = Math.min(2, devicePixelRatio || 1);
    if (canvas.width !== Math.round(w * density) || canvas.height !== Math.round(h * density)) {
        [canvas.width, canvas.height] = [Math.round(w * density), Math.round(h * density)];
    }
    const g = canvas.getContext('2d');
    g.setTransform(density, 0, 0, density, 0, 0);
    g.clearRect(0, 0, w, h);
    g.fillStyle = '#fafafb';
    const radius = h / 2 - 12;
    const [sin, cos] = [Math.sin(TILT), Math.cos(TILT)];
    // the far side shines through, the near one gets brighter towards the middle
    const layers = [[-1, 0, 0.1, 0.7], [0, 0.35, 0.38, 0.8], [0.35, 0.7, 0.7, 1], [0.7, 1.01, 1, 1.15]].map(l => [...l, new Path2D()]);
    for (const [lon, flat, up] of land()) {
        const [x, deep] = [Math.sin(lon + turn) * flat, Math.cos(lon + turn) * flat];
        const [y, z] = [up * cos - deep * sin, up * sin + deep * cos];
        const [, , , size, path] = layers.find(([low, high]) => z >= low && z < high) ?? layers[0];
        const [px, py] = [w / 2 + x * radius, h / 2 - y * radius];
        const dot = size * radius / 78;
        path.moveTo(px + dot, py);
        path.arc(px, py, dot, 0, Math.PI * 2);
    }
    for (const [, , light, , path] of layers) {
        g.globalAlpha = light;
        g.fill(path);
    }
    // the rim, so the oceans belong to it
    g.globalAlpha = 0.22;
    for (let k = 0; k < 120; k++) {
        const angle = k / 120 * Math.PI * 2;
        g.beginPath();
        g.arc(w / 2 + Math.cos(angle) * (radius + 5), h / 2 + Math.sin(angle) * (radius + 5), 0.7, 0, Math.PI * 2);
        g.fill();
    }
    g.globalAlpha = 1;
}

/** Turns until the returned function is called; stands still for a calm page and in a hidden tab. */
export function turn(canvas) {
    const still = !!canvas.closest('.calm') || matchMedia('(prefers-reduced-motion: reduce)').matches;
    let [request, last, at] = [0, 0, START];
    const frame = now => {
        request = requestAnimationFrame(frame);
        if (now - last < FRAME) return;
        // a tab that comes back does not jump
        at += Math.min(0.1, (now - last) / 1000) * PACE;
        last = now;
        draw(canvas, at);
    };
    const run = () => {
        cancelAnimationFrame(request);
        if (!still && !document.hidden) request = requestAnimationFrame(frame);
    };
    const resized = new ResizeObserver(() => draw(canvas, at));
    resized.observe(canvas);
    document.addEventListener('visibilitychange', run);
    draw(canvas, at);
    run();
    return () => {
        cancelAnimationFrame(request);
        resized.disconnect();
        document.removeEventListener('visibilitychange', run);
    };
}
