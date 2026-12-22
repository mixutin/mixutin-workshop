// The black hole behind every page, plus the small motions. Light is followed through curved space for every pixel,
// so the ring over the top really is the back of the disk, seen because gravity bends the light around the hole.
const root = document.documentElement, calm = matchMedia("(prefers-reduced-motion: reduce)"), canvas = document.querySelector("#space");
const FRAGMENT = `precision highp float;
uniform vec2 size, look; uniform vec3 place; uniform float time, dim, tilt;
float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float hash3(vec3 p) { p = fract(p * .3183 + .1); p *= 17.; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float noise(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f); return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y); }
float cloud(vec2 p) { return noise(p) * .5 + noise(p * 2.1 + 7.) * .28 + noise(p * 4.3 + 3.) * .15 + noise(p * 8.7) * .07; }
mat2 turn(float a) { float c = cos(a), s = sin(a); return mat2(c, -s, s, c); }
vec3 sky(vec3 d) {
  vec3 c = vec3(0);
  for (int i = 0; i < 2; i++) { float k = i == 0 ? 38. : 80.; vec3 g = d * k, id = floor(g); float h = hash3(id + float(i) * 9.); if (h > (i == 0 ? .93 : .9)) { vec3 at = id + .5 + .3 * (vec3(hash3(id + 1.), hash3(id + 2.), hash3(id + 3.)) - .5); float s = smoothstep(i == 0 ? .16 : .2, 0., length(g - at)), w = .65 + .35 * sin(time * (1. + h * 3.) + h * 90.); c += s * w * mix(vec3(.65, .75, 1.), vec3(1., .86, .7), hash3(id + 5.)) * (i == 0 ? 1.5 : .7); } }
  float n = cloud(d.xy * 2.2 + d.z), m = cloud(d.yz * 1.7 - d.x + 4.); return c + vec3(.10, .07, .26) * n * n * m * 1.5 + vec3(.02, .08, .16) * m * m * .7;
}
vec4 disk(vec3 p, vec3 ray) {
  float r = length(p.xz); if (r < 2.5 || r > 8.) return vec4(0);
  float w = 2.6 / pow(r, 1.5), n = 0.;
  for (int i = 0; i < 2; i++) { float t = mod(time + float(i) * 11., 22.), k = 1. - abs(t / 11. - 1.); n += k * cloud((turn(t * w + float(i) * 2.) * p.xz) * 1.35 + float(i) * 19.); }
  float rings = .55 + .45 * noise(vec2(r * 7., 2.)), edge = smoothstep(2.5, 3., r) * smoothstep(8., 4.4, r), heat = clamp((8. - r) / 5.2, 0., 1.);
  float gas = edge * smoothstep(.16, .78, n) * rings; vec3 along = normalize(vec3(-p.z, 0., p.x)); float push = pow(1. / (1. - .62 / sqrt(r - 1.) * dot(along, -ray)), 3.);
  vec3 c = mix(vec3(.55, .10, .34), mix(vec3(1., .42, .10), vec3(1., .86, .62), smoothstep(.55, 1., heat)), smoothstep(.0, .5, heat));
  return vec4(c * gas * push * (1. + 3.4 * heat * heat), clamp(gas * 1.25, 0., .96));
}
void main() {
  vec2 p = (gl_FragCoord.xy - place.xy * size) / (size.y * place.z); p = turn(.2) * p;
  float a = tilt + look.y, b = time * .02 + look.x; vec3 at = vec3(0, 0, -15.), ray = normalize(vec3(p, 1.05));
  at.yz = turn(a) * at.yz; ray.yz = turn(a) * ray.yz; at.xz = turn(b) * at.xz; ray.xz = turn(b) * ray.xz;
  vec3 start = ray, c = vec3(0); float seen = 1., near = 99.; vec3 h = cross(at, ray); float h2 = dot(h, h); bool lost = false;
  if (h2 < 130.) for (int i = 0; i < 110; i++) {
    float r = length(at), s = clamp(r * .16, .04, 1.2); near = min(near, r); vec3 was = at;
    ray -= 1.5 * h2 * at / pow(r, 5.) * s; at += ray * s;
    if (was.y * at.y < 0.) { vec4 g = disk(mix(was, at, was.y / (was.y - at.y)), normalize(ray)); c += seen * g.rgb; seen *= 1. - g.a; if (seen < .02) break; }
    if (r < 1.) { lost = true; break; } if (r > 16. && dot(at, ray) > 0.) break;
  }
  else { vec3 side = at - ray * dot(at, ray); ray -= side / h2 * 2. * dot(-at, ray) / length(at); } // far from the hole one small bend is enough
  if (!lost && seen > .02) c += seen * sky(normalize(ray));
  c += vec3(1., .5, .2) * .10 * exp(-abs(sqrt(h2) - 2.6) * 1.1) * (lost ? .15 : 1.);
  c = 1. - exp(-c * 1.25); gl_FragColor = vec4(c * dim + (hash(gl_FragCoord.xy + time) - .5) / 255., 1.);
}`;

function blackHole() {
  const gl = canvas?.getContext("webgl", { alpha: false, antialias: false, powerPreference: "low-power" }); if (!gl) return null;
  const make = (type, text) => { const s = gl.createShader(type); gl.shaderSource(s, text); gl.compileShader(s); return s; }, prog = gl.createProgram();
  gl.attachShader(prog, make(gl.VERTEX_SHADER, "attribute vec2 p; void main() { gl_Position = vec4(p, 0, 1); }")); const frag = make(gl.FRAGMENT_SHADER, FRAGMENT); gl.attachShader(prog, frag); gl.linkProgram(prog);
  if (!gl.getProgramParameter(prog, gl.LINK_STATUS)) { console.warn("The black hole can't be drawn here:", gl.getShaderInfoLog(frag)); return null; }
  gl.useProgram(prog); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.bindAttribLocation(prog, 0, "p"); gl.vertexAttribPointer(gl.getAttribLocation(prog, "p"), 2, gl.FLOAT, false, 0, 0);
  const u = Object.fromEntries(["size", "look", "place", "time", "dim", "tilt"].map((n) => [n, gl.getUniformLocation(prog, n)]));
  const home = document.body.dataset.page === "home"; let quality = .8, now = null, mouse = [0, 0], eased = [0, 0], clock = 40, last = 0, slow = 0, fast = 0, frame = 0, dead = false;
  const mix = (a, b, t) => a.map((x, i) => x + (b[i] - x) * t);
  // x, y, size, brightness, tilt: where the hole is at the top of the page, and once you've scrolled past.
  function goal() { const tall = innerWidth < innerHeight * .95, t = Math.min(1, scrollY / (innerHeight * .9)), e = t * t * (3 - 2 * t);
    const top = home ? (tall ? [.52, .74, .62, 1, .15] : [.7, .54, .98, 1, .15]) : (tall ? [.75, .88, .42, .42, .3] : [.88, .74, .6, .46, .3]); return mix(top, tall ? [.8, .8, .5, .26, .75] : [.92, .5, .8, .3, .8], e); }
  function resize() { const most = 1.1e6, want = innerWidth * innerHeight * Math.min(devicePixelRatio, 1.5) ** 2 * quality ** 2, k = Math.min(devicePixelRatio, 1.5) * quality * Math.min(1, Math.sqrt(most / want)); canvas.width = Math.max(1, Math.round(innerWidth * k)); canvas.height = Math.max(1, Math.round(innerHeight * k)); gl.viewport(0, 0, canvas.width, canvas.height); }
  function draw() { gl.uniform2f(u.size, canvas.width, canvas.height); gl.uniform2f(u.look, eased[0], eased[1]); gl.uniform3f(u.place, now[0], now[1], now[2]); gl.uniform1f(u.dim, now[3]); gl.uniform1f(u.tilt, now[4]); gl.uniform1f(u.time, clock); gl.drawArrays(gl.TRIANGLES, 0, 3); }
  function tick(t) {
    const d = Math.min(100, t - last || 16); last = t; clock += d / 1000; now = mix(now, goal(), 1 - Math.exp(-d / 140)); eased = mix(eased, mouse, 1 - Math.exp(-d / 500)); draw();
    // Drops the resolution on slower graphics so scrolling stays smooth.
    if (d > 24) { if (++slow > 25 && quality > .3) { quality *= .8; slow = 0; resize(); } } else slow = Math.max(0, slow - .5);
    frame = requestAnimationFrame(tick);
  }
  const still = () => { now = goal(); if (!dead) draw(); };
  addEventListener("resize", () => { resize(); if (!frame) still(); }); addEventListener("scroll", () => { if (!frame && !document.hidden) still(); }, { passive: true });
  addEventListener("pointermove", (e) => { if (e.pointerType === "mouse") mouse = [(e.clientX / innerWidth - .5) * .22, (e.clientY / innerHeight - .5) * -.12]; });
  canvas.addEventListener("webglcontextlost", () => { dead = true; stop(); canvas.hidden = true; });
  function stop() { cancelAnimationFrame(frame); frame = 0; } function start() { if (!frame && !dead) { last = 0; frame = requestAnimationFrame(tick); } }
  now = goal(); resize(); draw(); canvas.classList.add("ready"); return { start, stop, still };
}

const hole = blackHole(), button = document.querySelector("#motion"); let saved = null; try { saved = localStorage.getItem("motion"); } catch { /* storage is blocked */ }
let moving = saved ? saved === "on" : !calm.matches;
function apply() { root.classList.toggle("still", !moving); root.classList.toggle("moving", moving); if (button) button.textContent = moving ? "Pause motion" : "Play motion"; if (moving && !document.hidden) hole?.start(); else { hole?.stop(); hole?.still(); } }
button?.addEventListener("click", () => { moving = !moving; try { localStorage.setItem("motion", moving ? "on" : "off"); } catch { /* it still works for this page */ } apply(); });
document.addEventListener("visibilitychange", apply); calm.addEventListener("change", () => { if (!saved) { moving = !calm.matches; apply(); } }); if (button) button.hidden = false; apply();

// Cards lean towards the pointer and catch its light.
for (const card of document.querySelectorAll("[data-tilt]")) {
  card.addEventListener("pointermove", (e) => { if (!moving || e.pointerType !== "mouse") return; const b = card.getBoundingClientRect(), x = (e.clientX - b.left) / b.width, y = (e.clientY - b.top) / b.height; card.style.setProperty("--x", `${x * 100}%`); card.style.setProperty("--y", `${y * 100}%`); card.style.setProperty("--rx", `${(.5 - y) * 5}deg`); card.style.setProperty("--ry", `${(x - .5) * 5}deg`); });
  card.addEventListener("pointerleave", () => { card.style.setProperty("--rx", "0deg"); card.style.setProperty("--ry", "0deg"); });
}
// Numbers count up the first time they're seen.
const seen = new IntersectionObserver((all) => { for (const { isIntersecting, target } of all) if (isIntersecting) { seen.unobserve(target); if (!moving) continue; const end = Number(target.textContent.replace(/\D/g, "")), from = performance.now(), step = (t) => { const k = Math.min(1, (t - from) / 1600), e = 1 - (1 - k) ** 4; target.textContent = Math.round(end * (moving ? e : 1)).toLocaleString("en-US"); if (k < 1 && moving) requestAnimationFrame(step); else target.textContent = end.toLocaleString("en-US"); }; requestAnimationFrame(step); } }, { threshold: .6 });
for (const n of document.querySelectorAll("[data-count]")) seen.observe(n);
