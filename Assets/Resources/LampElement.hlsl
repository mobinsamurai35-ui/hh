// What every power is made of. One file draws all of it: the thing that flies, the line it draws, the mark it leaves and the shell it
// makes. Each answers three questions for a point: how much of it is here (body), how hot it burns (heat), how much light it lets through.
// Kinds follow ForgeElement: 0 flame, 1 silk, 2 coral, 3 paper, 4 slag, 5 ice, 6 pull, 7 night, 8 lamp. Written so that a browser can run it too.

float Rnd(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float2 Rnd2(float2 p) { float n = Rnd(p); return float2(n, Rnd(p + n + 17.17)); }

float Val(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Rnd(i), Rnd(i + float2(1.0, 0.0)), f.x), lerp(Rnd(i + float2(0.0, 1.0)), Rnd(i + float2(1.0, 1.0)), f.x), f.y);
}

float Fbm(float2 p)
{
    float s = 0.0, a = 0.5;
    for (int i = 0; i < 4; i++) { s += a * Val(p); p = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6) + 7.3; a *= 0.5; }
    return s;
}

/// Distance to the nearest border between cells, and which cell this is.
float3 Cells(float2 p)
{
    float2 n = floor(p), f = frac(p);
    float2 mg = float2(0.0, 0.0), mr = float2(0.0, 0.0);
    float md = 8.0;
    for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++)
        {
            float2 g = float2(float(i), float(j)), r = g + Rnd2(n + g) - f;
            float d = dot(r, r);
            if (d < md) { md = d; mr = r; mg = g; }
        }
    float edge = 8.0;
    for (int l = -1; l <= 1; l++)
        for (int k = -1; k <= 1; k++)
        {
            float2 h = mg + float2(float(k), float(l)), q = h + Rnd2(n + h) - f;
            if (dot(mr - q, mr - q) > 0.00001) edge = min(edge, dot(0.5 * (mr + q), normalize(q - mr)));
        }
    return float3(edge, Rnd(n + mg), sqrt(md));
}

float2 Spin(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }
float Slab(float2 p, float2 b) { float2 d = abs(p) - b; return length(max(d, float2(0.0, 0.0))) + min(max(d.x, d.y), 0.0); }

// ---------------------------------------------------------------- What flies. y runs to the front, x across, both -1 to 1.

float3 Flying(int kind, float2 p, float t, float seed)
{
    float back = saturate(0.55 - p.y), body = 0.0, heat = 0.0, through = 0.0;
    if (kind == 0)
    {
        // A ball of soot with one flame in it, torn backwards.
        float2 q = p; q.x += (Fbm(float2(p.x * 2.2 + seed, p.y * 2.4 + t * 3.6)) - 0.47) * (0.25 + 1.0 * back);
        float wide = lerp(0.44, 0.05, smoothstep(0.4, -0.95, p.y));
        float f = 1.0 - length(float2(q.x / wide, max(p.y - 0.42, 0.0) / 0.42));
        float lick = Fbm(float2(q.x * 4.0 - seed, p.y * 3.4 + t * 5.0));
        body = smoothstep(0.0, 0.38, f + (lick - 0.5) * 0.9 * (0.3 + back));
        float vein = 1.0 - abs(Fbm(float2(q.x * 5.0 + 3.0, p.y * 3.0 + t * 4.2) + seed) - 0.47) * 9.0;
        heat = saturate((f * 0.95 - 0.16 + (lick - 0.5) * 1.9) * 1.1) * smoothstep(-0.95, 0.1, p.y) + saturate(vein) * 0.34 * smoothstep(-0.1, 0.25, f) * smoothstep(-0.9, 0.0, p.y);
        body *= smoothstep(-1.0, -0.55, p.y);
    }
    else if (kind == 1)
    {
        for (int i = 0; i < 5; i++)
        {
            float k = float(i), w = sin(p.y * (3.1 + k * 0.7) + t * (5.0 + k) + k * 2.1 + seed) * (0.10 + 0.36 * back) + (k - 2.0) * 0.045 * back;
            float d = abs(p.x - w);
            body = max(body, smoothstep(0.075, 0.03, d) * 0.85);
            heat = max(heat, smoothstep(0.022, 0.0, d) * (0.45 + 0.55 * Val(float2(p.y * 5.0 + t * 8.0, k))));
        }
        float ends = smoothstep(-1.0, -0.35, p.y) * smoothstep(0.98, 0.7, p.y);
        body *= ends; heat *= ends;
    }
    else if (kind == 2)
    {
        // A lance that grew: knots, thorns, and light only where it broke.
        float wide = 0.27 * pow(saturate((1.0 - p.y) * 0.55), 0.7) * smoothstep(-1.0, -0.5, p.y);
        float knot = Fbm(float2(p.x * 5.0 + seed, p.y * 4.0)) - 0.5, thorn = max(0.0, 1.0 - abs(frac(p.y * 2.6 + seed) - 0.5) * 5.0) * 0.16;
        float d = abs(p.x + knot * 0.10) - wide - thorn * step(0.2, frac(floor(p.y * 2.6 + seed) * 0.37)) - knot * 0.10;
        float3 c = Cells(float2(p.x * 5.0, p.y * 3.4) + seed);
        body = smoothstep(0.03, -0.02, d);
        heat = body * (smoothstep(0.055, 0.0, c.x) * smoothstep(0.35, 0.75, c.y + 0.25 * p.y) * (0.25 + 0.75 * smoothstep(-0.4, 0.8, p.y)) + 0.16 * c.y + 0.9 * smoothstep(-0.07, 0.0, d) * smoothstep(0.2, 0.9, p.y));
    }
    else if (kind == 3)
    {
        for (int i = 0; i < 3; i++)
        {
            float k = float(i), a = t * (5.0 + 2.3 * k) + seed + k * 2.0;
            float2 c = float2(sin(a * 0.7) * 0.20, 0.42 - 0.52 * k), q = Spin(p - c, a * 0.55);
            q.y /= 0.25 + 0.75 * abs(cos(a));                       // It turns over as it goes.
            q += (Val(q * 6.0 + k * 9.0) - 0.5) * 0.05;
            float d = Slab(q, float2(0.20, 0.27));
            float burn = Fbm(q * 5.0 + seed + k * 4.0) * 0.20;
            float page = smoothstep(0.012, -0.012, d + burn * 0.55);
            float line_ = step(0.5, frac(q.y * 13.0)) * step(abs(q.x), 0.14) * step(0.35, Val(float2(q.x * 24.0, floor(q.y * 13.0) + k * 7.0)));
            body = max(body, page);
            heat = max(heat, page * (smoothstep(-0.055, 0.0, d + burn * 0.55) + 0.16 * line_));
        }
    }
    else if (kind == 4)
    {
        // Metal that has not finished cooling.
        float2 q = float2(p.x, p.y - 0.22); q.y *= q.y < 0.0 ? 0.55 : 1.0;
        float lump = (Fbm(q * 3.0 + seed + t * 0.4) - 0.5) * 0.24, d = length(q) - 0.46 - lump;
        float3 c = Cells(q * 4.4 + seed + float2(0.0, t * 0.35));
        body = smoothstep(0.03, -0.03, d);
        float open_ = smoothstep(0.32, 0.72, Fbm(q * 2.2 - seed + t * 0.25));
        heat = body * saturate(smoothstep(0.03 + 0.12 * open_, 0.0, c.x) * (0.35 + 0.9 * open_) + open_ * open_ * 0.35 + smoothstep(-0.05, 0.0, d) * 0.22);
        float drop = smoothstep(0.10, 0.0, abs(p.x - 0.12 * sin(p.y * 7.0 + seed)) + 0.05) * smoothstep(-0.2, -0.45, p.y) * smoothstep(-1.0, -0.7, p.y) * step(0.45, Val(float2(p.y * 6.0 + t * 9.0, seed)));
        body = max(body, drop); heat = max(heat, drop);
    }
    else if (kind == 5)
    {
        // One long splinter, clear, with the light caught in its edges.
        float w = 0.20 * (p.y > 0.35 ? saturate((1.0 - p.y) / 0.65) : saturate((p.y + 1.0) / 1.35));
        float d = abs(p.x) - w, facet = abs(p.x - w * 0.32 * sin(p.y * 3.0 + seed));
        body = smoothstep(0.012, -0.006, d) * 0.62;
        heat = smoothstep(0.030, 0.0, abs(d)) * 0.95 + smoothstep(0.014, 0.0, facet) * body * 0.8 + body * 0.30 * smoothstep(0.62, 0.9, Val(p * float2(14.0, 5.0) + t * 2.0));
        heat *= smoothstep(-1.0, -0.4, p.y);
        through = body * 0.6;
    }
    else if (kind == 6)
    {
        float r = length(p), a = atan2(p.y, p.x);
        float w = a + log(r + 0.05) * 2.6 + t * 2.4, arm = Fbm(float2(cos(w), sin(w)) * 1.7 + float2(r * 4.0, seed));
        float ring_ = exp(-pow((r - 0.47) / 0.085, 2.0)) * (0.04 + 2.2 * arm * arm) * (0.75 + 0.6 * sin(a + t * 1.1));
        body = max(smoothstep(0.42, 0.37, r), saturate(ring_));
        heat = saturate(ring_ * 0.95) * step(0.36, r) + smoothstep(0.016, 0.0, abs(r - 0.378)) * 0.8 * (0.4 + 0.6 * arm);
        float dust = smoothstep(0.62, 0.95, arm) * smoothstep(1.0, 0.5, r);
        body = max(body, dust * 0.6); heat = max(heat, dust * 0.5);
        through = smoothstep(1.0, 0.45, r) * step(0.38, r);
    }
    else if (kind == 7)
    {
        // A splinter of nothing. No glow, no eye: only an edge so sharp that the light breaks on it.
        float bend = p.x - 0.16 * (1.0 - p.y * p.y) + 0.05 * sin(p.y * 4.0 + seed), w = 0.21 * (p.y > 0.15 ? saturate((1.0 - p.y) / 0.85) : pow(saturate((p.y + 1.0) / 1.15), 0.8));
        float d = abs(bend) - w;
        for (int i = 0; i < 4; i++)
        {
            // Barbs, swept back, each to a point.
            float k = float(i), root = 0.35 - 0.36 * k, side = frac(k * 0.5) < 0.25 ? 1.0 : -1.0, long_ = 0.42 + 0.16 * frac(k * 0.618 + seed);
            float u = (root - p.y) / long_, x = side * bend - w * 0.5 - u * (0.20 + 0.10 * k * 0.4);
            d = min(d, max(abs(x) - 0.055 * saturate(1.0 - u), max(-u, u - 1.0)));
        }
        body = smoothstep(0.008, -0.008, d);
        heat = smoothstep(0.016, 0.0, abs(d)) * smoothstep(-0.9, 0.7, p.y) * (bend > 0.0 ? 1.0 : 0.18);
        through = 0.0;
    }
    else
    {
        for (int i = 0; i < 4; i++)
        {
            float k = float(i), beat = floor(t * 26.0 + k * 0.37);
            float w = (Val(float2(p.y * 3.4 + beat * 3.7, k * 5.1 + seed)) - 0.5) * 1.1 + (Val(float2(p.y * 11.0 - beat * 2.3, k + seed)) - 0.5) * 0.32;
            float d = abs(p.x - w * (0.35 + 0.65 * back));
            heat += 0.0065 / (d + 0.009) * step(0.3, Rnd(float2(beat, k)));
        }
        float ball = exp(-dot(p - float2(0.0, 0.35), p - float2(0.0, 0.35)) * 60.0);
        heat = saturate(heat * smoothstep(-1.0, -0.2, p.y) * smoothstep(1.0, 0.6, p.y) * smoothstep(1.0, 0.5, abs(p.x)) + ball * 1.3);
        body = heat * 0.4;
    }
    return float3(saturate(body), saturate(heat), saturate(through));
}

// ---------------------------------------------------------------- A line. x across -1 to 1, y in widths along it, age 0 to 1.

float3 Drawn(int kind, float2 p, float t, float seed, float age)
{
    float gone = 1.0 - age, body = 0.0, heat = 0.0, x = p.x;
    if (kind == 1)
    {
        for (int i = 0; i < 4; i++)
        {
            float k = float(i), w = sin(p.y * (0.9 + 0.23 * k) + k * 1.9 + t * 3.0 + seed) * (0.22 + 0.5 * age) + sin(p.y * 3.1 + k * 4.0) * 0.06, d = abs(x - w);
            body = max(body, smoothstep(0.14, 0.05, d) * 0.8); heat = max(heat, smoothstep(0.05, 0.0, d) * (0.4 + 0.6 * Val(float2(p.y * 2.0 - t * 14.0, k))));
        }
    }
    else if (kind == 2)
    {
        float n = Fbm(float2(x * 2.0, p.y * 1.6) + seed), d = abs(x) - 0.42 * gone - (n - 0.5) * 0.7; float3 c = Cells(float2(x * 2.4, p.y * 1.7) + seed);
        body = smoothstep(0.06, -0.04, d); heat = body * (smoothstep(0.10, 0.0, c.x) * smoothstep(0.3, 0.7, c.y) + 0.10 * c.y);
    }
    else if (kind == 3)
    {
        float cell = floor(p.y * 0.8), a = Rnd(float2(cell, seed)) * 6.28 + t * 3.0; float2 q = Spin(float2(x - (Rnd(float2(cell, 3.0)) - 0.5) * 0.9, (frac(p.y * 0.8) - 0.5) * 1.25), a);
        float d = Slab(q, float2(0.30, 0.42) * gone) + Fbm(q * 4.0 + cell) * 0.12; body = smoothstep(0.02, -0.02, d); heat = body * smoothstep(-0.12, 0.0, d);
    }
    else if (kind == 4)
    {
        // Chain, link by link, still red.
        float cell = floor(p.y * 0.75), flat_ = frac(cell * 0.5) * 2.0; float2 q = float2(x, (frac(p.y * 0.75) - 0.5) * 1.75);
        float d = flat_ < 0.5 ? abs(length(float2(q.x * 1.25, q.y * 0.82)) - 0.52) - 0.17 : Slab(q, float2(0.13, 0.86)) - 0.07;
        float3 c = Cells(p * 2.0 + seed); body = smoothstep(0.05, -0.03, d); heat = body * saturate(smoothstep(0.08, 0.0, c.x) * c.y + smoothstep(-0.05, 0.0, d) * 0.55 + 0.5 * smoothstep(0.55, 0.8, Fbm(p * 0.7 + seed))) * (0.4 + 0.6 * gone);
    }
    else if (kind == 5)
    {
        float cell = floor(p.y * 0.6), r = Rnd(float2(cell, seed)); float2 q = float2(x - (r - 0.5) * 0.8, frac(p.y * 0.6) - 0.5); q = Spin(q, (r - 0.5) * 1.6);
        float shard = 1.0 - (abs(q.x) * (3.4 + 2.0 * r) + abs(q.y) * 1.7), core = smoothstep(0.10 * gone + 0.01, 0.0, abs(x));
        body = max(smoothstep(0.0, 0.1, shard) * 0.5, core); heat = max(core, smoothstep(0.10, 0.0, abs(shard - 0.04)) * 0.8 * step(0.0, shard));
    }
    else if (kind == 6)
    {
        float w1 = sin(p.y * 1.3 - t * 16.0) * (0.55 * gone + 0.05), w2 = -w1; float d = min(abs(x - w1), abs(x - w2));
        body = max(smoothstep(0.5 * gone, 0.2 * gone, abs(x)), smoothstep(0.16, 0.05, d)); heat = smoothstep(0.09, 0.0, d);
    }
    else if (kind == 7)
    {
        // A cut through the picture: black, straight, jagged at the edges, with one hair of light along it.
        float tooth = abs(frac(p.y * 0.31 + seed) - 0.5) * 2.0, tooth2 = abs(frac(p.y * 0.83 - seed) - 0.5) * 2.0, wide = (0.34 + 0.46 * tooth * tooth + 0.20 * tooth2 * tooth2 * tooth2) * pow(gone, 0.7);
        float d = abs(x) - wide; body = smoothstep(0.03, -0.03, d);
        heat = smoothstep(0.05, 0.0, abs(d)) * (x > 0.0 ? 0.85 : 0.12) + smoothstep(0.05, 0.0, abs(x)) * smoothstep(0.22, 0.0, age) * 0.9;
    }
    else if (kind == 8)
    {
        for (int i = 0; i < 3; i++)
        {
            float k = float(i), beat = floor(t * 30.0 + k * 0.4), w = (Val(float2(p.y * 0.55 + beat * 4.0, k * 7.0 + seed)) - 0.5) * 1.3 + (Val(float2(p.y * 2.3 - beat, k)) - 0.5) * 0.35;
            heat += (k < 0.5 ? 0.024 : 0.009) / (abs(x - w) + 0.014);
        }
        heat = saturate(heat * gone * smoothstep(1.0, 0.7, abs(x))); body = heat * 0.3;
    }
    else
    {
        float n = Fbm(float2(x * 1.6 + seed, p.y * 0.8 - t * 7.0)), f = 1.0 - abs(x) / (0.75 * gone + 0.08) + (n - 0.5) * 1.5, vein = 1.0 - abs(Fbm(float2(x * 2.6 - seed, p.y * 0.9 - t * 8.0)) - 0.47) * 8.0;
        body = smoothstep(0.0, 0.4, f); heat = saturate(f * 0.75 + (n - 0.5) * 1.4 - 0.10) + saturate(vein) * 0.35 * smoothstep(0.0, 0.4, f);
    }
    return float3(saturate(body) * smoothstep(1.0, 0.75, age), saturate(heat) * gone, 0.0);
}

// ---------------------------------------------------------------- What it leaves on the ground. p from -1 to 1, age 0 to 1.

float3 Marked(int kind, float2 p, float seed, float age, float big)
{
    float r = length(p), a = atan2(p.y, p.x), open_ = 1.0 - pow(1.0 - saturate(age * 5.0), 3.0), rag = (Fbm(float2(a * 1.9 + seed, seed)) - 0.5) * 0.35 + (Fbm(p * 6.0 * big + seed) - 0.5) * 0.22 / big;
    float edge = open_ * 0.86 + rag * open_, in_ = smoothstep(edge, edge - 0.14, r), front = exp(-pow((r - edge) * big / 0.035, 2.0)) * (1.0 - smoothstep(0.08, 0.26, age)) * smoothstep(0.52, 0.80, Val(float2(a * 23.0 * big + seed * 3.0, r * 30.0 * big - age * 20.0))) * 0.45, cool = pow(1.0 - age, 1.6), body = 0.0, heat = 0.0;
    if (kind == 5)
    {
        // Frost: six arms, and arms on the arms, none quite straight.
        float b = a + (Val(p * 7.0 + seed) - 0.5) * 0.16, f = 0.0;
        for (int i = 0; i < 3; i++)
        {
            float k = float(i), turn_ = b + k * 0.71 + seed, w = 6.2832 / (5.0 + k * 2.0);
            turn_ = abs(turn_ - w * floor(turn_ / w + 0.5));
            float2 q = r * float2(cos(turn_), sin(turn_)); float reach = 1.0 - 0.24 * k;
            f = max(f, smoothstep(0.016 * (1.2 - r), 0.0, q.y) * step(r, reach));
            float u = frac(q.x * 9.0 - q.y * 7.0) - 0.5; f = max(f, smoothstep(0.10, 0.0, abs(u)) * smoothstep(0.15 * (1.0 - q.x), 0.0, q.y) * step(r, reach) * 0.75);
        }
        body = in_ * (0.22 + 0.55 * f); heat = in_ * f * cool * 0.45;
    }
    else if (kind == 1)
    {
        float sp = abs(frac(a * 11.0 / 6.2832 + (Val(float2(r * 6.0 * big, seed)) - 0.5) * 0.5) - 0.5), web = abs(frac(r * 6.0 * big + 0.10 * sin(a * 11.0)) - 0.5);
        float f = max(smoothstep(0.05 / (r * 3.0 + 0.3), 0.0, sp), smoothstep(0.07, 0.0, web) * step(0.3, Val(float2(floor(r * 6.0 * big), floor(a * 11.0 / 6.2832)) + seed)));
        body = in_ * f * 0.75; heat = in_ * f * cool * 0.55;
    }
    else if (kind == 7)
    {
        // The ground is struck through from one point: black spikes, long and short, none curved.
        float sector = a * 13.0 / 6.2832 + seed, id = floor(sector), f = abs(frac(sector) - 0.5) * 2.0, reach = (0.30 + 0.66 * Rnd(float2(id, seed))) * open_;
        float sector2 = a * 29.0 / 6.2832 - seed, id2 = floor(sector2), f2 = abs(frac(sector2) - 0.5) * 2.0, reach2 = (0.12 + 0.40 * Rnd(float2(id2, seed + 3.0))) * open_;
        float d = max(r - reach * (1.0 - f), r - 2.0), d2 = r - reach2 * (1.0 - f2); d = min(min(d, d2), r - 0.11 * open_);
        body = smoothstep(0.012, -0.012, d); heat = smoothstep(0.020, 0.0, abs(d)) * cool * 0.55;
        return float3(body * smoothstep(1.0, 0.72, age), heat * smoothstep(1.0, 0.9, r), 0.0);
    }
    else if (kind == 6)
    {
        float turn_ = kind == 6 ? log(r + 0.04) * 2.6 - age * 4.0 : 0.0, n = kind == 6 ? Fbm(float2((a + turn_) * 2.0, r * 4.0 * big + seed)) : Fbm(p * 3.4 * big + float2(seed, Fbm(p * 2.0 * big + seed) * 1.6)), vein = abs(n - 0.48);
        body = in_ * smoothstep(1.0, 0.1, r) * (0.72 + 0.28 * n); heat = in_ * smoothstep(0.045 / big, 0.0, vein) * cool * (kind == 6 ? 0.8 : 0.6);
    }
    else if (kind == 3)
    {
        float n = Fbm(p * 5.0 * big + seed), hole = smoothstep(0.02, 0.0, abs(n - 0.35 - age * 0.35)); body = in_ * smoothstep(1.0, 0.2, r) * 0.6; heat = in_ * hole * cool;
    }
    else
    {
        // Stone gives: plates, and what is under them shows through.
        float3 c = Cells(p * big * (kind == 2 ? 5.0 : 3.6) + seed); float crack = smoothstep(kind == 2 ? 0.07 : 0.05 + 0.05 * (1.0 - r), 0.0, c.x + (Val(p * 22.0 * big) - 0.5) * 0.03) * smoothstep(0.30, 0.62, Fbm(p * 2.6 * big + seed) + 0.25 * (1.0 - r));
        body = in_ * max(crack * 0.95, smoothstep(0.95, 0.0, r) * 0.42 * Fbm(p * 4.0 + seed)); heat = in_ * crack * cool * smoothstep(0.95, 0.25, r) * (kind == 2 ? 0.7 : 1.0);
    }
    return float3(saturate(max(body, front * 0.5)) * smoothstep(1.0, 0.72, age) * smoothstep(1.0, 0.9, r), saturate(heat + front * 0.65) * smoothstep(1.0, 0.9, r), 0.0);
}

// ---------------------------------------------------------------- What stands up out of the ground. x from -1 to 1, y 0 at the foot to 1
// at the top, tall how many times higher than half its width. It shoots up, stands, and is eaten away.

float3 Risen(int kind, float2 p, float t, float seed, float age, float tall)
{
    float up = 1.0 - pow(1.0 - saturate(age * 5.5), 3.0), gone = smoothstep(0.42, 1.0, age), Y = p.y * tall, body = 0.0, heat = 0.0, through = 0.0;
    float h = p.y / max(up, 0.02);
    if (kind == 0)
    {
        // A tower of fire. The black is part of it: soot rolls up its sides and closes over the top.
        Y = p.y * max(tall, 5.0); gone = smoothstep(0.55, 1.0, age);
        float sway = (Fbm(float2(p.x * 0.8 + seed, Y * 0.42 - t * 1.5)) - 0.47) * (0.20 + 1.0 * p.y), x = p.x + sway + 0.10 * sin(Y * 1.1 - t * 3.6 + seed) * p.y, f = -9.0;
        float lick = Fbm(float2(x * 2.0 - seed, Y * 0.95 - t * 3.0)), fine = Fbm(float2(x * 5.2 + seed, Y * 2.3 - t * 5.8));
        for (int i = 0; i < 5; i++)
        {
            // Five tongues out of one root; each goes its own way and tears off at its own height.
            float k = float(i), side = (k - 2.0) * 0.5, long_ = (1.0 - 0.17 * abs(side) * 2.0) * (0.80 + 0.20 * sin(t * (3.1 + k) + k * 2.0 + seed)), g = h / long_;
            float at = side * (0.34 + 0.42 * p.y) + 0.13 * sin(Y * 1.6 - t * (4.2 + 0.5 * k) + k * 2.3) * (0.2 + p.y), wide = (0.46 - 0.07 * abs(side)) * pow(saturate(1.03 - g), 0.70) + 0.003;
            f = max(f, 1.0 - abs(x - at) / wide - step(1.03, g) * 9.0);
        }
        f = max(f, 1.0 - abs(x) / 0.80 - p.y * 2.2) + (lick - 0.5) * 1.5 - gone * 1.7;
        body = smoothstep(-0.05, 0.42, f);
        float vein = saturate(1.0 - abs(fine - 0.47) * 8.5);
        heat = saturate(f * 0.92 - 0.08 + (fine - 0.5) * 1.5) * lerp(1.15, 0.42, h) + vein * 0.42 * smoothstep(0.0, 0.5, f);
        heat *= step(h, 1.08);
        float spark = smoothstep(0.90, 0.985, Val(float2(p.x * 9.0 + seed, Y * 5.0 - t * 8.0))) * smoothstep(1.0, 0.55, abs(p.x)) * (1.0 - gone);
        heat = max(heat, spark);
    }
    else if (kind == 1)
    {
        // Black sails, let go: each a strip of cloth with a lit hem.
        for (int i = 0; i < 4; i++)
        {
            float k = float(i), a = t * (2.0 + 0.4 * k) + k * 1.7 + seed, w = sin(Y * 0.85 - a) * (0.16 + 0.34 * p.y) + (k - 1.5) * 0.24 * (0.5 + p.y);
            float broad = (0.27 + 0.11 * sin(Y * 0.6 + a * 0.7)) * (0.72 + 0.28 * cos(Y * 0.5 + k * 2.0 - a * 0.5)) * smoothstep(1.02, 0.75, h) + 0.012;
            float d = abs(p.x - w) - abs(broad), fold = 0.5 + 0.5 * sin((p.x - w) / max(abs(broad), 0.02) * 4.0 + Y * 1.1 + a);
            float tear = step(0.30 + gone * 0.9, Val(float2((p.x - w) * 9.0 + k * 5.0, Y * 2.0)) + 0.25);
            float here = smoothstep(0.02, -0.02, d) * step(h, 1.0) * tear;
            body = max(body, here * 0.86);
            heat = max(heat, step(h, 1.0) * (smoothstep(0.030, 0.0, abs(d)) * (0.5 + 0.5 * Val(float2(Y * 2.0 - t * 7.0, k))) + here * (pow(fold, 5.0) * 0.30 + 0.05)) * (1.0 - gone));
        }
    }
    else if (kind == 3)
    {
        // A whole library going up: pages in a whirl, every edge alight.
        for (int i = 0; i < 16; i++)
        {
            float k = float(i), u = frac(k * 0.0625 + t * 0.55 + seed), a = u * 9.0 + k * 2.4 + t * 2.2, r = (0.16 + 0.62 * u) * (0.7 + 0.3 * sin(k * 5.0));
            float2 c = float2(cos(a) * r, u * up); float near_ = 0.75 + 0.35 * sin(a);
            float2 q = Spin(float2(p.x - c.x, (p.y - c.y) * tall), a * 0.9 + k) / near_; q.x /= 0.30 + 0.70 * abs(cos(a * 1.7 + k));
            float d = Slab(q, float2(0.11, 0.15)) + Val(q * 22.0 + k * 9.0) * 0.045 + gone * 0.16 * frac(k * 0.37 + 0.3);
            float page = smoothstep(0.014, -0.010, d);
            body = max(body, page); heat = max(heat, page * smoothstep(-0.045, 0.0, d) * (0.55 + 0.45 * near_));
        }
        float x = p.x + sin(Y * 1.4 - t * 5.0) * 0.22 * p.y, f = 1.0 - abs(x) / (0.12 + 0.34 * p.y) + (Fbm(float2(x * 3.0, Y * 1.3 - t * 3.6) + seed) - 0.5) * 1.9 - gone * 1.4;
        heat = max(heat, saturate(f * 0.50) * smoothstep(1.0, 0.55, h) * 0.75); body = max(body, smoothstep(0.0, 0.7, f) * 0.45 * step(h, 1.0));
    }
    else if (kind == 4)
    {
        // The ground bleeds iron: a thick jet with a crust that breaks as it climbs, and gouts that fall away on both sides.
        float x = p.x + (Fbm(float2(seed, Y * 0.8 - t * 2.0)) - 0.47) * 0.30, wide = 0.20 + 0.20 * pow(saturate(1.0 - p.y), 2.5) + 0.12 * smoothstep(0.72, 1.0, h);
        float f = 1.0 - abs(x) / wide + (Fbm(float2(x * 3.0 + seed, Y * 1.2 - t * 4.6)) - 0.5) * 1.1 - gone * 1.5; f *= step(h, 1.0);
        float3 c = Cells(float2(x * 4.0, Y * 1.25 - t * 3.8) + seed); float crust = smoothstep(0.03, 0.24, c.x) * step(0.35, c.y + 0.35 * h);
        body = smoothstep(0.0, 0.18, f); heat = body * (1.0 - 0.80 * crust) * lerp(1.1, 0.7, h);
        for (int i = 0; i < 9; i++)
        {
            float k = float(i), u = frac(t * (0.75 + 0.05 * k) + k * 0.37 + seed), side = (frac(k * 0.618) - 0.5) * 2.2, top = 0.62 + 0.38 * frac(k * 0.71);
            float2 c2 = float2(side * u, (3.9 * u * (1.0 - u)) * top * up), v = float2(side, 3.9 * (1.0 - 2.0 * u) * top * tall);
            float2 q = float2(p.x - c2.x, (p.y - c2.y) * tall); v = normalize(v); float l = dot(q, v), s = length(q - v * clamp(l, -0.20, 0.03));
            float drop = smoothstep(0.060, 0.012, s) * (1.0 - gone); body = max(body, drop); heat = max(heat, drop * (1.15 - 0.5 * u));
        }
    }
    else if (kind == 6)
    {
        // Everything loose is drawn up into a black moon.
        float2 m = float2(p.x, (p.y - 0.78) * tall); float r = length(m), size = 0.42 * up * (1.0 - 0.75 * gone), a = atan2(m.y, m.x);
        float corona = exp(-abs(r - size) / 0.045) + exp(-max(r - size, 0.0) / 0.22) * 0.34 * (0.45 + 0.75 * Fbm(float2(a * 2.2 + t * 0.8, r * 3.0 - t) + seed));
        float moon = smoothstep(size + 0.012, size - 0.012, r);
        for (int i = 0; i < 5; i++)
        {
            float k = float(i), w = sin(Y * 1.5 + t * 5.5 + k * 1.2566) * (0.62 * (1.0 - smoothstep(0.0, 0.8, p.y)) + 0.05), d = abs(p.x - w), front_ = 0.5 + 0.5 * cos(Y * 1.5 + t * 5.5 + k * 1.2566);
            float line_ = smoothstep(0.055, 0.0, d) * step(p.y, 0.78) * smoothstep(0.35, 0.8, Val(float2(Y * 2.4 - t * 11.0, k * 3.0 + seed)));
            heat = max(heat, line_ * (0.25 + 0.75 * front_)); body = max(body, smoothstep(0.12, 0.02, d) * step(p.y, 0.78) * 0.5);
        }
        body = max(max(body, moon), saturate(corona * 0.5)); heat = max(heat * (1.0 - moon), corona * (1.0 - moon)) * (1.0 - gone) * up;
        through = (1.0 - moon) * smoothstep(0.75, 0.40, r) * 0.6;
    }
    else if (kind == 7)
    {
        // Blades of plain black, driven up in one stroke. They stand, and then they break like glass.
        float stab = 1.0 - pow(1.0 - saturate(age * 9.0), 4.0), d = 9.0, lit = 0.0, face = 0.0;
        for (int i = 0; i < 9; i++)
        {
            float k = float(i), n = Rnd(float2(k, seed)), root = (k - 4.0) * 0.135 + (n - 0.5) * 0.08, high = (1.0 - 0.17 * abs(k - 4.0) * (0.6 + 0.8 * n)) * stab * (0.80 + 0.20 * Rnd(float2(seed, k + 5.0)));
            float lean = root * 0.75 + (n - 0.5) * 0.10, u = p.y / max(high, 0.03), x = p.x - root - lean * p.y - 0.05 * sin(u * 2.2 + k) * u, w = (0.050 + 0.045 * n) * saturate(1.0 - u) * (0.55 + 0.45 * saturate(u * 5.0));
            float e = max(abs(x) - w, (u - 1.0) * 0.5);
            if (e < d) { d = e; lit = x > 0.0 ? 1.0 : 0.10; face = x > -w * 0.15 ? 1.0 : 0.0; }
        }
        float3 c = Cells(float2(p.x * 7.0, p.y * tall * 2.2) + seed); float hole = gone * 1.35 - c.y;
        body = smoothstep(0.006, -0.006, d) * step(hole, 0.0);
        heat = (smoothstep(0.012, 0.0, abs(d)) * lit * (0.55 + 0.45 * smoothstep(0.0, 0.6, p.y)) + body * face * 0.022 + smoothstep(0.05, 0.0, abs(hole)) * step(0.02, gone) * body * 0.5) * step(hole, 0.0);
        return float3(saturate(body), saturate(heat), 0.0);
    }
    else if (kind == 8)
    {
        // It comes down, not up: the sky earths itself here.
        for (int i = 0; i < 4; i++)
        {
            float k = float(i), beat = floor(t * 24.0 + k * 0.31), off = (Val(float2(Y * 0.9 + beat * 3.1, k * 7.0 + seed)) - 0.5) * 1.05 + (Val(float2(Y * 3.4 - beat * 1.7, k * 3.0)) - 0.5) * 0.30;
            float w = off * smoothstep(0.0, 0.22, p.y) * (k < 0.5 ? 0.62 : 1.0) + (k - 1.5) * 0.30 * p.y * step(0.5, k), d = abs(p.x - w);
            heat += (k < 0.5 ? 0.020 : 0.0065) / (d + 0.008) * step(0.22, Rnd(float2(beat, k + 1.0))) * (k < 0.5 ? 1.0 : smoothstep(0.02, 0.20, p.y));
        }
        float2 q = float2(p.x, p.y * tall); heat += exp(-dot(q, q) * 7.0) * 1.3;
        heat = saturate(heat * smoothstep(1.0, 0.7, abs(p.x)) * smoothstep(1.0, 0.92, p.y)) * (1.0 - smoothstep(0.25, 0.9, age)); body = heat * 0.35;
    }
    else
    {
        // Coral and ice stand as real shapes (LampSpire.shader); this is the breath that goes up with them.
        float x = p.x + (Fbm(float2(p.x * 1.4 + seed, Y * 0.7 - t * 1.6)) - 0.47) * 0.9 * (0.3 + p.y), f = 1.0 - abs(x) / (0.30 + 0.45 * p.y) + (Fbm(float2(x * 3.4 - seed, Y * 1.5 - t * 2.4)) - 0.5) * 1.6 - gone * 1.5;
        body = smoothstep(0.1, 0.9, f) * 0.34 * smoothstep(1.0, 0.5, h); heat = body * 0.42 + smoothstep(0.86, 0.98, Val(float2(p.x * 11.0 + seed, Y * 6.0 - t * 3.5))) * smoothstep(1.0, 0.4, h) * smoothstep(1.0, 0.5, abs(p.x)) * (1.0 - gone);
        through = 0.5;
    }
    float foot = smoothstep(0.0, 0.03, p.y), rim = smoothstep(1.0, 0.82, abs(p.x)) * smoothstep(1.0, 0.94, p.y);
    return float3(saturate(body) * rim, saturate(heat) * rim * (0.6 + 0.4 * foot), saturate(through));
}

/// Deep to bright to almost white, and the colour of the dark around it.
float3 Burn(float3 deep, float3 bright, float3 accent, float heat)
{
    float3 c = lerp(deep, bright, smoothstep(0.02, 0.5, heat));
    return lerp(c, accent, smoothstep(0.62, 1.05, heat));
}
