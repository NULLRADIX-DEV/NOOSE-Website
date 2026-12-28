// A heading is deciphered when its page comes in.
const GLYPHS = 'ABCDEFGHKLMNPRSTUVXYZ0123456789/+()il1!|';

export function decoder(calm) {
    let [decoding, cover] = [0, null];

    // The real text stays invisible and keeps its room, the changing characters sit on the final letters.
    function uncover() {
        cancelAnimationFrame(decoding);
        cover?.();
        cover = null;
    }
    function show(element) {
        uncover();
        const node = [...element.childNodes].find(n => n.nodeType === Node.TEXT_NODE && n.data.trim());
        if (calm() || !node) return;
        const base = element.getBoundingClientRect();
        const range = document.createRange();
        const layer = document.createElement('span');
        [layer.className, layer.ariaHidden] = ['schleier', 'true'];
        element.append(layer);
        // only glyphs that fit the gap, else they overlap
        const widths = [...GLYPHS].map(glyph => {
            const probe = document.createElement('span');
            probe.textContent = glyph;
            layer.append(probe);
            return [glyph, probe];
        }).map(([glyph, probe]) => [glyph, probe.getBoundingClientRect().width]);
        layer.replaceChildren();
        const fitting = slot => {
            const near = widths.filter(([, w]) => w <= slot * 1.06 && w >= slot * 0.6);
            return (near.length ? near : [[...widths].sort((a, b) => a[1] - b[1])[0]]).map(([glyph]) => glyph);
        };
        const cells = [...node.data].flatMap((char, i) => {
            if (/\s/.test(char)) return [];
            range.setStart(node, i);
            range.setEnd(node, i + 1);
            const box = range.getBoundingClientRect();
            const cell = document.createElement('span');
            cell.style.cssText = `left:${box.left - base.left}px;top:${box.top - base.top}px;width:${box.width}px;height:${box.height}px;line-height:${box.height}px`;
            layer.append(cell);
            return [{ cell, char, set: fitting(box.width) }];
        });
        element.classList.add('verschluesselt');
        cover = () => {
            layer.remove();
            element.classList.remove('verschluesselt');
        };
        const begin = performance.now();
        (function step(now) {
            const done = Math.min(1, (now - begin) / 520);
            cells.forEach(({ cell, char, set }, i) => { cell.textContent = i < done * cells.length ? char : set[Math.floor(Math.random() * set.length)]; });
            if (done < 1) decoding = requestAnimationFrame(step);
            else uncover();
        })(begin);
    }
    return { show, end: uncover };
}
