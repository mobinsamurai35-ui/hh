// The whole interface is one forged object. This file draws it.
//
// One distance field describes the metal of a piece: a medallion with three bars grown out of it, a boss bar,
// or the frame of a window. Everything else is read from that same field, which is what ties it together:
//   the bevel of the metal, the wells the light runs in, the emblem etched into the glass, and whatever the
//   being you carry makes grow out of the metal: frost, flame, coral, burnt paper.
// Light starts in the emblem and travels outwards along the metal, so the bars are fed by it.
//
// Written in the part of HLSL that is also GLSL once a few names are mapped, so the web preview runs this very file.
// p is in pixels, y up. All literals are floats for GLSL.

float hash1(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
float2 hash2(float2 p) { float n = hash1(p); return float2(n, hash1(p + n + 17.17)); }

float vnoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash1(i), hash1(i + float2(1.0, 0.0)), f.x),
                lerp(hash1(i + float2(0.0, 1.0)), hash1(i + float2(1.0, 1.0)), f.x), f.y);
}

float fbm(float2 p)
{
    float v = 0.5 * vnoise(p);
    p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.03;
    v += 0.25 * vnoise(p);
    p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.01;
    v += 0.125 * vnoise(p);
    p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.02;
    v += 0.0625 * vnoise(p);
    return v / 0.9375;
}

float smin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1.0 - h); }
float seg(float2 p, float2 a, float2 b) { float2 q = p - a; float2 d = b - a; return length(q - d * saturate(dot(q, d) / dot(d, d))); }
float2 spin(float2 p, float a) { float s = sin(a); float c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

// A bar whose ends come to a point, from x = a to x = b.
float blade(float2 p, float a, float b, float h)
{
    float2 q = float2(abs(p.x - 0.5 * (a + b)) - 0.5 * (b - a), abs(p.y));
    return max(q.y - h, (q.x + q.y * 0.75) * 0.8);
}

// ---------------------------------------------------------------- The three pieces of metal

static const float R = 78.0;       // Medallion.
static const float RG = 57.0;      // Its glass.

// The outside of the metal. Negative is inside.
float body(float2 p, float shape, float2 size)
{
    if (shape < 0.5)
    {
        float d = length(p) - R;
        d = smin(d, blade(p - float2(0.0, 26.0), 40.0, 452.0, 16.0), 13.0);
        d = smin(d, blade(p - float2(0.0, -5.0), 40.0, 452.0, 14.0), 11.0);
        d = smin(d, blade(p - float2(0.0, -28.0), 40.0, 352.0, 9.0), 11.0);
        d = smin(d, abs(p.x) + abs(p.y - R - 4.0) - 13.0, 9.0);
        d = smin(d, abs(p.x) + abs(p.y + R + 3.0) - 10.0, 9.0);
        d = smin(d, abs(p.x + R + 3.0) + abs(p.y) - 10.0, 9.0);
        return d;
    }
    float2 h = size * 0.5;
    if (shape < 1.5)
    {
        float d = blade(p, -h.x, h.x, 15.0);
        d = smin(d, length(p - float2(0.0, 10.0)) - 25.0, 14.0);
        float x = abs(p.x);
        d = smin(d, abs(x - h.x + 26.0) + abs(p.y) * 0.72 - 21.0, 9.0);
        d = smin(d, abs(x - h.x * 0.5) * 0.8 + abs(p.y) - 18.0, 8.0);
        return d;
    }
    float2 q = abs(p) - h;
    float e = abs(max(q.x, q.y)) - 4.5;
    e = max(e, max(q.x, q.y) - 4.5);
    float2 c = q + 6.0;
    e = smin(e, abs(c.x) + abs(c.y) - 22.0, 12.0);
    e = smin(e, max(abs(c.y + 8.0) - 1.6, abs(c.x + 40.0) - 62.0), 6.0);
    e = smin(e, max(abs(c.x + 8.0) - 1.6, abs(c.y + 34.0) - 46.0), 6.0);
    e = smin(e, length(float2(p.x, p.y - h.y)) - 21.0, 14.0);
    return e;
}

// The hollows the light runs in. x is the distance, y says which one: 0 glass, 1 energy, 2 health, 3 stamina.
float2 wells(float2 p, float shape, float2 size)
{
    if (shape < 0.5)
    {
        float2 w = float2(length(p) - RG, 0.0);
        float cut = R + 5.0 - length(p);
        float e = max(blade(p - float2(0.0, 26.0), 60.0, 441.0, 9.0), cut);
        float h = max(blade(p - float2(0.0, -5.0), 60.0, 441.0, 8.0), cut);
        float s = max(blade(p - float2(0.0, -28.0), 60.0, 342.0, 3.6), cut);
        if (e < w.x) w = float2(e, 1.0);
        if (h < w.x) w = float2(h, 2.0);
        if (s < w.x) w = float2(s, 3.0);
        return w;
    }
    if (shape < 1.5)
    {
        float h = size.x * 0.5;
        float2 w = float2(length(p - float2(0.0, 10.0)) - 17.0, 0.0);
        float b = max(blade(p, -h + 14.0, h - 14.0, 8.0), 24.0 - length(p - float2(0.0, 10.0)));
        if (b < w.x) w = float2(b, 2.0);
        return w;
    }
    return float2(length(float2(p.x, p.y - size.y * 0.5)) - 14.0, 0.0);
}

float2 heart(float shape, float2 size) { return shape < 0.5 ? float2(0.0, 0.0) : shape < 1.5 ? float2(0.0, 10.0) : float2(0.0, size.y * 0.5); }

// ---------------------------------------------------------------- Emblems. Unit size, negative inside.

float emblem(float2 p, float id)
{
    float x = abs(p.x);
    if (id < 0.5)        // Flicker: a flame around a wick.
    {
        float2 q = float2(p.x + 0.17 * sin(p.y * 3.0 + 0.6) * saturate(p.y + 0.5), p.y);
        float w = 0.62 * sqrt(saturate((q.y + 0.66) * 1.6)) * pow(saturate(1.0 - (q.y + 0.66) / 1.68), 0.90);
        float outer = (abs(q.x) - w) * 0.8 + 0.08 * (1.0 - saturate(w * 25.0));
        float2 i = float2(p.x + 0.02, p.y + 0.04);
        float v = 0.27 * sqrt(saturate((i.y + 0.46) * 2.2)) * pow(saturate(1.0 - (i.y + 0.46) / 0.92), 0.9);
        float inner = (abs(i.x) - v) * 0.8 + 0.08 * (1.0 - saturate(v * 25.0));
        return min(min(max(outer, -(outer + 0.105)), inner), seg(p, float2(0.0, -0.58), float2(0.0, -0.98)) - 0.052);
    }
    if (id < 1.5)        // Kitewright: a kite, its two spars, its tail.
    {
        float k = (x * 1.35 + abs(p.y - 0.22) * (p.y > 0.22 ? 1.35 : 0.82) - 0.86) * 0.62;
        float ring = abs(k + 0.05) - 0.05;
        float spars = max(min(x - 0.032, abs(p.y - 0.22 + x * x * 0.35) - 0.032), k);
        float tail = max(abs(p.x - 0.13 * sin((p.y + 0.80) * 9.0)) - 0.035, max(p.y + 0.80, -p.y - 1.12));
        return min(min(ring, spars), tail);
    }
    if (id < 2.5)        // Reefbound: a branching reef.
    {
        float d = seg(p, float2(0.0, -0.95), float2(0.0, 0.05)) - 0.115;
        d = min(d, seg(p, float2(0.0, 0.05), float2(0.06, 0.88)) - 0.085);
        d = min(d, seg(float2(x, p.y), float2(0.0, -0.45), float2(0.42, -0.02)) - 0.085);
        d = min(d, seg(float2(x, p.y), float2(0.42, -0.02), float2(0.44, 0.52)) - 0.070);
        d = min(d, seg(float2(x, p.y), float2(0.42, -0.02), float2(0.80, 0.22)) - 0.060);
        d = min(d, seg(float2(x, p.y), float2(0.03, 0.30), float2(0.24, 0.66)) - 0.058);
        d = min(d, min(length(float2(x - 0.44, p.y - 0.60)) - 0.115, length(float2(x - 0.84, p.y - 0.27)) - 0.095));
        return min(d, length(p - float2(0.07, 0.93)) - 0.12);
    }
    if (id < 3.5)        // Palimpsest: a page with a burnt corner and lines that will not go away.
    {
        float2 q = spin(p, 0.10);
        float page = max(abs(q.x) - 0.60, abs(q.y) - 0.86);
        float burn = 0.62 - length(q - float2(0.78, 0.98)) + 0.075 * sin(atan2(q.y - 0.98, q.x - 0.78) * 9.0);
        page = max(page, burn);
        float rim = abs(page + 0.045) - 0.045;
        float l = abs(frac((q.y + 0.70) * 3.6) - 0.5) / 3.6 - 0.032;
        l = max(l, max(max(-0.40 - q.x, q.x - 0.40 + 0.22 * hash1(float2(floor((q.y + 0.70) * 3.6), 3.0))), max(-q.y - 0.70, page + 0.15)));
        return min(rim, l);
    }
    if (id < 4.5)        // Tollwarden: a heart behind bars.
    {
        float cage = abs(length(float2(p.x, p.y * 0.86)) - 0.80) - 0.060;
        float r = length(float2(p.x, p.y * 0.86)) - 0.80;
        float ribs = max(abs(abs(p.y + 0.16 * (1.0 - x)) - 0.42) - 0.045, r);
        float core = length(p) - 0.30;
        return min(min(cage, ribs), min(max(core, 0.045 - abs(p.y + 0.16 * (1.0 - x))), max(x - 0.045, r)));
    }
    if (id < 5.5)        // Stillheron: one drop that has not fallen, and the water it would break.
    {
        float2 q = p - float2(0.0, -0.02);
        float w = 0.40 * sqrt(saturate((q.y + 0.42) * 1.7)) * pow(saturate(1.0 - (q.y + 0.42) / 1.42), 0.95);
        float drop = (x - w) * 0.8 + 0.08 * (1.0 - saturate(w * 25.0));
        float rim = max(drop, -(drop + 0.085));
        float glint = length((p - float2(-0.09, -0.12)) * float2(1.0, 0.8)) - 0.075;
        float water = min(max(abs(p.y + 0.70) - 0.036, x - 0.86), max(abs(p.y + 0.90) - 0.030, x - 0.48));
        return min(min(rim, glint), water);
    }
    if (id < 6.5)        // Orrery: an eclipse and two dead moons.
    {
        float a = length(p) - 0.66;
        float c = max(a, 0.60 - length(p - float2(0.16, 0.13)));
        float m = min(length(p - float2(0.70, 0.60)) - 0.135, length(p - float2(-0.80, -0.56)) - 0.095);
        float core = length(p - float2(0.12, 0.10)) - 0.16;
        return min(min(c, m), core);
    }
    if (id < 7.5)        // Old Night: a star inside a hood.
    {
        float s = pow(pow(x + 0.0001, 0.52) + pow(abs(p.y + 0.10) * 0.74 + 0.0001, 0.52), 1.0 / 0.52) - 0.42;
        float hood = max(abs(length(float2(p.x, max(p.y, -0.10) * 0.86 + 0.05)) - 0.80) - 0.052, -p.y - 0.92);
        return min(s * 0.6, hood);
    }
    // Nobody: the lamp he mends.
    float cap = max(abs(p.y - 0.58) - 0.055, x - 0.50 + (p.y - 0.58) * 1.2);
    float foot = max(abs(p.y + 0.62) - 0.060, x - 0.46);
    float bars = max(abs(x - 0.40 + 0.05 * p.y) - 0.034, abs(p.y) - 0.58);
    float hoop = max(abs(length(p - float2(0.0, 0.66)) - 0.24) - 0.036, 0.62 - p.y);
    float2 f = p - float2(0.0, -0.16);
    float fw = 0.17 * sqrt(saturate((f.y + 0.26) * 3.0)) * saturate(1.0 - (f.y + 0.26) / 0.72);
    float fl = (x - fw) * 0.8 + 0.08 * (1.0 - saturate(fw * 40.0));
    return min(min(min(cap, foot), min(bars, hoop)), fl);
}

// ---------------------------------------------------------------- Light, flowing out of the emblem

// How far the light has travelled when it gets here: around the glass, then along the bars.
float along(float2 p, float shape, float2 size) { return length((p - heart(shape, size)) * float2(1.0, 1.6)); }

// The stuff inside the glass and the bars. x is brightness, y is a second, finer light.
float2 essence(float2 p, float s, float id, float t)
{
    float2 q = p * 0.030;
    float run = t * 0.55;
    if (id < 0.5) { float f = fbm(float2(q.x * 1.6, q.y * 1.1 - run * 2.4) + fbm(q * 2.0 - float2(0.0, run))); return float2(f * f * 2.2, smoothstep(0.62, 0.86, f)); }
    if (id < 1.5) { float f = sin((q.y * 3.0 + 1.4 * fbm(float2(q.x - run * 1.6, q.y * 0.6))) * 6.0); return float2(0.55 + 0.35 * f, smoothstep(0.86, 1.0, f)); }
    if (id < 2.5)        // Light on the sea floor.
    {
        float2 w = q * 2.2 + 0.6 * float2(vnoise(q * 2.0 + run), vnoise(q * 2.0 - run + 9.0));
        float f = abs(sin(w.x * 2.0 + run) + sin(w.y * 2.6 - run * 0.8) + sin((w.x + w.y) * 1.5)) * 0.45;
        return float2(0.45 + 0.35 * fbm(q * 2.0 - run * 0.3), pow(saturate(1.0 - f), 5.0));
    }
    if (id < 3.5) { float f = fbm(q * 2.4 - float2(run * 0.35, 0.0)); float e = abs(f - 0.52); return float2(0.40 + 0.5 * smoothstep(0.50, 0.62, f), pow(saturate(1.0 - e * 16.0), 3.0)); }
    if (id < 4.5) { float f = fbm(q * 1.5 + float2(-run * 0.6, run * 0.35) + 0.9 * fbm(q * 2.6 + run * 0.25)); return float2(0.25 + 1.15 * f * f, smoothstep(0.60, 0.80, f)); }
    if (id < 5.5)        // Almost still. Light caught in ice.
    {
        float2 g = q * 2.0;
        float2 i = floor(g);
        float a = 9.0;
        float b = 9.0;
        for (float y = -1.0; y < 1.5; y += 1.0) for (float x = -1.0; x < 1.5; x += 1.0)
        {
            float2 c = i + float2(x, y);
            float l = length(c + 0.15 + 0.7 * hash2(c) - g);
            if (l < a) { b = a; a = l; } else if (l < b) b = l;
        }
        return float2(0.42 + 0.42 * a + 0.12 * sin(t * 0.7 + s * 0.02), pow(saturate(1.0 - (b - a) * 5.0), 4.0) * smoothstep(0.35, 0.75, vnoise(q * 1.1 + 3.0)));
    }
    if (id < 6.5) { float2 g = spin(p * 0.020, 2.2 * exp(-s * 0.012) + run * 0.25); float f = fbm(g * 2.4); float st = hash1(floor(p * 0.45)); return float2(0.22 + 0.9 * f * f, smoothstep(0.985, 1.0, st) * (0.5 + 0.5 * sin(t * 2.0 + st * 900.0))); }
    if (id < 7.5) { float f = fbm(q * 1.2 + float2(-run * 0.25, 0.0) + 1.3 * fbm(q * 1.7 - run * 0.12)); return float2(0.12 + 0.95 * pow(f, 2.6), smoothstep(0.70, 0.86, f)); }
    float f = fbm(q * 1.4 - float2(run * 0.5, 0.0));
    return float2(0.45 + 0.5 * f, smoothstep(0.66, 0.82, f));
}

// ---------------------------------------------------------------- What grows out of the metal

// Cells that take hold where their own middle is close enough to the metal. Because a whole cell lives or dies
// together, the crust has clean edges and always touches the frame. Returns distance to the cell's border,
// the cell's random number, and how far out the cell sits (0 at the metal, above 1 not grown).
float3 crust(float2 p, float cell, float seed, float reach, float shape, float2 size, float t, float weight)
{
    float2 g = p / cell;
    float2 i = floor(g);
    float a = 9.0;
    float b = 9.0;
    float2 id = i;
    float2 at = g;
    for (float y = -1.0; y < 1.5; y += 1.0) for (float x = -1.0; x < 1.5; x += 1.0)
    {
        float2 c = i + float2(x, y);
        float2 q = c + 0.12 + 0.76 * hash2(c + seed);
        float l = length(q - g);
        if (l < a) { b = a; a = l; id = c; at = q; } else if (l < b) b = l;
    }
    float n = hash1(id + seed + 3.1);
    float tall = reach * weight * (0.10 + 0.90 * n * n) * (0.90 + 0.10 * sin(t * 0.6 + n * 40.0));
    float out1 = body(at * cell, shape, size) / max(tall, 0.5);
    return float3((b - a) * cell, n, out1);
}

// Sparks, flakes and motes that are born on the metal and leave it. Returns brightness, and a random number.
float2 shed(float2 p, float cell, float2 drift, float t, float shape, float2 size, float reach, float2 stretch)
{
    float2 sum = float2(0.0, 0.0);
    for (float k = 0.0; k < 1.5; k += 1.0)
    {
        float2 q = p - drift * t * (0.8 + 0.5 * k) + 31.7 * k;
        q.x += 5.0 * sin(p.y * 0.05 + t * 1.3 + k * 2.0);
        float2 c = floor(q / cell);
        float n = hash1(c + k * 7.0);
        float2 u = frac(q / cell);
        float2 m = (u - 0.32 - 0.36 * hash2(c + 5.0)) * cell / stretch;
        float2 wall = min(u, 1.0 - u);
        float d = body(p, shape, size);
        float life = saturate(1.0 - d / (reach * (0.3 + 0.9 * n))) * smoothstep(-6.0, 2.0, d);
        float r = 0.55 + 1.15 * n * n;
        float g = (exp(-dot(m, m) / (r * r)) + 0.20 * exp(-dot(m, m) / (r * r * 9.0))) * smoothstep(0.0, 0.22, min(wall.x, wall.y));
        sum += float2(g * life * step(0.66, n) * (0.55 + 0.45 * sin(t * 7.0 * n + n * 60.0)), n * g);
    }
    return sum;
}

// rgb is premultiplied. a hides what is behind; light with no body has a = 0.
float4 growth(float2 p, float d, float2 n, float id, float t, float shape, float2 size, float3 deep, float3 bright, float3 accent, float power)
{
    // A window only lets it take the corners and the crest, so there is always a clear side to read from.
    float w = 1.0;
    if (shape > 1.5)
    {
        float2 q = abs(p) - size * 0.5;
        w = saturate(1.25 - length(q) / 150.0) + 0.8 * saturate(1.0 - length(p - heart(shape, size)) / 70.0);
        w = min(w, 1.0);
    }
    w *= (0.55 + 0.45 * power) * smoothstep(0.0, 0.55, power);
    float4 c = float4(0.0, 0.0, 0.0, 0.0);
    float near = saturate(1.0 - d / 60.0);
    if (id < 0.5)        // Flame: it climbs, and leans with the draught.
    {
        float up = 0.42 + 0.58 * saturate(n.y * 0.9 + 0.35);
        float2 q = float2(p.x * 0.050 + 0.35 * sin(t * 0.9 + p.y * 0.02), p.y * 0.022 - t * 1.25);
        float f = fbm(q + 0.7 * fbm(q * 1.7 + 4.0));
        float tall = 46.0 * up * w;
        float v = f * 1.55 - d / max(tall, 1.0);
        float hot = smoothstep(0.50, 1.02, v);
        float mid = smoothstep(0.28, 0.80, v);
        c.rgb = lerp(lerp(deep * 2.0, bright * 0.85, smoothstep(0.30, 0.62, v)), accent * 1.25, hot * hot) * mid * smoothstep(-5.0, 1.0, d);
        c.a = 0.35 * mid;
        c.rgb += bright * shed(p, 26.0, float2(5.0, 46.0), t, shape, size, 105.0 * w, float2(1.0, 1.8)).x * 1.7;
    }
    else if (id < 1.5)   // Silk pulled off the frame by a wind that never stops.
    {
        float2 h = heart(shape, size);
        float reach = shape < 0.5 ? 560.0 : size.x * 0.5 + 100.0;
        for (float k = 0.0; k < 5.5; k += 1.0)
        {
            float2 tie = shape < 0.5 ? float2(-58.0 + 98.0 * k, k < 1.5 ? 60.0 - 22.0 * k : (frac(k * 0.5) > 0.2 ? -34.0 : 38.0))
                       : h + float2((k - 2.5) * size.x * 0.17, 0.0);
            float x = p.x - tie.x;
            float g = saturate(x / 26.0) * saturate((reach - p.x) / 90.0);
            float far = x * 0.0052;
            float s = x * 0.021 - t * 1.05 + k * 2.1;
            float up = frac(k * 0.5) > 0.2 ? -1.0 : 1.0;
            float y = tie.y + up * 26.0 * saturate(far * 1.6) * w + (4.0 + 15.0 * saturate(far)) * sin(s) + 5.0 * sin(s * 2.3 + 1.0) * saturate(far);
            float twist = sin(s * 0.8 + 0.9 * sin(s * 0.5) + k);
            float wide = (2.0 + 8.5 * abs(twist)) * (0.55 + 0.45 * w) * (1.0 - 0.55 * saturate(far * 0.7));
            float e = abs(p.y - y);
            float cloth = (1.0 - smoothstep(wide - 1.0, wide + 0.6, e)) * g;
            float sheen = pow(saturate(0.5 + 0.5 * twist * (p.y - y) / wide), 2.0);
            float3 dye = deep * 0.9 + bright * (0.10 + 0.34 * sheen) * (0.55 + 0.45 * twist);
            dye += accent * 0.75 * exp(-abs(e - wide) * 1.3) * (0.35 + 0.65 * saturate(twist));
            c = lerp(c, float4(dye, 0.94), cloth);
        }
        c.rgb += accent * shed(p, 34.0, float2(38.0, 7.0), t, shape, size, 80.0 * w, float2(3.6, 0.8)).x;
    }
    else if (id < 2.5)   // Coral: knuckles near the metal, twigs further out, and a few that are alive.
    {
        float3 a = crust(p, 9.0, 0.0, 40.0, shape, size, t, w);
        float3 b = crust(p, 5.0, 40.0, 24.0, shape, size, t, w);
        float ka = smoothstep(0.2, 1.1, a.x) * step(a.z, 1.0);
        float kb = smoothstep(0.1, 0.8, b.x) * step(b.z, 1.0);
        float lit = 0.12 + 0.88 * saturate(a.x / 4.6);
        float3 stone = lerp(deep * 0.55 + 0.012, float3(0.20, 0.17, 0.155), 0.25 + 0.5 * a.y) * lit;
        float live = step(0.88, a.y) * (0.65 + 0.35 * sin(t * 1.6 + a.y * 80.0));
        stone += (accent * 0.85 * live + bright * 0.30 * step(0.62, a.y) * (1.0 - live)) * smoothstep(1.6, 4.4, a.x);
        c = float4(stone * ka, ka);
        float3 twig = lerp(deep * 0.6 + 0.012, float3(0.15, 0.13, 0.125), b.y) * (0.4 + 0.6 * saturate(b.x / 2.4)) + bright * 0.55 * step(0.86, b.y);
        c = lerp(c, float4(twig, 1.0), kb * (1.0 - ka));
        c.rgb += bright * (0.10 * near * near + shed(p, 38.0, float2(3.0, 13.0), t, shape, size, 90.0 * w, float2(1.0, 1.0)).x);
    }
    else if (id < 3.5)   // Paper: it chars along a line that keeps eating inwards, and lets the flakes go.
    {
        float3 a = crust(p, 15.0, 0.0, 40.0, shape, size, t, w);
        float torn = d + 9.0 * fbm(p * 0.09) - 13.0 * w;
        float leaf = step(a.z, 1.0) * smoothstep(0.4, 1.0, a.x);
        float k = max(1.0 - smoothstep(-0.6, 0.6, torn), leaf);
        float curl = 0.5 + 0.5 * sin(a.y * 30.0 + p.x * 0.16 + p.y * 0.11);
        float3 ash = lerp(float3(0.020, 0.017, 0.015), float3(0.115, 0.100, 0.085), curl * (0.35 + 0.5 * a.y));
        float rim = max(exp(-abs(torn) * 0.75) * (1.0 - leaf), leaf * exp(-abs(a.x - 0.9) * 0.9) * saturate(a.z * 1.3));
        float burn = smoothstep(0.35, 0.75, vnoise(p * 0.05 + float2(t * 0.35, -t * 0.22)));
        c = float4(ash * k, k);
        c.rgb += lerp(bright, accent, burn) * rim * burn * 1.5 * step(a.z, 1.4) * near;
        c.rgb += bright * shed(p, 30.0, float2(9.0, 25.0), t, shape, size, 95.0 * w, float2(1.7, 0.8)).x * 1.2;
    }
    else if (id < 4.5)   // Slag: the metal itself has split, and the heat stands off it.
    {
        float3 a = crust(p, 13.0, 0.0, 21.0, shape, size, t * 0.3, w);
        float k = step(a.z, 1.0) * smoothstep(0.3, 1.0, a.x);
        float3 rock = float3(0.034, 0.030, 0.029) * (0.6 + 1.5 * a.y) * (0.55 + 0.45 * saturate(a.x / 5.0));
        float pulse = 0.62 + 0.38 * sin(t * 1.5 - along(p, shape, size) * 0.022);
        c = float4(rock * k, k);
        c.rgb += lerp(bright, accent, 0.3) * step(a.z, 1.0) * exp(-max(a.x - 0.2, 0.0) * 1.15) * pulse * 1.7;
        c.rgb += bright * 0.32 * exp(-max(d, 0.0) / 13.0) * smoothstep(-3.0, 2.0, d) * (0.55 + 0.9 * fbm(float2(p.x * 0.045, p.y * 0.030 - t * 0.55))) * w;
        c.rgb += lerp(bright, accent, 0.35) * shed(p, 24.0, float2(4.0, 33.0), t, shape, size, 115.0 * w, float2(1.0, 1.35)).x * 2.0;
    }
    else if (id < 5.5)   // Ice: big plates against the metal, needles beyond them, icicles underneath.
    {
        float hang = smoothstep(0.35, 0.95, -n.y);
        float3 a = crust(p, 16.0, 0.0, 40.0 * (1.0 - 0.55 * hang), shape, size, t, w);
        float3 b = crust(p, 8.5, 70.0, 0.0, shape, size, t, w);
        float3 f = crust(p, 6.0, 12.0, 27.0 * (1.0 - 0.4 * hang), shape, size, t, w);
        float ka = step(a.z, 1.0);
        float kf = step(f.z, 1.0) * (1.0 - ka);
        float2 tilt = hash2(float2(a.y * 91.0, a.y * 37.0)) - 0.5;
        float face = saturate(0.32 + 1.5 * dot(tilt, normalize(float2(-0.5, 0.85))) + 0.25 * sin(a.y * 50.0 + t * 0.35));
        float edge = exp(-a.x * 0.85);
        float3 ice = lerp(deep * 1.1 + 0.02, bright * 0.62, face) + accent * (edge * 0.95 + pow(face, 7.0) * 0.75);
        ice += accent * 0.22 * exp(-b.x * 0.9);
        float glint = pow(saturate(sin(p.x * 0.045 + p.y * 0.075 - t * 0.55 + a.y * 6.0)), 40.0);
        c = float4((ice + accent * glint * 0.9) * ka, 0.90 * ka);
        float3 rime = lerp(bright * 0.30, accent * 0.62, exp(-f.x * 1.1) + 0.3 * f.y);
        c += float4(rime, 0.62) * kf;
        for (float k = 0.0; k < 1.5; k += 1.0)
        {
            float wide = 11.0 - 4.5 * k;
            float col = floor(p.x / wide + k * 0.5);
            float r1 = hash1(float2(col, 5.0 + k));
            float len = (12.0 + 62.0 * r1 * r1 * r1) * w * (0.93 + 0.07 * sin(t * 0.4 + r1 * 30.0));
            float mid = (col + 0.5 - k * 0.5 + 0.35 * (hash1(float2(col, 9.0)) - 0.5)) * wide;
            float th = wide * 0.52 * pow(saturate(1.0 - d / len), 0.75);
            float ux = (p.x - mid) / max(th, 0.1);
            float ic = (1.0 - smoothstep(th - 0.8, th + 0.3, abs(p.x - mid))) * hang * step(0.0, d) * step(d, len) * step(body(float2(mid, p.y + d + 5.0), shape, size), 0.0);
            float3 gl = lerp(deep + bright * 0.16, bright * 0.62, saturate(0.5 - 0.5 * ux)) + accent * (exp(-pow(abs(ux + 0.45) * 5.0, 2.0)) * 0.95 + exp(-pow(abs(ux - 0.8) * 6.0, 2.0)) * 0.30);
            gl *= 0.75 + 0.35 * vnoise(float2(mid, p.y * 0.12));
            gl += accent * 1.2 * exp(-dot(float2(p.x - mid, len - d - 2.0), float2(p.x - mid, len - d - 2.0)) / 5.0);
            c = lerp(c, float4(gl, 0.88), ic * (1.0 - 0.35 * k));
        }
        c.rgb += bright * 0.16 * exp(-max(d, 0.0) / 24.0) * smoothstep(-3.0, 2.0, d) * w;
        c.rgb += accent * shed(p, 36.0, float2(2.0, -6.0), t, shape, size, 85.0 * w, float2(0.9, 0.9)).x * 0.9;
    }
    else if (id < 6.5)   // Pull: grit falls inwards on a slant, and small dead moons cross in front with one lit edge.
    {
        float2 h = p - heart(shape, size);
        float r0 = length(h);
        float2 v = spin(h, 95.0 / (r0 + 45.0) + t * 0.10);
        float fil = fbm(float2(v.x * 0.030, v.y * 0.030) + 1.6 * fbm(v * 0.021 + 3.0));
        fil = pow(saturate(1.0 - abs(fil - 0.50) * 6.5), 2.0) * saturate(1.0 - d / (66.0 * w)) * smoothstep(-2.0, 6.0, d);
        c.rgb = lerp(bright, accent, 0.15) * fil * 0.26;
        c.rgb += accent * shed(p, 27.0, float2(-13.0, 5.0), t, shape, size, 95.0 * w, float2(1.5, 0.8)).x * 1.2;
        float halo = exp(-max(d, 0.0) / 17.0) * smoothstep(-3.0, 1.0, d);
        c.rgb += bright * halo * 0.40 * (0.6 + 0.6 * fbm(spin(h, 0.004 * length(h) - t * 0.12) * 0.045)) * w;
        c.a = halo * 0.55 * w;
        c.rgb *= 0.8 + 0.2 * w;
        float far = shape < 0.5 ? 103.0 : shape < 1.5 ? 46.0 : 40.0;
        for (float j = 0.0; j < 2.5; j += 1.0)
        {
            float a = t * (0.20 - 0.05 * j) + j * 2.3;
            float2 m = p - heart(shape, size) - float2(cos(a), sin(a) * 0.80) * (far + 7.0 * j);
            float r = (shape < 0.5 ? 12.0 : 7.0) - 2.6 * j;
            float l = length(m);
            float k = 1.0 - smoothstep(r - 0.8, r + 0.4, l);
            float lim = saturate(dot(m / r, normalize(float2(-0.6, 0.75)))) * smoothstep(r * 0.45, r, l);
            c = lerp(c, float4(float3(0.022, 0.020, 0.028) * (0.7 + 0.8 * vnoise(m * 0.6 + j * 9.0)) + accent * lim * 1.5 + bright * 0.10, 1.0), k);
        }
    }
    else if (id < 7.5)   // Night: it does not glow, it covers. Only its edge shows, and what is behind it.
    {
        float2 q = p * 0.017;
        float f = fbm(q + float2(t * 0.055, -t * 0.045) + 1.15 * fbm(q * 1.8 - t * 0.05));
        float v = f * 1.75 - d / (62.0 * w + 1.0);
        float k = smoothstep(0.42, 0.70, v) * smoothstep(-6.0, 0.0, d);
        float rim = smoothstep(0.30, 0.44, v) * (1.0 - smoothstep(0.42, 0.66, v));
        float s = hash1(floor(p / 5.0));
        float2 sp = frac(p / 5.0) - 0.5;
        float star = step(0.955, s) * exp(-dot(sp, sp) * 26.0) * (0.4 + 0.6 * sin(t * (1.0 + s) + s * 700.0));
        c = float4(float3(0.008, 0.005, 0.007) * k, 0.95 * k);
        c.rgb += bright * rim * rim * 0.42 * smoothstep(-2.0, 5.0, d) + lerp(bright, accent, 0.7) * star * k * 1.3;
    }
    else                 // Nobody yet: only the warmth of a lamp.
    {
        c.rgb = bright * 0.16 * exp(-max(d, 0.0) / 20.0) * smoothstep(-3.0, 2.0, d);
        c.rgb += accent * shed(p, 36.0, float2(3.0, 12.0), t, shape, size, 80.0 * w, float2(1.0, 1.0)).x * 0.8;
    }
    return c;
}

// ---------------------------------------------------------------- The whole piece

// fill: energy, health, stamina, and how hard it was just hit. trail: the same three, falling late.
// from, to and mix_: the being before, the being now, and how far the change has run out along the metal.
float4 forge(float2 p, float shape, float2 size, float4 fill, float3 trail, float from, float to, float change, float t,
             float3 deepA, float3 brightA, float3 accentA, float3 deepB, float3 brightB, float3 accentB, float power)
{
    float s = along(p, shape, size);
    // A change of being starts at the emblem and burns outwards along the frame.
    // It has to have passed the farthest corner by the time it ends, or whatever is left switches over in one frame.
    float far_ = shape < 0.5 ? 640.0 : shape < 1.5 ? size.x * 0.5 : length(size * float2(0.5, 1.6));
    float front = change * (far_ + 170.0) - s - 20.0 + 26.0 * (fbm(p * 0.05) - 0.5);
    float still = change >= 1.0 || change <= 0.0 ? 1.0 : 0.0;
    float done = change >= 1.0 ? 1.0 : smoothstep(0.0, 70.0, front);
    float id = change >= 1.0 || front > 0.0 ? to : from;
    // What grows on the metal draws back before the fire and comes up again behind it.
    power *= max(still, front > 0.0 ? smoothstep(0.0, 130.0, front) : smoothstep(0.0, -80.0, front));
    float3 deep = lerp(deepA, deepB, done);
    float3 bright = lerp(brightA, brightB, done);
    float3 accent = lerp(accentA, accentB, done);

    float d = body(p, shape, size);
    if (d > 130.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 e = float2(1.2, 0.0);
    float2 n = float2(body(p + e.xy, shape, size) - body(p - e.xy, shape, size), body(p + e.yx, shape, size) - body(p - e.yx, shape, size));
    n = n / max(length(n), 0.0001);

    // A soft shadow under everything, so it sits on the picture.
    float4 c = float4(0.0, 0.0, 0.0, 0.50 * exp(-max(d, 0.0) / 11.0));
    float4 g = growth(p, d, n, id, t, shape, size, deep, bright, accent, power);
    c = float4(g.rgb + c.rgb * (1.0 - g.a), g.a + c.a * (1.0 - g.a));

    float2 w = wells(p, shape, size);
    float inside = 1.0 - smoothstep(-0.7, 0.7, d);
    float hole = 1.0 - smoothstep(-0.7, 0.7, w.x);

    // Metal: old bronze, black in the hollows, worn bright on the edges.
    float2 wn = float2(wells(p + e.xy, shape, size).x - wells(p - e.xy, shape, size).x, wells(p + e.yx, shape, size).x - wells(p - e.yx, shape, size).x);
    wn = wn / max(length(wn), 0.0001);
    float rise = 1.0 - smoothstep(0.0, 6.5, -d);
    float lip = 1.0 - smoothstep(0.0, 4.5, w.x);
    float2 slope = n * rise - wn * lip * 1.05;
    float grain = fbm(p * float2(0.16, 0.34)) - 0.5;
    slope += 0.55 * float2(grain, fbm(p * float2(0.34, 0.16) + 7.0) - 0.5);
    float2 sun = normalize(float2(-0.45 + 0.25 * sin(t * 0.23), 0.85));
    float lit = dot(slope, sun);
    float3 metal = float3(0.050, 0.036, 0.024) * (0.75 + 0.7 * fbm(p * 0.045));
    metal += float3(0.46, 0.315, 0.150) * pow(saturate(lit), 1.7) + float3(1.0, 0.82, 0.52) * pow(saturate(lit), 9.0) * 0.75;
    metal *= 1.0 - 0.65 * saturate(-lit);
    float line_ = exp(-pow(abs(-d - 9.5) / 0.75, 2.0)) * step(w.x, 40.0) * smoothstep(3.5, 6.0, w.x);
    metal *= 1.0 - 0.75 * line_;

    // The being's light in the metal: cracks and a pulse that sets out from the emblem.
    float beat = pow(0.5 + 0.5 * sin(s * 0.030 - t * 2.1), 6.0);
    float3 vein = lerp(bright, accent, 0.35) * line_ * (0.30 + 1.1 * beat) * (0.6 + 0.5 * power);
    metal += vein + bright * lip * lip * 0.55 * (0.45 + 0.35 * beat);
    if (id > 3.5 && id < 4.5) metal += bright * exp(-crust(p, 11.0, 0.0, 1.0, shape, size, 0.0, 1.0).x * 1.8) * 0.65 * (0.4 + 0.6 * beat);
    if (id > 4.5 && id < 5.5)      // Rime creeps over the bronze.
    {
        float r = smoothstep(0.44, 0.74, fbm(p * 0.060) + 0.30 * rise);
        float3 k = crust(p, 7.0, 0.0, 1.0, shape, size, 0.0, 1.0);
        metal = lerp(metal, bright * (0.20 + 0.25 * k.y) + accent * exp(-k.x * 1.2) * 0.42 + pow(saturate(lit), 3.0) * accent * 0.6, r * 0.85);
    }
    if (id > 6.5 && id < 7.5) metal *= 0.55;

    // Wells: glass and bars, all holding the same light.
    float3 light = float3(0.0, 0.0, 0.0);
    float deepness = saturate(-w.x / 7.0);
    float3 hollow = float3(0.010, 0.007, 0.009) + deep * 0.10;
    if (w.y < 0.5)
    {
        float2 q = p - heart(shape, size);
        float rg = shape < 0.5 ? RG : shape < 1.5 ? 17.0 : 14.0;
        float level = shape < 0.5 ? fill.x : 1.0;
        float surface = -rg + 2.0 * rg * level + (2.4 * sin(q.x * 0.085 + t * 2.0) + 1.5 * sin(q.x * 0.15 - t * 1.4)) * (id > 4.5 && id < 5.5 ? 0.12 : 1.0) * rg / 57.0;
        float wet = smoothstep(-1.0, 1.0, surface - q.y);
        float2 fl = essence(q * 57.0 / rg, s, id, t);
        float3 fluid = lerp(deep, bright, saturate(fl.x * (0.42 + 0.45 * (q.y / rg + 1.0) * 0.5))) * (0.20 + 0.62 * fl.x) + accent * fl.y * 0.34;
        light = lerp(hollow, fluid, wet * 0.92) + accent * exp(-abs(surface - q.y) * 0.55) * 0.75 * step(0.02, level) * step(level, 0.995);
        // The emblem is cut through the front of the glass: the light behind it is bare there.
        float em = emblem(q / (rg * 0.60), id) * rg * 0.60;
        float cut = 1.0 - smoothstep(-0.6, 0.6, em);
        light *= 1.0 - 0.72 * exp(-max(em, 0.0) / (rg * 0.085)) * (1.0 - cut);
        light = lerp(light, lerp(accent, float3(1.0, 0.98, 0.93), 0.45) * (0.98 + 0.25 * fl.x + 0.14 * sin(t * 1.7)), cut);
        light += bright * exp(-max(em, 0.0) / (rg * 0.26)) * 0.34 * (1.0 - cut);
        light *= 0.42 + 0.58 * smoothstep(0.0, rg * 0.35, -w.x);
        light += float3(0.85, 0.90, 1.0) * 0.20 * smoothstep(0.55, 1.0, dot(q / rg, normalize(float2(-0.45, 0.85)))) * smoothstep(1.02, 0.84, length(q) / rg);
    }
    else
    {
        float left = shape < 0.5 ? 62.0 : -size.x * 0.5 + 14.0;
        float right = shape < 0.5 ? (w.y > 2.5 ? 342.0 : 441.0) : size.x * 0.5 - 14.0;
        float have = w.y < 1.5 ? fill.x : w.y < 2.5 ? fill.y : fill.z;
        float late = w.y < 1.5 ? trail.x : w.y < 2.5 ? trail.y : trail.z;
        float u = (p.x - left) / (right - left);
        // Health is blood and stamina is oil, whoever he carries; both still move with that being's light.
        float3 lo = w.y < 1.5 ? deep : w.y < 2.5 ? float3(0.050, 0.001, 0.006) : float3(0.070, 0.026, 0.001);
        float3 hi = w.y < 1.5 ? bright : w.y < 2.5 ? float3(0.470, 0.014, 0.034) : float3(0.560, 0.270, 0.030);
        float3 tip = w.y < 1.5 ? accent : w.y < 2.5 ? float3(1.0, 0.45, 0.30) : float3(1.0, 0.86, 0.50);
        float2 fl = essence(p, s, id, t);
        float ragged = have + 0.006 * (fbm(float2(p.y * 0.4, t * 1.5)) - 0.5);
        float wet = step(u, ragged);
        float3 fluid = lerp(lo, hi, saturate(0.25 + 0.55 * u + 0.45 * (fl.x - 0.5))) * (0.38 + 0.66 * fl.x) + tip * fl.y * 0.26;
        fluid += tip * exp(-abs(ragged - u) * (right - left) * 0.16) * 1.05 * step(0.005, have);
        float3 ghost = float3(0.52, 0.33, 0.15);
        light = lerp(lerp(hollow, ghost, step(u, late)), fluid, wet);
        light *= 0.45 + 0.55 * deepness;
        float top = saturate(-wn.y) * (1.0 - smoothstep(0.0, 5.0, -w.x));
        light += float3(1.0, 0.95, 0.85) * 0.0 * top + tip * 0.16 * wet * smoothstep(0.2, 1.0, wn.y) * saturate(1.0 + w.x / 5.0);
        light *= 1.0 - 0.45 * smoothstep(0.93, 1.0, abs(frac(u * 10.0) - 0.5) * 2.0) * step(w.y, 2.5) * step(0.03, u) * step(u, 0.97);
        light += float3(1.0, 0.78, 0.66) * fill.w * 0.75 * step(1.5, w.y) * step(w.y, 2.5);
    }
    if (shape > 1.5 && w.y > 0.5) hole = 0.0;
    float3 solid = lerp(metal, light, hole);
    c = lerp(c, float4(solid, 1.0), inside);
    // The burning edge of a change of being.
    c.rgb += lerp(brightB, accentB, 0.35) * exp(-abs(front) * 0.055) * 1.15 * step(change, 0.999) * step(0.001, change) * saturate(1.0 - d / 40.0);
    c.rgb = c.rgb / (1.0 + max(max(c.r, max(c.g, c.b)) - 0.85, 0.0));      // Bright things roll off instead of clipping.
    c.a = saturate(c.a);
    // Fade before the edge of the quad.
    float2 room = shape < 0.5 ? min(p - float2(-190.0, -165.0), float2(560.0, 195.0) - p) : size * 0.5 + 110.0 - abs(p);
    return c * saturate(min(room.x, room.y) / 26.0) * saturate((126.0 - d) / 70.0);
}
