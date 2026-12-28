// What every drawing on the graphics card shares: sums with matrices, dots and faces.
export const TAU = Math.PI * 2;
export const VOID = [12 / 255, 12 / 255, 13 / 255];

export const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
export const soft = t => t < 0.5 ? 4 * t * t * t : 1 - (-2 * t + 2) ** 3 / 2;

/* ---------- sums with matrices, column by column ---------- */
export const product = (a, b) => {
    const out = new Float32Array(16);
    for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) out[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k];
    return out;
};
export const lens = (fov, aspect, near, far) => {
    const f = 1 / Math.tan(fov / 2);
    return new Float32Array([f / aspect, 0, 0, 0, 0, f, 0, 0, 0, 0, (far + near) / (near - far), -1, 0, 0, 2 * far * near / (near - far), 0]);
};
export const minus = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
export const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
export const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
export const unit = a => { const l = Math.hypot(...a) || 1; return a.map(v => v / l); };
export const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
export const facing = (eye, look) => {
    const z = unit(minus(eye, look));
    const x = unit(cross([0, 1, 0], z));
    const y = cross(z, x);
    return new Float32Array([x[0], y[0], z[0], 0, x[1], y[1], z[1], 0, x[2], y[2], z[2], 0, -dot(x, eye), -dot(y, eye), -dot(z, eye), 1]);
};
// turned about the upright axis, then scaled
export const stood = (x, y, z, turn = 0, sx = 1, sy = sx, sz = sx) => {
    const [c, s] = [Math.cos(turn), Math.sin(turn)];
    return new Float32Array([c * sx, 0, -s * sx, 0, 0, sy, 0, 0, s * sz, 0, c * sz, 0, x, y, z, 1]);
};

/* ---------- the two programs ---------- */
export const DOTS = [`
attribute vec4 a;
uniform mat4 view, model;
uniform vec4 look; // size, light, smallest, largest
uniform vec4 torch; // place, strength, side ratio
uniform vec2 mist;
varying float light, size;
void main() {
    vec4 p = view * model * vec4(a.xyz, 1.0);
    gl_Position = p;
    float s = look.x / p.w;
    size = clamp(s, look.z, look.w);
    vec2 d = (p.xy / p.w - torch.xy) * vec2(torch.w, 1.0);
    float near = exp(-dot(d, d) * 9.0) * torch.z;
    light = a.w * look.y * mix(1.0, 0.45, smoothstep(mist.x, mist.y, p.w)) * (1.0 + near) * min(1.0, 0.35 + 0.65 * s / look.z);
    gl_PointSize = size + 1.0;
}`, `
precision mediump float;
varying float light, size;
void main() {
    float r = length(gl_PointCoord - 0.5) * (size + 1.0);
    float a = clamp(light, 0.0, 1.0) * clamp(size * 0.5 + 0.5 - r, 0.0, 1.0);
    gl_FragColor = vec4(vec3(0.98, 0.98, 0.984) * a, a);
}`];
export const FACES = [`
attribute vec4 a; // place across and up, place in the picture
uniform mat4 view, model;
varying vec2 at;
void main() { gl_Position = view * model * vec4(a.xy, 0.0, 1.0); at = a.zw; }`, `
precision mediump float;
uniform sampler2D words;
uniform vec4 tone; // colour, or light of the words in the last place
uniform float written;
varying vec2 at;
void main() {
    if (written > 0.5) { float a = texture2D(words, at).a * tone.a; gl_FragColor = vec4(vec3(0.98, 0.98, 0.984) * a, a); }
    else gl_FragColor = vec4(tone.rgb * tone.a, tone.a);
}`];

/** A program with the places of its inputs. */
export function build(gl, [vertex, fragment], names) {
    const program = gl.createProgram();
    for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, fragment]]) {
        const shader = gl.createShader(type);
        gl.shaderSource(shader, source);
        gl.compileShader(shader);
        gl.attachShader(program, shader);
    }
    gl.bindAttribLocation(program, 0, 'a');
    gl.linkProgram(program);
    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error('no program');
    return { program, ...Object.fromEntries(names.map(name => [name, gl.getUniformLocation(program, name)])) };
}
