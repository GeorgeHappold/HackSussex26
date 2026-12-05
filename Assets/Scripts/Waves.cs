using UnityEngine;

// Endless low-poly ocean made of random, slowly morphing lumps.
// - The water patch follows the player, so you always see ocean around you.
// - Flat horizon water reaches out to the skyline, so there is no visible edge.
// - Vertex jitter is tied to world position, so triangles don't "swim" as the patch moves.
// - GetHeight / GetNormal use the same formula as the mesh.
// Keep the Water object's Rotation at 0,0,0 and Scale at 1,1,1 (the script enforces this).
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SimpleWater : MonoBehaviour
{
    [System.Serializable]
    public struct LumpLayer
    {
        [Tooltip("Roughly how wide each lump is, in world units")]
        public float size;
        [Tooltip("How tall the lumps are, in world units")]
        public float height;
        [Tooltip("Direction and speed the lumps travel across the sea (world units per second)")]
        public Vector2 drift;
        [Tooltip("How quickly the lumps change shape as they travel. 0 = they keep their shape")]
        public float morph;
        [Tooltip("1 = even rolling lumps. 2-3 = mostly calm with occasional taller humps")]
        [Range(1f, 4f)] public float peakiness;
    }

    [Header("Follow camera (endless ocean)")]
    [Tooltip("The water recentres on this. Leave empty to use the player (SurfboardController), or the Main Camera if there isn't one.")]
    public Transform followTarget;

    [Header("Mesh (low-poly)")]
    [Tooltip("Width of the wavy water patch around the player. Flat water continues beyond it.")]
    public float size = 240f;
    [Tooltip("Triangles across. Higher = smaller triangles but slower.")]
    [Range(20, 200)] public int resolution = 100;
    [Tooltip("Random vertex offset so the triangles don't line up in rows")]
    [Range(0f, 0.45f)] public float vertexJitter = 0.38f;
    [Tooltip("0 = smooth shading, 1 = hard low-poly facets")]
    [Range(0f, 1f)] public float faceting = 0.55f;
    public int seed = 1234;

    [Header("Lumps (big and slow first, small detail last)")]
    public LumpLayer[] layers =
    {
        new LumpLayer { size = 28f, height = 0.45f, drift = new Vector2(3.5f, 1.5f), morph = 0.3f, peakiness = 1.8f },
        new LumpLayer { size = 12f, height = 0.15f, drift = new Vector2(2.6f, 2.2f), morph = 0.4f, peakiness = 1.3f },
        new LumpLayer { size = 5f,  height = 0.05f, drift = new Vector2(2.2f, 0.6f), morph = 0.5f, peakiness = 1f },
    };
    [Tooltip("Speeds up or slows down all lump movement at once")]
    public float flowSpeed = 1f;
    [Tooltip("Multiplies the height of all the regular lumps. 1 = gentle, 2-3 = rough, 4+ = stormy")]
    [Range(0.5f, 5f)] public float waveIntensity = 2.5f;

    [Header("Rough and calm patches")]
    [Tooltip("0 = lumps are the same size everywhere. Higher = some areas nearly calm, others much rougher")]
    [Range(0f, 0.95f)] public float variationAmount = 0.7f;
    [Tooltip("How big the rough/calm patches are, in world units")]
    public float variationSize = 110f;
    [Tooltip("How fast the patches drift across the sea (world units per second)")]
    public Vector2 variationDrift = new Vector2(2f, 1f);

    [Header("Rare big waves")]
    public bool bigWaves = true;
    [Tooltip("Random time between big waves, in seconds (min, max)")]
    public Vector2 bigWaveInterval = new Vector2(25f, 50f);
    public float bigWaveHeight = 5f;
    [Tooltip("Front-to-back thickness. Smaller = steeper crest = more air")]
    public float bigWaveWidth = 9f;
    [Tooltip("How long the crest is, side to side")]
    public float bigWaveLength = 70f;
    [Tooltip("How fast the big wave travels (world units per second)")]
    public float bigWaveSpeed = 9f;
    [Tooltip("General direction big waves travel in")]
    public Vector2 bigWaveDirection = new Vector2(1f, 0.4f);
    [Tooltip("Each big wave's direction varies randomly by up to this many degrees")]
    public float bigWaveDirectionSpread = 40f;
    [Tooltip("Press in Play mode to spawn one now (for testing). Set to None for the real game.")]
    public KeyCode debugSpawnKey = KeyCode.B;

    public bool BigWaveActive => bwActive;
    public System.Action BigWaveSpawned; // hook up a sound / warning UI here

    [Header("Horizon (no fog)")]
    [Tooltip("Adds flat water from the edge of the wave patch out past the camera's view distance, so there's no visible edge")]
    public bool horizonWater = true;
    [Tooltip("Waves flatten out over this outer fraction of the patch, so they blend into the flat horizon water")]
    [Range(0.05f, 0.6f)] public float edgeFade = 0.3f;

    [Header("Texture motion")]
    [Tooltip("How many world units the texture covers before it repeats")]
    public float textureTileSize = 20f;
    [Tooltip("Direction and speed the texture flows across the sea (world units per second)")]
    public Vector2 textureFlow = new Vector2(1.5f, 0.8f);
    [Tooltip("Gentle back-and-forth sway on top of the flow, in world units")]
    public float textureSway = 0.6f;
    [Tooltip("How much the texture bends and stretches over the moving lumps. 0 = flat")]
    public float textureDistortion = 2f;

    [Header("Colour by height (needs the Custom/LowPolyWater shader)")]
    public bool colourByHeight = true;
    [Tooltip("Colour in the dips between lumps")]
    public Color troughColor = new Color(0.07f, 0.27f, 0.55f);
    [Tooltip("Colour of flat water, also used for the horizon")]
    public Color calmColor = new Color(0.13f, 0.45f, 0.75f);
    [Tooltip("Colour on top of the lumps")]
    public Color crestColor = new Color(0.30f, 0.75f, 0.88f);
    [Tooltip("How much height it takes to go fully from calm to trough/crest colour")]
    public float colourRange = 0.45f;

    [Header("See-through waves (needs the Custom/LowPolyWater shader)")]
    [Tooltip("Opacity of the high wave tops. 0 = invisible, 1 = solid. The rest of the ocean is solid")]
    [Range(0f, 1f)] public float waveOpacity = 0.45f;
    [Tooltip("Waves start turning see-through above this height")]
    public float seeThroughFrom = 0.6f;
    [Tooltip("Waves are fully at Wave Opacity at and above this height")]
    public float seeThroughFull = 2f;

    [Header("Crest foam")]
    public Color foamColor = new Color(0.93f, 0.98f, 1f);
    [Tooltip("Foam starts above this height. Normal lumps stay below it, big waves go over it")]
    public float foamHeight = 0.8f;
    [Tooltip("How gradually the foam fades in above Foam Height")]
    public float foamSoftness = 0.6f;
    [Tooltip("Whitecaps on steep wave faces. Steepness where foam starts: 0.2 = lots, 0.5 = only the steepest")]
    [Range(0.05f, 0.8f)] public float foamSlope = 0.3f;
    [Tooltip("Breaks the slope foam and trails into patches. 0 = solid, 1 = very patchy")]
    [Range(0f, 1f)] public float foamBreakup = 0.55f;
    [Tooltip("Size of the foam patches, in world units")]
    public float foamPatchSize = 4f;
    [Tooltip("Foam left behind big waves as they roll past. 0 = none")]
    [Range(0f, 1f)] public float bigWaveFoamTrail = 0.8f;
    [Tooltip("Master foam control. 1 = normal, 2 = lots, 3 = very stormy")]
    [Range(0f, 3f)] public float foamAmount = 2f;
    [Tooltip("Scattered foam streaks across the whole sea, not just on waves. 0 = none")]
    [Range(0f, 1f)] public float surfaceFoam = 0.5f;

    Mesh mesh;
    Material mat;
    string texProp;
    int r;
    float cell;
    int originX = int.MinValue, originZ = int.MinValue; // patch centre, in grid cells

    // One entry per grid point
    Vector2[] gridLocal;
    float[] gridY;
    float[] gridFade;   // 1 in the middle, 0 at the patch edge
    Vector3[] gridN;
    Mesh skirt;
    Vector3[] skirtVerts;
    // One entry per mesh vertex (each triangle has its own 3 vertices for facets)
    int[] vertGrid;
    Vector3[] verts, normals;
    Vector2[] uvs, baseUvs;
    Color[] gridCol, colors, skirtColors;

    // Big wave state
    bool bwActive;
    float bwStart, bwTravel, nextBigWave;
    Vector2 bwOrigin, bwDir;

    void Awake()
    {
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        if (layers == null) layers = new LumpLayer[0];

        r = Mathf.Max(2, resolution & ~1); // must be even
        cell = size / r;

        if (followTarget == null)
        {
            var player = FindFirstObjectByType<SurfboardController>();
            if (player != null) followTarget = player.transform;
        }

        mat = GetComponent<Renderer>().material;
        if (mat.HasProperty("_BaseMap")) texProp = "_BaseMap";
        else if (mat.HasProperty("_MainTex")) texProp = "_MainTex";

        if (horizonWater) BuildSkirt();
        BuildMesh();

        ScheduleNextBigWave();
    }

    void Update()
    {
        Recenter();
        UpdateBigWave();

        float t = Time.time;
        Vector3 o = transform.position;
        int gp = r + 1;

        // Heights: evaluate each grid point once
        for (int g = 0; g < gridLocal.Length; g++)
            gridY[g] = Sample(o.x + gridLocal[g].x, o.z + gridLocal[g].y, t, 0f) * gridFade[g];

        // Smooth normals from neighbouring grid points
        for (int z = 0; z <= r; z++)
        for (int x = 0; x <= r; x++)
        {
            int xl = z * gp + Mathf.Max(x - 1, 0), xr = z * gp + Mathf.Min(x + 1, r);
            int zb = Mathf.Max(z - 1, 0) * gp + x, zf = Mathf.Min(z + 1, r) * gp + x;
            float dydx = (gridY[xr] - gridY[xl]) / (gridLocal[xr].x - gridLocal[xl].x);
            float dydz = (gridY[zf] - gridY[zb]) / (gridLocal[zf].y - gridLocal[zb].y);
            gridN[z * gp + x] = new Vector3(-dydx, 1f, -dydz).normalized;
        }

        for (int v = 0; v < verts.Length; v++)
        {
            int g = vertGrid[v];
            verts[v] = new Vector3(gridLocal[g].x, gridY[g], gridLocal[g].y);
        }

        // Blend smooth normals with flat facet normals
        for (int i = 0; i < verts.Length; i += 3)
        {
            Vector3 flat = Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]).normalized;
            for (int j = 0; j < 3; j++)
                normals[i + j] = Vector3.Lerp(gridN[vertGrid[i + j]], flat, faceting).normalized;
        }

        // Bend the texture over the lumps, so it ripples as they travel underneath it
        float distort = textureDistortion / Mathf.Max(textureTileSize, 0.01f);
        for (int v = 0; v < uvs.Length; v++)
        {
            Vector3 n = gridN[vertGrid[v]];
            uvs[v] = baseUvs[v] + new Vector2(n.x, n.z) * distort;
        }

        UpdateColours();

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.colors = colors;

        // Flow + sway (the flat horizon water shares this material, so it flows too)
        if (texProp != null)
        {
            Vector2 sway = new Vector2(Mathf.Sin(t * 0.7f), Mathf.Cos(t * 0.53f)) * textureSway;
            Vector2 offset = -(textureFlow * t + sway) / Mathf.Max(textureTileSize, 0.01f);
            mat.SetTextureOffset(texProp, Vector2.Scale(offset, mat.GetTextureScale(texProp)));
        }
    }

    // Dark troughs, light crests, foam on the highest peaks. Each triangle is
    // pulled towards one flat colour by 'faceting', to match the low-poly shading.
    void UpdateColours()
    {
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        Color Fix(Color c) => linear ? c.linear : c; // vertex colours aren't converted automatically

        Color calm = colourByHeight ? Fix(calmColor) : Color.white;

        if (colourByHeight)
        {
            Color trough = Fix(troughColor), crest = Fix(crestColor), foam = Fix(foamColor);
            float range = Mathf.Max(colourRange, 0.01f);
            float soft = Mathf.Max(foamSoftness, 0.01f);
            float t = Time.time;
            Vector3 o = transform.position;
            float patchInv = 1f / Mathf.Max(foamPatchSize, 0.1f);
            Vector2 foamShift = textureFlow * t;

            for (int g = 0; g < gridY.Length; g++)
            {
                float y = gridY[g];
                float h = Mathf.Clamp(y / range, -1f, 1f);
                Color c = h < 0f ? Color.Lerp(calm, trough, -h) : Color.Lerp(calm, crest, h);

                // More foam = lower thresholds and stronger foam
                float boost = Mathf.Max(foamAmount, 0.01f);
                float easier = 1f / Mathf.Sqrt(boost);

                // 1. Foam on the highest peaks
                float f = Mathf.SmoothStep(0f, 1f, (y - foamHeight * easier) / soft);

                // 2. Whitecaps on steep faces (upper half of the wave only)
                float steep = Mathf.Sqrt(Mathf.Max(0f, 1f - gridN[g].y * gridN[g].y)); // sine of the slope angle
                float slopeFoam = Mathf.SmoothStep(0f, 1f, (steep - foamSlope * easier) / 0.12f)
                                * Mathf.SmoothStep(0f, 1f, y / (range * 0.5f));

                // 3. Trail of foam behind big waves
                float wx = o.x + gridLocal[g].x, wz = o.z + gridLocal[g].y;
                float trail = BigWaveFoam(wx, wz, t) * bigWaveFoamTrail;

                // Break slope foam and trails into drifting patches
                float pn = Mathf.PerlinNoise((wx - foamShift.x) * patchInv + 900f, (wz - foamShift.y) * patchInv + 900f);
                float patches = Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, (pn - 0.35f) / 0.25f), foamBreakup);

                // 4. Scattered foam streaks everywhere
                float sn = Mathf.PerlinNoise((wx - foamShift.x * 1.3f) * patchInv * 0.45f + 300f,
                                             (wz - foamShift.y * 1.3f) * patchInv * 0.9f + 300f);
                float streaks = Mathf.SmoothStep(0f, 1f, (sn - 0.62f) / 0.12f) * surfaceFoam * 0.7f;

                f = Mathf.Max(f, Mathf.Max(slopeFoam, trail) * patches, streaks);
                f = Mathf.Clamp01(f * boost) * gridFade[g];
                Color col = Color.Lerp(c, foam, f);

                // Solid ocean, see-through wave tops (foam always stays solid)
                float see = Mathf.SmoothStep(0f, 1f, (y - seeThroughFrom) / Mathf.Max(seeThroughFull - seeThroughFrom, 0.01f));
                col.a = Mathf.Lerp(Mathf.Lerp(1f, waveOpacity, see), 1f, f);
                gridCol[g] = col;
            }

            for (int i = 0; i < colors.Length; i += 3)
            {
                Color avg = (gridCol[vertGrid[i]] + gridCol[vertGrid[i + 1]] + gridCol[vertGrid[i + 2]]) / 3f;
                for (int j = 0; j < 3; j++)
                    colors[i + j] = Color.Lerp(gridCol[vertGrid[i + j]], avg, faceting);
            }
        }
        else
        {
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        }

        // Horizon water is always calm, so it matches the faded edge of the patch
        if (skirt != null)
        {
            for (int i = 0; i < skirtColors.Length; i++) skirtColors[i] = calm;
            skirt.colors = skirtColors;
        }
    }

    // ---------- Public queries ----------

    // World-space Y of the water surface. minSize ignores lump layers smaller
    // than this (the board uses it so small detail doesn't bounce it around).
    public float GetHeight(Vector3 worldPos, float minSize = 0f)
    {
        return transform.position.y + Sample(worldPos.x, worldPos.z, Time.time, minSize);
    }

    // Which way the surface is facing, averaged over 'step' (e.g. the board length)
    public Vector3 GetNormal(Vector3 worldPos, float step = 0.5f, float minSize = 0f)
    {
        float hL = GetHeight(worldPos - Vector3.right * step, minSize);
        float hR = GetHeight(worldPos + Vector3.right * step, minSize);
        float hB = GetHeight(worldPos - Vector3.forward * step, minSize);
        float hF = GetHeight(worldPos + Vector3.forward * step, minSize);
        return new Vector3(hL - hR, 2f * step, hB - hF).normalized;
    }

    // ---------- Internals ----------

    // The one height formula. Each layer travels across the sea in its drift
    // direction. It blends two noise patterns at odd angles (so there are no
    // rows), and one of them slowly shifts so the lumps change shape as they go.
    float Sample(float x, float z, float t, float minSize)
    {
        float y = 0f;
        float off = (seed % 1000) * 0.731f;

        for (int i = 0; i < layers.Length; i++)
        {
            LumpLayer L = layers[i];
            if (L.size < minSize) continue;

            float inv = 1f / Mathf.Max(L.size, 0.01f);
            float ft = t * flowSpeed;

            // Both patterns move together in the drift direction, so the lumps visibly travel
            float px = x - L.drift.x * ft;
            float pz = z - L.drift.y * ft;
            float m = L.morph * ft; // slow shape change, in noise units

            float ax = (px * 0.80f + pz * 0.60f) * inv + 100f + i * 37.1f + off;
            float az = (-px * 0.60f + pz * 0.80f) * inv + 100f + off;
            float bx = (px * 0.28f - pz * 0.96f) * inv + 300f + i * 53.3f + off + m;
            float bz = (px * 0.96f + pz * 0.28f) * inv + 300f + off - m * 0.6f;

            float avg = (Mathf.PerlinNoise(ax, az) + Mathf.PerlinNoise(bx, bz)) * 0.5f;
            float n = Mathf.Clamp01(0.5f + (avg - 0.5f) * 1.8f); // restore contrast lost by averaging
            float shaped = L.peakiness == 1f ? n : Mathf.Pow(n, L.peakiness);

            y += L.height * (2f * shaped - 1f);
        }

        y *= waveIntensity;

        // Large, slowly drifting patches where the lumps are bigger or smaller
        if (variationAmount > 0f)
        {
            float ft = t * flowSpeed;
            float inv = 1f / Mathf.Max(variationSize, 1f);
            float vx = (x - variationDrift.x * ft) * inv;
            float vz = (z - variationDrift.y * ft) * inv;
            float vn = Mathf.PerlinNoise(vx * 0.8f + vz * 0.6f + 500f + off, -vx * 0.6f + vz * 0.8f + 700f + off);
            vn = Mathf.Clamp01(0.5f + (vn - 0.5f) * 2f);
            y *= Mathf.Lerp(1f - variationAmount, 1f + variationAmount, vn);
        }

        return y + BigWaveHeight(x, z, t);
    }

    // ---------- Presets ----------

    // Right-click the component's header -> "Apply Stormy Preset".
    // Do it outside Play mode so the values are saved.
    [ContextMenu("Apply Stormy Preset")]
    void ApplyStormyPreset()
    {
#if UNITY_EDITOR
        UnityEditor.Undo.RecordObject(this, "Apply Stormy Preset");
#endif
        layers = new[]
        {
            new LumpLayer { size = 30f, height = 0.6f,  drift = new Vector2(5f, 2f),   morph = 0.5f, peakiness = 2.2f },
            new LumpLayer { size = 14f, height = 0.25f, drift = new Vector2(4f, 3f),   morph = 0.6f, peakiness = 1.6f },
            new LumpLayer { size = 6f,  height = 0.08f, drift = new Vector2(3f, 1f),   morph = 0.8f, peakiness = 1.2f },
        };
        flowSpeed = 1.4f;
        waveIntensity = 2.5f;
        variationAmount = 0.8f;
        variationSize = 90f;
        bigWaveHeight = 7f;
        bigWaveWidth = 11f;
        bigWaveLength = 80f;
        bigWaveSpeed = 11f;
        colourRange = 1.2f;
        foamHeight = 1.4f;
        foamSoftness = 0.8f;
        faceting = 0.8f;
        textureFlow = new Vector2(3f, 1.5f);
    }

    // ---------- Rare big waves ----------

    void ScheduleNextBigWave()
    {
        nextBigWave = Time.time + Random.Range(bigWaveInterval.x, bigWaveInterval.y);
    }

    [ContextMenu("Spawn big wave now")]
    public void SpawnBigWave()
    {
        Transform target = followTarget;
        if (target == null && Camera.main != null) target = Camera.main.transform;
        Vector3 p = target != null ? target.position : transform.position;

        Vector2 baseDir = bigWaveDirection.sqrMagnitude > 0.0001f ? bigWaveDirection.normalized : Vector2.right;
        float angle = Random.Range(-bigWaveDirectionSpread, bigWaveDirectionSpread) * Mathf.Deg2Rad;
        float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
        bwDir = new Vector2(baseDir.x * cs - baseDir.y * sn, baseDir.x * sn + baseDir.y * cs);

        // Start far behind the player (where waves are flattened), aimed to roll right through them
        float startDist = size * 0.45f;
        bwOrigin = new Vector2(p.x, p.z) - bwDir * startDist;
        bwTravel = startDist * 2f;
        bwStart = Time.time;
        bwActive = true;
        BigWaveSpawned?.Invoke();
    }

    void UpdateBigWave()
    {
        if (debugSpawnKey != KeyCode.None && Input.GetKeyDown(debugSpawnKey)) SpawnBigWave();

        if (bwActive)
        {
            if ((Time.time - bwStart) * bigWaveSpeed >= bwTravel)
            {
                bwActive = false;
                ScheduleNextBigWave();
            }
        }
        else if (bigWaves && Time.time >= nextBigWave)
        {
            SpawnBigWave();
        }
    }

    float BigWaveHeight(float x, float z, float t)
    {
        if (!bwActive) return 0f;

        float traveled = Mathf.Max(0f, (t - bwStart) * bigWaveSpeed);
        float px = x - bwOrigin.x, pz = z - bwOrigin.y;
        float along = px * bwDir.x + pz * bwDir.y - traveled;  // distance from the crest
        float side = -px * bwDir.y + pz * bwDir.x;              // distance along the crest

        // Grow in and fade out so it never pops
        float life = traveled / bwTravel;
        float envelope = Mathf.SmoothStep(0f, 1f, life / 0.15f) * Mathf.SmoothStep(0f, 1f, (1f - life) / 0.15f);

        float w = Mathf.Max(bigWaveWidth, 0.1f), l = Mathf.Max(bigWaveLength, 0.1f);
        float profile = Mathf.Exp(-(along * along) / (w * w));
        float ends = Mathf.Exp(-(side * side) / (l * l));
        return bigWaveHeight * profile * ends * envelope;
    }

    // Foam for the big wave: on its crest, plus a long fading trail behind it
    float BigWaveFoam(float x, float z, float t)
    {
        if (!bwActive) return 0f;

        float traveled = Mathf.Max(0f, (t - bwStart) * bigWaveSpeed);
        float px = x - bwOrigin.x, pz = z - bwOrigin.y;
        float along = px * bwDir.x + pz * bwDir.y - traveled;
        float side = -px * bwDir.y + pz * bwDir.x;

        float life = traveled / bwTravel;
        float envelope = Mathf.SmoothStep(0f, 1f, life / 0.15f) * Mathf.SmoothStep(0f, 1f, (1f - life) / 0.15f);

        float w = Mathf.Max(bigWaveWidth, 0.1f), l = Mathf.Max(bigWaveLength, 0.1f);
        float amount = along < 0f
            ? Mathf.Exp(along / (w * 3f))                  // trail behind, fading out
            : Mathf.Exp(-(along * along) / (w * w * 0.3f)); // sharp edge at the front
        float ends = Mathf.Exp(-(side * side) / (l * l));
        return amount * ends * envelope;
    }

    void BuildMesh()
    {
        int gp = r + 1;
        gridLocal = new Vector2[gp * gp];
        gridY = new float[gp * gp];
        gridFade = new float[gp * gp];
        gridN = new Vector3[gp * gp];

        int vc = r * r * 6;
        vertGrid = new int[vc];
        verts = new Vector3[vc];
        normals = new Vector3[vc];
        uvs = new Vector2[vc];
        baseUvs = new Vector2[vc];
        colors = new Color[vc];
        gridCol = new Color[gp * gp];
        var tris = new int[vc];

        int v = 0;
        for (int z = 0; z < r; z++)
        for (int x = 0; x < r; x++)
        {
            int a = z * gp + x;   // bottom-left
            int b = a + 1;        // bottom-right
            int c = a + gp;       // top-left
            int d = c + 1;        // top-right

            // Alternate the diagonal so it doesn't look like a grid
            bool even = ((x + z) & 1) == 0;
            int[] quad = even ? new[] { a, c, d, a, d, b } : new[] { a, c, b, b, c, d };

            for (int i = 0; i < 6; i++)
            {
                vertGrid[v] = quad[i];
                tris[v] = v;
                v++;
            }
        }

        mesh = new Mesh { name = "LowPolyOcean" };
        if (vc > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.MarkDynamic();
        mesh.vertices = verts;
        mesh.triangles = tris;

        float maxH = 0f;
        foreach (var L in layers) maxH += Mathf.Abs(L.height);
        maxH *= (1f + variationAmount) * 5f; // room for Wave Intensity to be raised in Play mode
        maxH += Mathf.Abs(bigWaveHeight);
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(size + cell * 4f, maxH * 2f + 1f, size + cell * 4f));

        GetComponent<MeshFilter>().mesh = mesh;
        Recenter();
    }

    // Move the patch under the camera, in steps of 2 cells so the triangle
    // pattern lines up exactly and nothing pops.
    void Recenter()
    {
        Transform target = followTarget;
        if (target == null && Camera.main != null) target = Camera.main.transform;
        Vector3 p = target != null ? target.position : transform.position;

        int ox = Mathf.FloorToInt(p.x / (cell * 2f)) * 2;
        int oz = Mathf.FloorToInt(p.z / (cell * 2f)) * 2;
        if (ox == originX && oz == originZ) return;
        originX = ox; originZ = oz;

        transform.position = new Vector3(ox * cell, transform.position.y, oz * cell);

        int gp = r + 1, half = r / 2;
        float halfSize = half * cell;
        for (int z = 0; z <= r; z++)
        for (int x = 0; x <= r; x++)
        {
            int wx = ox + x - half, wz = oz + z - half; // world grid index
            bool edge = x == 0 || x == r || z == 0 || z == r; // keep the border straight so it meets the horizon water
            float jx = edge ? 0f : (Hash(wx, wz, seed) * 2f - 1f) * vertexJitter * cell;
            float jz = edge ? 0f : (Hash(wx, wz, seed + 7919) * 2f - 1f) * vertexJitter * cell;
            Vector2 lp = new Vector2((x - half) * cell + jx, (z - half) * cell + jz);
            gridLocal[z * gp + x] = lp;

            // Flatten the waves towards the edge
            float d = Mathf.Max(Mathf.Abs(lp.x), Mathf.Abs(lp.y)) / halfSize;
            gridFade[z * gp + x] = horizonWater ? 1f - Mathf.SmoothStep(0f, 1f, (d - (1f - edgeFade)) / edgeFade) : 1f;
        }

        // World-space UVs so textures don't jump when the patch moves
        Vector2 o = new Vector2(transform.position.x, transform.position.z);
        float tile = Mathf.Max(textureTileSize, 0.01f);
        for (int v = 0; v < baseUvs.Length; v++)
            baseUvs[v] = (o + gridLocal[vertGrid[v]]) / tile;

        if (skirt != null)
        {
            var suv = new Vector2[skirtVerts.Length];
            for (int i = 0; i < skirtVerts.Length; i++)
                suv[i] = (o + new Vector2(skirtVerts[i].x, skirtVerts[i].z)) / tile;
            skirt.uv = suv;
        }
    }

    // A flat ring of water from the edge of the wave patch out past the camera's
    // view distance. It moves with the patch, so you never see an edge.
    void BuildSkirt()
    {
        float far = Camera.main != null ? Camera.main.farClipPlane : 1000f;
        float inner = (r / 2) * cell;
        float outer = inner + far * 1.2f;

        skirtVerts = new[]
        {
            new Vector3(-outer, 0f, -outer), new Vector3(outer, 0f, -outer),
            new Vector3(outer, 0f, outer),   new Vector3(-outer, 0f, outer),
            new Vector3(-inner, 0f, -inner), new Vector3(inner, 0f, -inner),
            new Vector3(inner, 0f, inner),   new Vector3(-inner, 0f, inner),
        };
        int[] tris =
        {
            0, 4, 5,  0, 5, 1,   // bottom
            1, 5, 6,  1, 6, 2,   // right
            2, 6, 7,  2, 7, 3,   // top
            3, 7, 4,  3, 4, 0,   // left
        };

        skirt = new Mesh { name = "HorizonWater" };
        skirt.vertices = skirtVerts;
        skirt.triangles = tris;
        skirt.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        skirt.RecalculateBounds();
        skirtColors = new Color[skirtVerts.Length];

        var go = new GameObject("HorizonWater");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().mesh = skirt;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat; // same material, so it matches and scrolls too
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static float Hash(int x, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)z * 668265263u + (uint)salt * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }
}