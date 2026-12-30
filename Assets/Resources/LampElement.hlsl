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
        // Darkness that looks back.
        float2 q = p; q += (float2(Fbm(p * 2.4 + t * 1.3 + seed), Fbm(p * 2.4 - t * 1.1 + 5.0 + seed)) - 0.47) * 0.75;
        float f = 1.0 - length(float2(q.x / 0.62, (q.y + 0.10 * back) / 0.85));
        body = smoothstep(0.0, 0.42, f);
        float lid = 0.055 * (0.75 + 0.25 * sin(t * 2.0 + seed)) * (1.0 - pow(saturate(abs(p.x) / 0.27), 2.0));
        float eye = abs(p.y - 0.12 - p.x * p.x * 0.4) - lid;
        heat = smoothstep(0.02, -0.02, eye) * step(abs(p.x), 0.27) * (1.0 - smoothstep(0.03, 0.012, abs(p.x)));
        heat += smoothstep(0.16, 0.0, abs(f - 0.05)) * 0.16 * Fbm(p * 5.0 + t * 2.0);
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
        float n = Fbm(float2(x * 1.5 + seed, p.y * 0.45 - t * 6.0)), wide = (0.80 + 0.2 * n) * pow(gone, 0.5);
        body = smoothstep(wide, wide * 0.55, abs(x) + (n - 0.5) * 0.55);
        float vein = abs(x - (Fbm(float2(p.y * 0.35 - t * 5.0, seed)) - 0.47) * 0.7); heat = smoothstep(0.09 * gone + 0.012, 0.0, vein) + 0.35 * smoothstep(0.14, 0.0, abs(abs(x) + (n - 0.5) * 0.55 - wide * 0.72)) * n;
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
    else if (kind == 6 || kind == 7)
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

/// Deep to bright to almost white, and the colour of the dark around it.
float3 Burn(float3 deep, float3 bright, float3 accent, float heat)
{
    float3 c = lerp(deep, bright, smoothstep(0.02, 0.5, heat));
    return lerp(c, accent, smoothstep(0.62, 1.05, heat));
}
