// The pictures the swarm clips: photos from the protected addresses and dark sheets of paper.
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

const fonts = () => Promise.all(['800 34px "Roboto Flex"', '640 50px "Roboto Flex"', '500 20px Inter', '400 30px Inter']
    .map(font => document.fonts.load(font))).catch(() => { });

// changed: called when the large photo arrived
export function picture(shape, changed) {
    const { papier, url, art = '', title = '', meta = '', text = '' } = shape;
    const key = papier ? JSON.stringify([art, title, meta, text]) : url;
    const known = cache.get(key);
    if (known) return remember(key, known);
    return remember(key, papier ? fonts().then(() => sheet(art, title, meta, text))
        : photo(url, changed).then(canvas => Object.assign(canvas, { folie: !!shape.folie })));
}
