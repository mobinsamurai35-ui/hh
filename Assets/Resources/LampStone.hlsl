// Weathered stone for things seen from far away: courses of blocks, stains that ran down them, broken edges,
// shadows and hollows from a map of the building's own heights. The web previews run this same file.

float stoneHash(float3 p)
{
    p = frac(p * 0.3183099 + float3(0.71, 0.113, 0.419));
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float stoneNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(stoneHash(i), stoneHash(i + float3(1.0, 0.0, 0.0)), f.x), lerp(stoneHash(i + float3(0.0, 1.0, 0.0)), stoneHash(i + float3(1.0, 1.0, 0.0)), f.x), f.y),
                lerp(lerp(stoneHash(i + float3(0.0, 0.0, 1.0)), stoneHash(i + float3(1.0, 0.0, 1.0)), f.x), lerp(stoneHash(i + float3(0.0, 1.0, 1.0)), stoneHash(i + float3(1.0, 1.0, 1.0)), f.x), f.y), f.z);
}

float stoneFbm(float3 p)
{
    return stoneNoise(p) * 0.50 + stoneNoise(p * 2.03 + 7.1) * 0.26 + stoneNoise(p * 4.11 + 3.7) * 0.14 + stoneNoise(p * 8.23 + 1.3) * 0.10;
}

// x: height of the surface in metres. y: how deep in a joint. z: tone of this block. 'fine' fades what is smaller than a pixel.
float3 stoneBlocks(float3 w, float3 n, float fine)
{
    float3 a = abs(n);
    float2 uv = a.y > 0.75 ? w.xz : (a.x > a.z ? w.zy : w.xy);
    float2 size = float2(4.6, 2.1);
    float row = floor(uv.y / size.y);
    float shift = stoneHash(float3(row, 3.0, 1.0));
    float2 cell = float2(uv.x / size.x + shift, uv.y / size.y);
    float2 id = floor(cell);
    float2 f = frac(cell);
    float2 edge = min(f, 1.0 - f) * size;
    float wander = (stoneNoise(w * 1.3) - 0.5) * 0.16;
    float joint = 1.0 - smoothstep(0.03, 0.24, min(edge.x, edge.y) + wander);
    float tone = stoneHash(float3(id, 5.0));
    float chipped = smoothstep(0.70, 0.80, stoneFbm(w * 0.42 + tone * 9.0));
    float h = -0.20 * joint - 0.24 * chipped + 0.10 * tone + 0.20 * stoneFbm(w * 0.9);
    return float3(h * fine, joint * fine, tone);
}

float3 stoneColor(float3 w, float3 n, float3 base_, float3 blocks, float fine)
{
    float broad = stoneFbm(w * 0.035 + 11.0);
    float mottled = stoneFbm(w * float3(0.22, 0.22, 0.22));
    // Rain carries soot down the walls in streaks, longest under the edges.
    float run = stoneFbm(float3(w.x * 0.55, w.y * 0.030, w.z * 0.55));
    float streak = smoothstep(0.46, 0.72, run) * (1.0 - saturate(abs(n.y) * 1.4));
    float3 c = base_ * (0.62 + 0.76 * broad) * (0.80 + 0.40 * mottled) * lerp(1.0, 0.74 + 0.52 * blocks.z, 0.35 + 0.65 * fine);
    c *= 1.0 - 0.58 * blocks.y;
    c = lerp(c, base_ * float3(0.30, 0.27, 0.26), streak * 0.72);
    // Pale lime where water dries, dust on everything that faces up.
    float lime = smoothstep(0.60, 0.80, stoneFbm(w * float3(0.16, 0.055, 0.16) + 31.0)) * (1.0 - streak);
    c = lerp(c, base_ * 1.75 + 0.012, lime * 0.42);
    c = lerp(c, float3(0.21, 0.185, 0.155) * (0.6 + 0.6 * mottled), saturate(n.y - 0.35) * 0.45 * smoothstep(0.35, 0.65, broad));
    return c;
}

// The normal after the relief, from how the height changes across the screen.
float3 stoneNormal(float3 w, float3 n, float h)
{
    float3 dx = ddx(w);
    float3 dy = ddy(w);
    float3 r1 = cross(dy, n);
    float3 r2 = cross(n, dx);
    float det = dot(dx, r1);
    float3 g = (det < 0.0 ? -1.0 : 1.0) * (ddx(h) * r1 + ddy(h) * r2);
    float3 m = abs(det) * n - g * 1.6;
    return dot(m, m) > 1e-12 ? normalize(m) : n;
}
