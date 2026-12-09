using UnityEngine;

/// <summary>
/// Generates and caches crisp Getsuga-style White & Sky-Blue crescent slash arc VFX sprites:
/// - Thick sweeping forward crescent with jagged trailing wind wisps & speed needles
/// - White leading razor core + Sky-Blue (#55CDFF) body & aura
/// - Matching White/Sky-Blue impact cross-slashes, charge swirl aura, and max shockwave burst
/// </summary>
public static class WhiteCrescentVfxLibrary
{
    private const int TexSize = 160;
    private const float PixelsPerUnit = 80f;

    private static Sprite[] cachedWaveFrames;
    private static Sprite[] cachedImpactFrames;
    private static Sprite[] cachedChargeAuraFrames;
    private static Sprite[] cachedMaxBurstFrames;

    public static Sprite[] GetWaveFrames()
    {
        if (cachedWaveFrames != null)
            return cachedWaveFrames;

        const int frameCount = 6;
        cachedWaveFrames = new Sprite[frameCount];

        for (int f = 0; f < frameCount; f++)
        {
            float phase = f / (float)frameCount;
            float angle = phase * Mathf.PI * 2f;
            float flowX = Mathf.Cos(angle) * 0.45f;
            float flowY = Mathf.Sin(angle) * 0.25f;

            Texture2D tex = CreateTexture($"SkyWhiteCrescentWave_{f}");
            Color32[] pixels = new Color32[TexSize * TexSize];

            for (int py = 0; py < TexSize; py++)
            {
                float ny = (py / (TexSize - 1f)) * 2f - 1f;
                for (int px = 0; px < TexSize; px++)
                {
                    float nx = (px / (TexSize - 1f)) * 2f - 1f;

                    // Open parabolic Getsuga crescent arc (no left-side wrap/ring)
                    float u = (ny + 0.03f) / 0.86f;
                    float u2 = u * u;

                    // Front convex razor curve + trailing inner edge tapering to sharp horns at u = +-1
                    float xOuter = 0.78f - 1.18f * u2 + 0.14f * u;
                    float baseThick = 0.36f * Mathf.Max(0f, 1f - u2);

                    // Stretched horizontal FBM turbulence for organic wind-shear wisps (loops smoothly via circular offset)
                    float wispFbm = Fbm2D(nx * 1.85f + flowX, ny * 11.5f + 2.4f + flowY);
                    float fineFbm = Fbm2D(nx * 3.6f + flowX * 1.4f, ny * 22.0f + 8.7f - flowY);
                    float edgeWisp = (wispFbm - 0.5f) * 0.15f * SmoothStep(1.0f, 0.12f, Mathf.Abs(u));
                    float xInner = xOuter - baseThick + edgeWisp;

                    // Vertical clip so top/bottom horns end in crisp tapered points
                    float vClip = SmoothStep(1.05f, 0.84f, Mathf.Abs(u));

                    // Main crescent body mask: sharp front, softly feathered inner edge
                    float outerMask = SmoothStep(xOuter + 0.025f, xOuter - 0.022f, nx);
                    float innerMask = SmoothStep(xInner - 0.12f, xInner + 0.05f, nx);
                    float mainBody = outerMask * innerMask * vClip;

                    // Dazzling pure-white razor leading edge hugging xOuter
                    float frontDist = Mathf.Abs(nx - (xOuter - 0.04f));
                    float whiteBladeCore = Mathf.Exp(-frontDist * 22f) * outerMask * vClip * SmoothStep(xInner - 0.08f, xInner + 0.03f, nx);

                    // Natural wispy wind-shear trail closely behind xInner (leaves hollow center clean)
                    float behindInner = Mathf.Max(0f, xInner - nx);
                    float trailMask =
                        SmoothStep(xOuter + 0.01f, xOuter - 0.06f, nx) *
                        SmoothStep(-0.96f, -0.52f, nx) *
                        SmoothStep(1.03f, 0.25f, Mathf.Abs(u));

                    float spineMist = Mathf.Exp(-behindInner * 6.5f) * 0.48f;
                    float streakVal = wispFbm * 0.65f + fineFbm * 0.35f;
                    float filament = SmoothStep(0.42f, 0.76f, streakVal);
                    float airWisps = Mathf.Exp(-behindInner * 2.8f) * filament * 0.72f;

                    // Subtle tapered wind streaks trailing purely behind the blade spine
                    float s1 = Mathf.Exp(-Mathf.Abs(ny - 0.36f) * 44f) * SmoothStep(xOuter - 0.58f, xOuter - 0.20f, nx) * SmoothStep(xOuter - 0.02f, xOuter - 0.12f, nx);
                    float s2 = Mathf.Exp(-Mathf.Abs(ny + 0.32f) * 44f) * SmoothStep(xOuter - 0.62f, xOuter - 0.22f, nx) * SmoothStep(xOuter - 0.02f, xOuter - 0.12f, nx);
                    float speedWisps = Mathf.Max(s1, s2) * 0.45f;

                    float trailAlpha = Mathf.Max(spineMist + airWisps, speedWisps) * trailMask;

                    // Delicate leading aura strictly in front of xOuter (never leaking behind the arc)
                    float frontGlow = Mathf.Exp(-Mathf.Max(0f, nx - xOuter) * 19f) * SmoothStep(xOuter - 0.03f, xOuter + 0.015f, nx) * vClip * 0.38f;

                    float totalAlpha = Mathf.Clamp01(Mathf.Max(mainBody, Mathf.Max(trailAlpha, frontGlow)));
                    if (totalAlpha <= 0.004f)
                    {
                        pixels[py * TexSize + px] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    // Palette: Dazzling pure White (#FFFFFF) leading edge -> Ice-White -> Vivid Sky-Blue (#36BAFF)
                    float whiteFactor = Mathf.Clamp01(whiteBladeCore * 1.28f + mainBody * 0.20f);
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(54f + 28f * mainBody, 255f, whiteFactor));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(186f + 24f * mainBody, 255f, whiteFactor));
                    byte b = 255;
                    byte a = (byte)Mathf.RoundToInt(totalAlpha * 255f);
                    pixels[py * TexSize + px] = new Color32(r, g, b, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedWaveFrames[f] = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        return cachedWaveFrames;
    }

    public static Sprite[] GetImpactFrames()
    {
        if (cachedImpactFrames != null)
            return cachedImpactFrames;

        const int frameCount = 5;
        cachedImpactFrames = new Sprite[frameCount];
        for (int f = 0; f < frameCount; f++)
        {
            float t = f / (float)(frameCount - 1);
            Texture2D tex = CreateTexture($"SkyWhiteCrescentImpact_{f}");
            Color32[] pixels = new Color32[TexSize * TexSize];

            float fade = 1f - t * 0.85f;
            float slashWidth = Mathf.Lerp(0.13f, 0.03f, t);
            float reach = Mathf.Lerp(0.45f, 0.96f, t);

            for (int py = 0; py < TexSize; py++)
            {
                float ny = (py / (TexSize - 1f)) * 2f - 1f;
                for (int px = 0; px < TexSize; px++)
                {
                    float nx = (px / (TexSize - 1f)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    float diag1 = Mathf.Abs(nx * 0.56f - ny * 0.83f + 0.07f * (nx * nx));
                    float diag2 = Mathf.Abs(nx * 0.56f + ny * 0.83f + 0.07f * (nx * nx));
                    float horizSpike = Mathf.Abs(ny);
                    float dMin = Mathf.Min(Mathf.Min(diag1, diag2), horizSpike * 1.45f);

                    float radialClip = SmoothStep(reach + 0.06f, reach - 0.16f, dist);
                    float arc = SmoothStep(slashWidth + 0.045f, slashWidth * 0.25f, dMin) * radialClip;
                    float coreFlash = Mathf.Exp(-dist * Mathf.Lerp(3.2f, 8.2f, t)) * (1f - t * 0.55f);

                    float alpha = Mathf.Clamp01(Mathf.Max(arc, coreFlash) * fade);
                    float whiteFactor = Mathf.Clamp01(coreFlash * 1.2f + arc * 0.45f);
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(78f, 255f, whiteFactor));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(205f, 255f, whiteFactor));
                    pixels[py * TexSize + px] = new Color32(r, g, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedImpactFrames[f] = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        return cachedImpactFrames;
    }

    public static Sprite[] GetChargeAuraFrames()
    {
        if (cachedChargeAuraFrames != null)
            return cachedChargeAuraFrames;

        const int frameCount = 6;
        cachedChargeAuraFrames = new Sprite[frameCount];
        for (int f = 0; f < frameCount; f++)
        {
            float baseAngle = (f / (float)frameCount) * Mathf.PI * 2f;
            Texture2D tex = CreateTexture($"SkyWhiteChargeAura_{f}");
            Color32[] pixels = new Color32[TexSize * TexSize];

            for (int py = 0; py < TexSize; py++)
            {
                float ny = (py / (TexSize - 1f)) * 2f - 1f;
                for (int px = 0; px < TexSize; px++)
                {
                    float nx = (px / (TexSize - 1f)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // Jagged rotating white/sky-blue crescent energy wisps around the knight
                    float swirl1 = 0.5f + 0.5f * Mathf.Cos(ang - baseAngle);
                    float swirl2 = 0.5f + 0.5f * Mathf.Cos(ang - baseAngle + Mathf.PI);
                    float crescent = Mathf.Pow(Mathf.Max(swirl1, swirl2), 2.2f);
                    float jitter = 0.035f * Mathf.Sin(ang * 9f + baseAngle * 2f);
                    float ring = Mathf.Exp(-Mathf.Abs(r - (0.68f + jitter)) * 12f);

                    float innerGlow = Mathf.Exp(-r * 3.6f) * 0.4f;
                    float alpha = Mathf.Clamp01(ring * crescent * 0.95f + innerGlow);
                    float whiteFactor = Mathf.Clamp01(innerGlow * 1.4f + ring * crescent * 0.5f);
                    byte cr = (byte)Mathf.RoundToInt(Mathf.Lerp(82f, 255f, whiteFactor));
                    byte cg = (byte)Mathf.RoundToInt(Mathf.Lerp(208f, 255f, whiteFactor));
                    pixels[py * TexSize + px] = new Color32(cr, cg, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedChargeAuraFrames[f] = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        return cachedChargeAuraFrames;
    }

    public static Sprite[] GetMaxReadyBurstFrames()
    {
        if (cachedMaxBurstFrames != null)
            return cachedMaxBurstFrames;

        const int frameCount = 4;
        cachedMaxBurstFrames = new Sprite[frameCount];
        for (int f = 0; f < frameCount; f++)
        {
            float t = f / (float)(frameCount - 1);
            Texture2D tex = CreateTexture($"SkyWhiteMaxBurst_{f}");
            Color32[] pixels = new Color32[TexSize * TexSize];

            float ringRadius = Mathf.Lerp(0.24f, 0.90f, t);
            float fade = 1f - t * 0.85f;

            for (int py = 0; py < TexSize; py++)
            {
                float ny = (py / (TexSize - 1f)) * 2f - 1f;
                for (int px = 0; px < TexSize; px++)
                {
                    float nx = (px / (TexSize - 1f)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    float shockRing = Mathf.Exp(-Mathf.Abs(r - ringRadius) * 18f);
                    float crossFlare = Mathf.Exp(-Mathf.Min(Mathf.Abs(nx), Mathf.Abs(ny)) * 20f) * Mathf.Exp(-r * 2.2f);

                    float alpha = Mathf.Clamp01((shockRing + crossFlare * 0.78f) * fade);
                    float whiteFactor = Mathf.Clamp01(crossFlare * 0.9f + shockRing * 0.45f);
                    byte cr = (byte)Mathf.RoundToInt(Mathf.Lerp(80f, 255f, whiteFactor));
                    byte cg = (byte)Mathf.RoundToInt(Mathf.Lerp(210f, 255f, whiteFactor));
                    pixels[py * TexSize + px] = new Color32(cr, cg, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            cachedMaxBurstFrames[f] = Sprite.Create(tex, new Rect(0, 0, TexSize, TexSize), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        }

        return cachedMaxBurstFrames;
    }

    private static Texture2D CreateTexture(string texName)
    {
        Texture2D tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
        {
            name = texName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        return tex;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static float Hash2D(int ix, int iy)
    {
        float n = Mathf.Sin(ix * 127.1f + iy * 311.7f) * 43758.5453f;
        return n - Mathf.Floor(n);
    }

    private static float ValueNoise2D(float x, float y)
    {
        int ix = Mathf.FloorToInt(x);
        int iy = Mathf.FloorToInt(y);
        float fx = x - ix;
        float fy = y - iy;
        float ux = fx * fx * (3f - 2f * fx);
        float uy = fy * fy * (3f - 2f * fy);

        float a = Hash2D(ix, iy);
        float b = Hash2D(ix + 1, iy);
        float c = Hash2D(ix, iy + 1);
        float d = Hash2D(ix + 1, iy + 1);
        return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
    }

    private static float Fbm2D(float x, float y)
    {
        return 0.57f * ValueNoise2D(x, y)
             + 0.29f * ValueNoise2D(x * 2.07f, y * 2.03f)
             + 0.14f * ValueNoise2D(x * 4.21f, y * 4.17f);
    }
}
