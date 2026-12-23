// The animated title screen (Kayla's alley, Dec 23): STRIKE that crawls and breathes, rain with depth, ripples in the
// wet street, and drops that hit the glass, bend the picture and slide away. Plain math shared by the Unity shader and
// the preview renderer (tools/ui/title_preview.py), so what is tuned there is what ships.

#define ART_ASPECT 0.5625
#define TAU 6.2831853

float  hash1(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float2 hash2(float2 p) { float n = hash1(p); return float2(n, hash1(p + n + 7.7)); }
float3 noise3(float2 uv) { return tex2Dlod(_Noise, float4(uv, 0.0, 0.0)).rgb; }
float  fog(float2 uv) { return noise3(uv).r * 0.6 + noise3(uv * 2.03 + 0.37).g * 0.4; }

// One sheet of falling rain. q: height-1 screen space. Returns the streaks' brightness
float rainSheet(float2 q, float scale, float speed, float len, float width, float density, float t)
{
    q.x += q.y * 0.17;                                    // the wind leans it
    float2 g = float2(q.x * scale, q.y * scale / len);
    float col = floor(g.x);
    float r = hash1(float2(col, scale));
    g.y += t * speed * (0.8 + 0.4 * r) + r * 31.0;
    float2 id = float2(col, floor(g.y));
    float2 f = frac(g);
    float2 h = hash2(id + scale);
    float on = step(1.0 - density, h.x);
    float x = abs(f.x - 0.2 - 0.6 * h.y);
    float body = smoothstep(width, 0.0, x);
    float tail = smoothstep(0.0, 0.12, f.y) * smoothstep(1.0, 0.25, f.y);
    return on * body * tail * (0.45 + 0.55 * h.y);
}

// Rings spreading where drops land on the street. g: street-plane coordinates. xy = slope, z = the bright splash at impact
float3 ripples(float2 g, float t)
{
    float3 sum = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 3; k++)
    {
        float2 gg = g * (1.0 + 0.37 * float(k)) + float2(3.7, 9.1) * float(k);
        float2 id = floor(gg);
        float2 f = frac(gg) - 0.5;
        float seed = hash1(id + float(k) * 11.0);
        float life = t * (0.9 + 0.5 * seed) + seed * 9.0;
        float age = frac(life);
        float2 at = (hash2(id + floor(life)) - 0.5) * 0.5;
        float2 d = f - at;
        float dist = length(d) + 1e-4;
        float ring = dist - age * 0.42;
        float wave = sin(ring * 62.0) * exp(-ring * ring * 420.0) * (1.0 - age) * (1.0 - age);
        sum.xy += d / dist * wave;
        sum.z += exp(-dist * dist * 900.0) * smoothstep(0.10, 0.0, age);
    }
    return sum;
}


// The whole alley at a point of the screen (height-1 space, centre 0)
float3 alley(float2 p, float t, float soft)
{
    float2 q = (p - _Pan.xy) / _Pan.z;                     // slow push-in
    float2 a = float2(q.x / ART_ASPECT + 0.5, q.y + 0.5);
    float2 ca = clamp(a, 0.002, 0.998);
    float inside = smoothstep(0.0, 0.05, a.x) * smoothstep(1.0, 0.95, a.x);

    // street plane: rows bunch up toward the vanishing point
    float depth = max(0.385 - ca.y, 0.004);
    float2 street = float2((ca.x - 0.5) * 0.30 / (depth + 0.06), 0.26 / (depth + 0.06));

    float4 m0 = tex2Dlod(_Mask, float4(ca, 0.0, 0.0));      // r purple, g green, b wet, a neon in the letters
    float3 rip = ripples(street * float2(3.2, 5.0), t) * smoothstep(0.01, 0.10, depth) * m0.b;

    // STRIKE is thick: the paint itself drags and folds while it moves
    float2 slow = float2(0.011, 0.031) * t;
    float2 warp = noise3(ca * float2(1.1, 1.7) + slow * 0.6).rg - 0.5;
    float2 fold = noise3(ca * float2(2.6, 4.2) + warp * 0.45 + slow).gb - 0.5;
    float liquid = max(m0.r, m0.g);
    float2 off = fold * 0.017 * liquid + rip.xy * float2(0.010, 0.006) * (1.0 - liquid * 0.6);
    float3 c = tex2Dlod(_MainTex, float4(clamp(ca + off, 0.002, 0.998), 0.0, soft * 2.6)).rgb;
    float4 m = tex2Dlod(_Mask, float4(clamp(ca + off * 0.8, 0.002, 0.998), 0.0, 0.0));

    // light it throws around: soft copies of the mask
    float4 glowNear = tex2Dlod(_Mask, float4(ca, 0.0, 3.6));
    float4 glowFar  = tex2Dlod(_Mask, float4(ca, 0.0, 5.6));
    float3 bile = float3(0.33, 0.74, 0.03);
    float3 bruise = float3(0.40, 0.05, 0.74);

    // it breathes: long, uneven, each pool out of step with the next; never a twinkle
    float ph = noise3(ca * 0.55 + 0.21).b * 9.0;
    float br = 0.5 + 0.5 * sin(t * 0.62 + ph + 0.9 * sin(t * 0.23 + ph * 1.7));
    br = br * br * (3.0 - 2.0 * br);
    float swell = 0.22 + 0.78 * br + _Surge * 1.8;

    // clots of black drifting through it, and a hot seam where it is thinnest
    float n = fog(ca * float2(3.4, 5.6) + warp * 0.7 + slow * 1.35);
    float clot = smoothstep(0.66, 0.36, n);
    float vein = pow(saturate(1.0 - abs(n - 0.60) * 13.0), 2.0);
    float3 tox = bruise * m.r + bile * m.g;
    float lum = dot(c, float3(0.3, 0.5, 0.2));
    c = lerp(c, c * float3(0.55, 0.50, 0.55), liquid * 0.75);              // drained: it swallows light before it gives any
    c = lerp(c, c * float3(0.22, 0.16, 0.22) + tox * 0.035, clot * liquid * 0.92);
    c += tox * (0.10 + lum * 0.95) * swell * (1.0 - clot * 0.9) * 0.85;
    c += (tox * 1.05 + float3(0.13, 0.12, 0.07) * liquid) * vein * swell * 0.85;

    // sick light on the wet stone, the walls and the fog
    float3 spill = bruise * glowNear.r + bile * glowNear.g;
    float3 wide = bruise * glowFar.r + bile * glowFar.g;
    float bounce = 1.0 - liquid;
    c += c * spill * 2.3 * swell * bounce + spill * 0.075 * swell * bounce;
    c += c * wide * 3.2 * swell + wide * 0.10 * swell;

    // fumes: they lift off it, lean with the wind, and thin out
    float3 fume = float3(0.0, 0.0, 0.0);
    for (int i = 1; i <= 5; i++)
    {
        float hgt = float(i) * 0.021;
        float2 sway = float2((noise3(float2(ca.y * 1.3 - t * 0.035, ca.x * 0.6 + float(i) * 0.13)).r - 0.5) * hgt * 1.5 - hgt * 0.16, 0.0);
        float4 src = tex2Dlod(_Mask, float4(clamp(ca - float2(0.0, hgt) + sway, 0.002, 0.998), 0.0, 3.3));
        float wisp = smoothstep(0.45, 0.78, fog(ca * float2(2.4, 1.5) + sway * 3.0 - float2(0.01, 0.052) * t + float(i) * 0.07));
        fume += (bruise * src.r + bile * src.g) * wisp * (1.0 - float(i) / 6.0);
    }
    fume = lerp(fume, float3(1.0, 1.0, 1.0) * dot(fume, float3(0.33, 0.34, 0.33)), 0.30);   // dirty, not candy
    c = lerp(c, c * 0.72, saturate(dot(fume, float3(0.5, 0.5, 0.5))) * 0.5) + fume * 0.42 * (0.35 + 0.65 * swell);

    // wet street: a cold glint on every ripple, sick-coloured near the STRIKE
    float glint = max(0.0, rip.x * 0.4 - rip.y) + rip.z * 1.3;
    c += glint * (float3(0.34, 0.42, 0.50) * 0.62 + (spill + wide) * 1.1);

    // fog rolling down the alley
    float2 mp = a * float2(0.50, 0.42);
    float mist = smoothstep(0.35, 0.80, tex2Dlod(_Noise, float4(mp + float2(0.007, -0.002) * t, 0.0, 3.5)).r * 0.65
                                      + tex2Dlod(_Noise, float4(mp * 1.9 - float2(0.005, 0.003) * t, 0.0, 3.0)).b * 0.35);
    float band = smoothstep(0.24, 0.36, ca.y) * smoothstep(0.62, 0.42, ca.y);
    c += float3(0.30, 0.36, 0.40) * mist * band * 0.26;

    // the neon still alive inside the letters: mostly holding, sometimes failing
    float cell = floor(ca.x * 7.0);
    float bad = step(0.86, hash1(float2(cell, floor(t * 0.35)))) * step(0.45, hash1(float2(cell, floor(t * 17.0))));
    float neon = (0.45 + 0.35 * sin(t * 1.1 + cell * 1.7)) * (1.0 - bad) + _Surge;
    c += float3(0.62, 0.25, 1.0) * (m0.a * 0.75 + tex2Dlod(_Mask, float4(ca, 0.0, 3.0)).a * 0.55) * neon;

    // ENTER: a low pulse, like something behind the plate
    float2 b = abs(ca - float2(0.5, 0.0955)) - float2(0.193, 0.031);
    float plate = smoothstep(0.012, 0.0, max(b.x, b.y));
    float beat = pow(0.5 + 0.5 * sin(t * 1.7), 3.0);
    c += plate * saturate(c.b - c.g * 0.95) * float3(1.1, 0.55, 1.5) * (0.10 + 0.85 * beat + _Surge * 2.0);

    // lightning: the sky first, then everything that faces it
    float sky = smoothstep(0.40, 0.92, ca.y);
    c += _Flash * (c * (1.0 + 2.6 * sky) + float3(0.10, 0.13, 0.18) * sky);

    // wide screens: her alley, out of focus, going dark at the sides
    float2 bg = float2(q.x / 2.4 + 0.5, q.y + 0.5);          // the surround lines up with the art
    float3 side = tex2Dlod(_Bg, float4(clamp(bg, 0.002, 0.998), 0.0, 0.0)).rgb * (1.0 + _Flash * 2.2);
    float reach = exp(-max(abs(a.x - 0.5) - 0.5, 0.0) * 5.0);
    side += (side * wide * 3.2 + wide * 0.10) * swell * reach + float3(0.30, 0.36, 0.40) * mist * band * 0.22;
    c = lerp(side, c, inside);

    // rain: far haze, middle, and a few big soft ones right in front of the lens
    float3 air = float3(0.55, 0.64, 0.72) * (1.0 + _Flash * 3.0) + (wide * 2.0 + spill) * swell * inside;
    float open = 0.45 + 0.55 * smoothstep(0.02, 0.55, p.y + 0.5);
    float rain = rainSheet(p, 95.0, 2.1, 9.0, 0.10, 0.34, t) * 0.13
               + rainSheet(p + 3.1, 52.0, 2.3, 11.0, 0.075, 0.30, t) * 0.20
               + rainSheet(p + 7.7, 25.0, 2.5, 12.0, 0.055, 0.17, t) * 0.24
               + rainSheet(p + 1.9, 8.0, 2.6, 9.0, 0.050, 0.06, t) * 0.17;
    return c + air * rain * open * (1.0 - soft);
}

// The glass in front of it all. uv 0-1, y up
float3 titleColor(float2 uv, float t)
{
    float2 p = float2((uv.x - 0.5) * _Aspect, uv.y - 0.5);
    float2 look = p;
    float shade = 0.0, shine = 0.0, glass = 0.0;
    for (int i = 0; i < 8; i++)
    {
        float4 d = _DropA[i];                              // xy centre, z radius, w strength 0-1
        float4 e = _DropB[i];                              // x streak length above it, y seed, z squash, w splat 0-1
        if (d.w <= 0.001) continue;
        float2 v = p - d.xy;

        // the wet track it leaves as it runs: narrow, wandering, broken into beads
        if (e.x > 0.001 && v.y > 0.0 && v.y < e.x)
        {
            float k = v.y / e.x;
            float wob = (noise3(float2(p.y * 0.55 + e.y, e.y)).r - 0.5) * d.z * 1.1 * smoothstep(0.0, 0.12, k);
            float bead = 0.35 + 0.65 * smoothstep(0.40, 0.62, noise3(float2(e.y * 3.1, p.y * 1.6)).g);
            float wd = d.z * (0.52 - 0.34 * k) * bead;
            float sx = (v.x - wob) / max(wd, 1e-4);
            float in1 = smoothstep(1.0, 0.25, abs(sx)) * smoothstep(1.0, 0.55, k) * d.w;
            look.x -= sx * wd * 1.5 * in1;
            glass = max(glass, in1 * 0.55);
            shade += in1 * smoothstep(0.1, 1.0, sx) * 0.16;
            shine += in1 * smoothstep(-0.25, -0.85, sx) * 0.10;
        }

        // the drop: a lumpy lens that turns the alley upside down
        v.y /= e.z;
        float ang = atan2(v.y, v.x);
        float lump = 1.0 + 0.07 * sin(ang * 3.0 + e.y * 17.0) + 0.05 * sin(ang * 5.0 - e.y * 31.0);
        lump += e.w * (0.30 * pow(abs(sin(ang * 4.5 + e.y * 9.0)), 6.0));                 // the crown as it bursts
        float rr = d.z * lump;
        float s = length(v) / max(rr, 1e-4);
        if (s < 1.12)
        {
            float in2 = smoothstep(1.0, 0.90, s) * d.w;
            float bulge = sqrt(saturate(1.0 - s * s));
            look = lerp(look, float2(d.x * 0.92, d.y + 0.05) - v * (4.2 + 3.2 * (1.0 - bulge)), in2);   // a wide, upside-down view
            glass = max(glass, in2);
            float2 nrm = v / max(rr, 1e-4);
            shade += in2 * (0.62 * smoothstep(0.50, 1.0, s) * saturate(0.45 + nrm.y * 0.9));
            float2 hl = nrm - float2(-0.36, 0.42);
            shine += in2 * (0.80 * smoothstep(0.22, 0.05, length(hl * float2(1.0, 1.5))) + 0.55 * smoothstep(0.45, 0.92, s) * saturate(-nrm.y - 0.15));
            shade += smoothstep(1.12, 1.0, s) * smoothstep(0.96, 1.02, s) * 0.25 * d.w;
        }
    }
    float3 c = alley(look, t, glass);
    c *= 1.0 + glass * 0.55;                                // water gathers the light behind it
    c = c * (1.0 - saturate(shade)) + float3(0.62, 0.70, 0.80) * shine * (0.55 + _Flash * 2.0);

    // grade: crushed, bruised shadows and a heavy vignette
    c = c / (1.0 + max(c - 0.75, float3(0.0, 0.0, 0.0)) * 0.8);
    float2 vg = p * float2(1.5 / max(_Aspect, 0.6), 1.0);
    c *= 1.0 - smoothstep(0.35, 1.05, length(vg)) * 0.55;
    c = lerp(c, c * c * (3.0 - 2.0 * c), 0.28);
    c += (hash1(uv * 913.0 + frac(t)) - 0.5) * 0.022;
    return max(c, float3(0.0, 0.0, 0.0)) * _Fade;
}
