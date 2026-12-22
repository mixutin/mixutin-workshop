// The black hole behind the app: the same light paths as on the website (site/public/space.js), for WPF.
// Compiled into hole.ps by build.ps1 when the Windows SDK is there: fxc /T ps_3_0 /E main
sampler2D grain : register(s0); // smooth noise that repeats, one value per pixel
float2 size : register(c0); float3 place : register(c1); float time : register(c2); float dim : register(c3); float tilt : register(c4); float2 look : register(c5);
float noise(float2 p) { return tex2Dlod(grain, float4(frac(p / 64), 0, 0)).r; }
float cloud(float2 p) { return noise(p) * .56 + noise(p * 2.1 + 7) * .29 + noise(p * 4.3 + 3) * .15; }
float2 turn(float2 p, float a) { float s, c; sincos(a, s, c); return float2(c * p.x + s * p.y, c * p.y - s * p.x); }
float hash(float3 p) { p = frac(p * .3183 + .1) * 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float3 star(float3 d, float k, float rare, float wide) {
  float3 g = d * k, id = floor(g); float h = hash(id); float3 at = id + .5 + .3 * (float3(hash(id + 1), hash(id + 2), hash(id + 3)) - .5);
  return step(rare, h) * smoothstep(wide, 0, length(g - at)) * (.65 + .35 * sin(time * (1 + h * 3) + h * 90)) * lerp(float3(.65, .75, 1), float3(1, .86, .7), hash(id + 5));
}
float4 disk(float3 p, float3 ray) {
  float r = length(p.xz), w = 2.6 / pow(r, 1.5), t1 = time % 22, t2 = (time + 11) % 22, k = 1 - abs(t1 / 11 - 1);
  float n = k * cloud(turn(p.xz, t1 * w) * 1.35 + 20) + (1 - k) * cloud(turn(p.xz, t2 * w + 2) * 1.35 + 39);
  float gas = smoothstep(2.5, 3, r) * smoothstep(8, 4.4, r) * smoothstep(.16, .78, n) * (.55 + .45 * noise(float2(r * 7, 2.5))), heat = saturate((8 - r) / 5.2);
  float3 along = normalize(float3(-p.z, 0, p.x)); float push = 1 / (1 + .62 / sqrt(max(r - 1, .1)) * dot(along, ray)); push = push * push * push;
  float3 c = lerp(float3(.55, .10, .34), lerp(float3(1, .42, .10), float3(1, .86, .62), smoothstep(.55, 1, heat)), smoothstep(0, .5, heat));
  return float4(c * gas * push * (1 + 3.4 * heat * heat), saturate(gas * 1.25) * .96);
}
float4 main(float2 uv : TEXCOORD) : COLOR {
  float2 p = float2(uv.x - place.x, place.y - uv.y) * size / (size.y * place.z); p = turn(p, -.2);
  float a = tilt + look.y, b = time * .02 + look.x; float3 at = float3(0, 0, -15), ray = normalize(float3(p, 1.05));
  at.yz = turn(at.yz, -a); ray.yz = turn(ray.yz, -a); at.xz = turn(at.xz, -b); ray.xz = turn(ray.xz, -b);
  float3 c = 0, h = cross(at, ray); float seen = 1, lost = 0, turns = 1, h2 = dot(h, h);
  if (h2 < 130) {
    [loop] for (int i = 0; i < 100; i++) {
      float r = length(at), s = clamp(r * .17, .05, 1.2); float3 was = at; ray -= 1.5 * h2 * at / pow(r, 5) * s; at += ray * s;
      if (was.y * at.y < 0) { float3 hit = lerp(was, at, was.y / (was.y - at.y)); float far = length(hit.xz); if (far > 2.5 && far < 8) { float4 g = disk(hit, normalize(ray)); c += seen * g.rgb * saturate(turns); seen *= 1 - g.a; turns -= .42; /* light that went around more often is too thin to draw cleanly */ } }
      if (r < 1) { lost = 1; break; }
      if (r > 16 && dot(at, ray) > 0) break;
    }
  } else { float3 side = at - ray * dot(at, ray); ray -= side / h2 * 2 * dot(-at, ray) / length(at); }
  ray = normalize(ray); float n = cloud(ray.xy * 2.2 + ray.z + 9), m = cloud(ray.yz * 1.7 - ray.x + 14);
  c += seen * (1 - lost) * (star(ray, 38, .93, .16) * 1.5 + star(ray, 80, .9, .2) * .7 + float3(.10, .07, .26) * n * n * m + float3(.02, .08, .16) * m * m * .7);
  c += float3(1, .5, .2) * .1 * exp(-abs(sqrt(h2) - 2.6) * 1.1) * (1 - .85 * lost);
  return float4((1 - exp(-c * 1.25)) * dim, 1);
}
