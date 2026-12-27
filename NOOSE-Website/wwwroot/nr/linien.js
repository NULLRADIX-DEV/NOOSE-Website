// line helpers shared by thread and face
export const mix = (a, b, t) => a + (b - a) * t;
export const clamp = (value, low, high) => Math.max(low, Math.min(high, value));

// smooth line through points
export function curve(points) {
    const result = [];
    for (let i = 0; i < points.length - 1; i++) {
        const [a, b, c, d] = [points[i - 1] ?? points[i], points[i], points[i + 1], points[i + 2] ?? points[i + 1]];
        for (let k = 0; k < 16; k++) {
            const t = k / 16;
            const at = n => 0.5 * (2 * b[n] + (c[n] - a[n]) * t + (2 * a[n] - 5 * b[n] + 4 * c[n] - d[n]) * t * t
                + (3 * b[n] - a[n] - 3 * c[n] + d[n]) * t * t * t);
            result.push([at(0), at(1)]);
        }
    }
    result.push(points[points.length - 1]);
    return result;
}

export const arc = (cx, cy, rx, ry, from, to, count = 24) => Array.from({ length: count + 1 }, (_, i) => {
    const angle = mix(from, to, i / count);
    return [cx + Math.cos(angle) * rx, cy + Math.sin(angle) * ry];
});
