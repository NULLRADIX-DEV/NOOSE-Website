// Pictures only the public pages draw.
const word = { points: null };

// the letters out of the brand font, as a grid of dots
function letters() {
    if (word.points) return word.points;
    const [w, h] = [600, 340];
    const c = Object.assign(document.createElement('canvas'), { width: w, height: h });
    const g = c.getContext('2d', { willReadFrequently: true });
    g.font = '900 330px "Roboto Flex", sans-serif';
    g.textAlign = 'center';
    g.fillText('FIB', w / 2, 285);
    const data = g.getImageData(0, 0, w, h).data;
    const points = [];
    for (let y = 0; y < h; y += 4) for (let x = 0; x < w; x += 4) if (data[(y * w + x) * 4 + 3] > 120) points.push([x / w - 0.5, y / h - 0.5]);
    // drawn with a stand-in before the font is there
    if (document.fonts.check('900 330px "Roboto Flex"')) word.points = points;
    return points;
}

const schriftzug = () => ({
    kind: 'statistik',
    punkte(w, h) {
        const wide = Math.min(w * 0.92, h * 1.5);
        return letters().map(([x, y], i) => [w / 2 + x * wide + Math.sin(i * 12.9) * 1.1, h * 0.46 + y * wide * 0.567 + Math.cos(i * 7.7) * 1.1, 0.55 + 0.45 * Math.abs(Math.sin(i * 3.1)), 1.8]);
    },
});

export const ZEICHEN = { schriftzug };
