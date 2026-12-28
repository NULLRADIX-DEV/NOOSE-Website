// The pictures the swarm clips: photos from the protected addresses, dark sheets of paper and written slides.
const THUMB = 128;
const LONG_SIDE = 1600;
const KEEP = 24;

const cache = new Map();
function remember(key, value) {
    cache.delete(key);
    cache.set(key, value);
    if (cache.size > KEEP) cache.delete(cache.keys().next().value);
    return value;
}

const sized = (url, width) => `${url}${url.includes('?') ? '&' : '?'}w=${width}`;

async function load(url) {
    const image = new Image();
    image.src = url;
    await image.decode();
    return image;
}

function draw(canvas, image) {
    const scale = Math.min(1, LONG_SIDE / Math.max(image.naturalWidth, image.naturalHeight));
    canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
    canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
    canvas.getContext('2d').drawImage(image, 0, 0, canvas.width, canvas.height);
}

// an empty frame that says so
function unavailable(canvas) {
    [canvas.width, canvas.height, canvas.failed] = [1360, 1000, true];
    const g = canvas.getContext('2d');
    g.fillStyle = '#84848b';
    g.font = '500 56px Inter, sans-serif';
    [g.textAlign, g.textBaseline] = ['center', 'middle'];
    g.fillText('Bild nicht verfügbar', canvas.width / 2, canvas.height / 2);
    return canvas;
}

// small first, then the original into the same canvas
function photo(url, changed) {
    const canvas = document.createElement('canvas');
    const original = () => load(url).then(image => draw(canvas, image));
    if (!url) return Promise.resolve(unavailable(canvas));
    return load(sized(url, THUMB)).then(
        small => {
            draw(canvas, small);
            original().then(changed, () => { });
            return canvas;
        },
        () => original().then(() => canvas, () => {
            // try again next time
            cache.delete(url);
            return unavailable(canvas);
        }));
}

// a sheet of paper with the start of the text
function sheet(kind, title, meta, text) {
    const canvas = Object.assign(document.createElement('canvas'), { width: 780, height: 1040 });
    const g = canvas.getContext('2d');
    const [w, h] = [canvas.width, canvas.height];
    const [left, wide] = [76, w - 152];
    g.fillStyle = '#1b1b1e';
    g.fillRect(0, 0, w, canvas.height);
    g.fillStyle = '#fafafb';
    const write = (words, font, y, step, limit = 40) => {
        g.font = font;
        let row = '';
        for (const word of words.split(/\s+/)) {
            if (g.measureText(`${row} ${word}`).width > wide && row) {
                g.fillText(row, left, y);
                [row, y] = [word, y + step];
                if (--limit <= 0) return y;
            } else row = row ? `${row} ${word}` : word;
        }
        g.fillText(row, left, y);
        return y + step;
    };
    g.font = '800 34px "Roboto Flex", sans-serif';
    g.fillText('FIB', left, 96);
    g.font = '500 20px Inter, sans-serif';
    g.textAlign = 'right';
    g.fillText(kind, w - left, 96);
    g.textAlign = 'left';
    g.fillRect(left, 118, wide, 2);
    let y = write(title, '640 50px "Roboto Flex", sans-serif', 206, 56, 3);
    if (meta) y = write(meta, '400 24px Inter, sans-serif', y + 6, 34, 3);
    // every paragraph starts anew
    y += 36;
    for (const part of text ? text.split('\n').filter(Boolean) : []) if (y < h - 90) y = write(part, '400 30px Inter, sans-serif', y, 46, Math.floor((h - 90 - y) / 46)) + 14;
    return canvas;
}

// the grain of the large slides: a pattern of round dots
function grain(step, radius) {
    const dot = Object.assign(document.createElement('canvas'), { width: step * 2, height: step * 2 });
    const g = dot.getContext('2d');
    g.fillStyle = '#fafafb';
    for (const [x, y] of [[0.5, 0.5], [1.5, 0.5], [0, 1.5], [1, 1.5], [2, 1.5]]) {
        g.beginPath();
        g.arc(x * step, y * step, radius, 0, Math.PI * 2);
        g.fill();
    }
    return dot;
}

// a slide with its words, wide like the screen it is shown on
function slide(foot, title, text) {
    const canvas = Object.assign(document.createElement('canvas'), { width: 1360, height: 765, folie: true });
    const g = canvas.getContext('2d');
    const [w, h, left] = [canvas.width, canvas.height, 96];
    g.fillStyle = '#0c0c0d';
    g.fillRect(0, 0, w, h);
    g.fillStyle = '#fafafb';
    // the sea at the foot, as on the slide itself
    for (let row = 0; row < 11; row++) for (let x = 6 + row % 2 * 5; x < w; x += 11) {
        const swell = Math.sin(x / 210 + row * 0.34) + 0.5 * Math.sin(x / 104 - row * 0.22);
        g.globalAlpha = 0.08 + 0.05 * row * (swell + 1.6) / 3;
        g.beginPath();
        g.arc(x, h - 172 + row * 15 + swell * 14, 1.9, 0, Math.PI * 2);
        g.fill();
    }
    g.globalAlpha = 1;
    const lines = (words, font, wide, limit) => {
        g.font = font;
        const rows = [''];
        for (const word of words.split(/\s+/)) {
            const longer = rows.at(-1) ? `${rows.at(-1)} ${word}` : word;
            if (g.measureText(longer).width <= wide || !rows.at(-1)) rows[rows.length - 1] = longer;
            else if (rows.length < limit) rows.push(word);
            else {
                rows[rows.length - 1] += ' …';
                break;
            }
        }
        return rows;
    };
    const points = text.split('\n').filter(Boolean);
    // a title with a line below it is made of dots, over a longer text it stays plain
    const large = points.length < 2;
    const [size, step] = large ? [title.length > 22 ? 104 : 136, title.length > 22 ? 112 : 142] : [72, 82];
    const head = lines(title, `800 ${size}px "Roboto Flex", sans-serif`, w - left * 2, 3);
    let y = large ? h * 0.42 - (head.length - 1.4) * step / 2 : 170;
    const words = Object.assign(document.createElement('canvas'), { width: w, height: h });
    const written = words.getContext('2d');
    written.font = `800 ${size}px "Roboto Flex", sans-serif`;
    written.fillStyle = '#fafafb';
    for (const row of head) {
        written.fillText(row, left, y);
        y += step;
    }
    if (large) {
        written.globalCompositeOperation = 'source-in';
        written.fillStyle = written.createPattern(grain(8, 3.8), 'repeat');
        written.fillRect(0, 0, w, h);
    }
    g.drawImage(words, 0, 0);
    y -= large ? step * 0.45 : 10;
    g.fillStyle = '#c9c9cd';
    for (const point of points) for (const row of lines(point, '400 36px Inter, sans-serif', w - left * 2, 2)) {
        if (y > h - 150) break;
        g.fillText(row, left, y);
        y += 54;
    }
    g.fillStyle = '#84848b';
    g.font = '500 24px Inter, sans-serif';
    g.fillText(foot, left, h - 56);
    return canvas;
}

const fonts = () => Promise.all(['800 34px "Roboto Flex"', '800 136px "Roboto Flex"', '640 50px "Roboto Flex"', '500 20px Inter', '400 30px Inter']
    .map(font => document.fonts.load(font))).catch(() => { });

// changed: called when the large photo arrived
export function picture(shape, changed) {
    const { papier, url, art = '', title = '', meta = '', text = '' } = shape;
    const written = !papier && !url && !!shape.folie;
    const key = papier || written ? JSON.stringify([art, title, meta, text, written]) : url;
    const known = cache.get(key);
    if (known) return remember(key, known);
    return remember(key, written ? fonts().then(() => slide(art, title, text)) : papier ? fonts().then(() => sheet(art, title, meta, text))
        : photo(url, changed).then(canvas => Object.assign(canvas, { folie: !!shape.folie })));
}
