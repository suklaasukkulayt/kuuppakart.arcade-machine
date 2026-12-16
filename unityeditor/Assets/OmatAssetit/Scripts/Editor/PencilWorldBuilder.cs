using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PencilWorldBuilder : EditorWindow
{
    public float pencilLength = 2f;
    public float pencilWidth = 0.14f;
    public float coverage = 2f;
    public float alignJitter = 35f;
    public float colorJitter = 0.06f;
    public int paletteLevels = 6;
    public float terrainSizeMultiplier = 3f;
    public bool skipCoveredTerrain = true;
    public float chunkSize = 25f;
    public int maxPerChunk = 2500;
    public float lod0MinHeight = 0.2f;
    public float cullHeight = 0.03f;
    public int maxPencils = 60000;
    public int seed = 1;
    public string layerName = "";

    private const string RootName = "Pencils";
    private const string OutputFolder = "Assets/PencilWorld";
    private const int PaletteWidth = 16;
    private const long MaxAssetBytes = 40L * 1024 * 1024;

    private struct Pencil { public Vector3 pos; public Quaternion rot; public float scale; public int color; }

    private class Template { public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>(); public List<byte> kind = new List<byte>(); public List<int> t = new List<int>(); }

    private class ColorSampler { public Color32[] pixels; public int w; public int h; }

    private class MatInfo { public Color tint = Color.gray; public ColorSampler sampler; public Vector2 scale = Vector2.one; public Vector2 offset = Vector2.zero; }

    private readonly Dictionary<Texture, ColorSampler> samplers = new Dictionary<Texture, ColorSampler>();
    private readonly Dictionary<Material, MatInfo> matInfos = new Dictionary<Material, MatInfo>();
    private readonly MatInfo fallbackInfo = new MatInfo();
    private System.Random rng;
    private int paletteHeight;
    private string status = "";
    private Vector2 scroll;

    [MenuItem("Tools/Pencil map")]
    private static void Open()
    {
        GetWindow<PencilWorldBuilder>("Pencil map");
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("Choose houses/road/Terrain from hierarchy. Pencils don't have colliders.", MessageType.Info);
        pencilLength = EditorGUILayout.FloatField("Pencil length (m)", pencilLength);
        pencilWidth = EditorGUILayout.FloatField("Pencil width (m)", pencilWidth);
        coverage = EditorGUILayout.FloatField("Coverage (1 = one layer, 2 = dense)", coverage);
        alignJitter = EditorGUILayout.FloatField("Align Jitter (degrees)", alignJitter);
        colorJitter = EditorGUILayout.FloatField("Color jitter", colorJitter);
        paletteLevels = EditorGUILayout.IntSlider("Palette levels / channel", paletteLevels, 3, 8);
        terrainSizeMultiplier = EditorGUILayout.FloatField("Terrain: pencil size multiplier", terrainSizeMultiplier);
        skipCoveredTerrain = EditorGUILayout.Toggle("Terrain: skip covered", skipCoveredTerrain);
        chunkSize = EditorGUILayout.FloatField("Chunk size (m)", chunkSize);
        maxPerChunk = EditorGUILayout.IntField("Max pencils / chunk", maxPerChunk);
        lod0MinHeight = EditorGUILayout.Slider("LOD0 min. screenheight", lod0MinHeight, 0.02f, 1f);
        cullHeight = EditorGUILayout.Slider("Culling under screen height", cullHeight, 0.001f, 0.2f);
        maxPencils = EditorGUILayout.IntField("Max pencils", maxPencils);
        seed = EditorGUILayout.IntField("Seed", seed);
        layerName = EditorGUILayout.TextField("Layer ", layerName);
        EditorGUILayout.Space();
        if (GUILayout.Button("Estimate")) status = Estimate();
        if (GUILayout.Button("Build")) Build();
        if (GUILayout.Button("Remove from selected")) Remove();
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private void Sanitize()
    {
        pencilLength = Mathf.Max(0.05f, pencilLength);
        pencilWidth = Mathf.Clamp(pencilWidth, 0.005f, pencilLength);
        coverage = Mathf.Max(0.1f, coverage);
        terrainSizeMultiplier = Mathf.Max(0.1f, terrainSizeMultiplier);
        chunkSize = Mathf.Max(2f, chunkSize);
        maxPerChunk = Mathf.Clamp(maxPerChunk, 100, 5000);
        cullHeight = Mathf.Min(cullHeight, lod0MinHeight * 0.9f);
    }

    private string Estimate()
    {
        Sanitize();
        Transform[] roots = Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable);
        if (roots.Length == 0) return "Choose an object first.";
        float total = 0f;
        foreach (Transform root in roots) total += EstimateRoot(root);
        int count = Mathf.RoundToInt(total);
        return "Around: ~" + count + " pencils, ~" + (count * 34) + " triangles (LOD0 fully, only part on screen).\n" + (count > maxPencils ? "OVER the limit " + maxPencils + ": make the pencils or the limit bigger." : "Limit OK.");
    }

    private float EstimateRoot(Transform root)
    {
        float estimate = 0f;
        foreach (MeshFilter mf in GetMeshFilters(root)) estimate += AddMesh(mf, null);
        foreach (Terrain terrain in root.GetComponentsInChildren<Terrain>(false)) estimate += AddTerrain(terrain, null);
        return estimate;
    }

    private void Remove()
    {
        foreach (Transform root in Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable)) RemoveExisting(root);
        status = "Pencils removed from selected (Assets left in the folder " + OutputFolder + ").";
    }

    private static void RemoveExisting(Transform root)
    {
        Transform old = root.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
    }

    private void Build()
    {
        Transform[] roots = Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable);
        if (roots.Length == 0)
        {
            status = "Choose an object first.";
            return;
        }
        Sanitize();
        samplers.Clear();
        matInfos.Clear();
        rng = new System.Random(seed);
        try
        {
            foreach (Transform root in roots) BuildRoot(root);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            AssetDatabase.SaveAssets();
        }
    }

    private void BuildRoot(Transform root)
    {
        RemoveExisting(root);
        List<MeshFilter> meshes = GetMeshFilters(root);
        Terrain[] terrains = root.GetComponentsInChildren<Terrain>(false);
        float estimate = EstimateRoot(root);
        if (estimate > maxPencils)
        {
            status = root.name + ": around ~" + Mathf.RoundToInt(estimate) + " pencils over the limit " + maxPencils + ". Make the pens or the limit bigger.";
            return;
        }

        Physics.SyncTransforms();
        List<Pencil> pencils = new List<Pencil>(Mathf.RoundToInt(estimate) + 16);
        BuildPaletteInfo();
        for (int i = 0; i < meshes.Count; i++)
        {
            EditorUtility.DisplayProgressBar("Pencil map", "Placing pens: " + meshes[i].name, i / (float)Mathf.Max(1, meshes.Count));
            AddMesh(meshes[i], pencils);
        }
        foreach (Terrain terrain in terrains)
        {
            EditorUtility.DisplayProgressBar("Pencil map", "Terrain: " + terrain.name, 0.5f);
            AddTerrain(terrain, pencils);
        }
        if (pencils.Count == 0)
        {
            status = root.name + ": no pencils. Make sure the meshes have Read/Write turned on (import settings)?";
            return;
        }

        EnsureFolder();
        string baseName = SafeName(SceneManager.GetActiveScene().name + "_" + root.name);
        string meshPrefix = OutputFolder + "/" + baseName + "_meshes";
        string palettePath = OutputFolder + "/" + baseName + "_palette.asset";
        string materialPath = OutputFolder + "/" + baseName + ".mat";
        foreach (string guid in AssetDatabase.FindAssets(baseName + "_meshes", new string[] { OutputFolder }))
        {
            string oldPath = AssetDatabase.GUIDToAssetPath(guid);
            if (oldPath.StartsWith(meshPrefix)) AssetDatabase.DeleteAsset(oldPath);
        }
        AssetDatabase.DeleteAsset(palettePath);
        AssetDatabase.DeleteAsset(materialPath);
        Texture2D palette = BuildPalette();
        AssetDatabase.CreateAsset(palette, palettePath);
        Material material = BuildMaterial(palette);
        AssetDatabase.CreateAsset(material, materialPath);
        float ratio = pencilWidth / pencilLength * 0.5f;
        Template full = BuildTemplate(ratio, false);
        Template lite = BuildTemplate(ratio, true);
        Matrix4x4 worldToLocal = root.worldToLocalMatrix;
        int layer = string.IsNullOrEmpty(layerName) ? -1 : LayerMask.NameToLayer(layerName);

        Dictionary<Vector3Int, List<Pencil>> groups = new Dictionary<Vector3Int, List<Pencil>>();
        foreach (Pencil p in pencils)
        {
            Vector3 lp = worldToLocal.MultiplyPoint3x4(p.pos);
            Vector3Int key = new Vector3Int(Mathf.FloorToInt(lp.x / chunkSize), Mathf.FloorToInt(lp.y / chunkSize), Mathf.FloorToInt(lp.z / chunkSize));
            if (!groups.TryGetValue(key, out List<Pencil> list))
            {
                list = new List<Pencil>();
                groups[key] = list;
            }
            list.Add(p);
        }

        GameObject pencilRoot = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(pencilRoot, "Pencil map");
        pencilRoot.transform.SetParent(root, false);
        if (layer >= 0) pencilRoot.layer = layer;

        string currentMeshPath = null;
        long currentBytes = 0;
        int meshFileIndex = 0;
        int chunkCount = 0;
        foreach (KeyValuePair<Vector3Int, List<Pencil>> pair in groups)
        {
            List<Pencil> list = pair.Value;
            for (int start = 0, part = 0; start < list.Count; start += maxPerChunk, part++)
            {
                int count = Mathf.Min(maxPerChunk, list.Count - start);
                string chunkName = "chunk_" + pair.Key.x + "_" + pair.Key.y + "_" + pair.Key.z + (part > 0 ? "_" + part : "");
                Mesh mesh0 = BuildChunkMesh(list, start, count, full, worldToLocal, chunkName + "_LOD0");
                Mesh mesh1 = BuildChunkMesh(list, start, count, lite, worldToLocal, chunkName + "_LOD1");
                foreach (Mesh m in new Mesh[] { mesh0, mesh1 })
                {
                    long size = EstimateAssetBytes(m);
                    if (currentMeshPath == null || currentBytes + size > MaxAssetBytes)
                    {
                        currentMeshPath = meshPrefix + "_" + meshFileIndex++ + ".asset";
                        AssetDatabase.CreateAsset(m, currentMeshPath);
                        currentBytes = 0;
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(m, currentMeshPath);
                    }
                    currentBytes += size;
                }

                GameObject chunk = new GameObject(chunkName);
                chunk.transform.SetParent(pencilRoot.transform, false);
                if (layer >= 0) chunk.layer = layer;
                Renderer r0 = CreateRenderer(chunk.transform, "LOD0", mesh0, material, layer);
                Renderer r1 = CreateRenderer(chunk.transform, "LOD1", mesh1, material, layer);
                LODGroup lodGroup = chunk.AddComponent<LODGroup>();
                lodGroup.fadeMode = LODFadeMode.None;
                lodGroup.SetLODs(new LOD[] { new LOD(lod0MinHeight, new Renderer[] { r0 }), new LOD(cullHeight, new Renderer[] { r1 }) });
                lodGroup.RecalculateBounds();
                chunkCount++;
            }
        }

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        status = root.name + ": " + pencils.Count + " pencils, " + chunkCount + " chunks, " + meshFileIndex + " mesh files, ~" + (pencils.Count * 34) + " triangles (LOD0). Assets: " + OutputFolder;
    }

    private static List<MeshFilter> GetMeshFilters(Transform root)
    {
        List<MeshFilter> result = new List<MeshFilter>();
        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null) continue;
            MeshRenderer mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;
            if (IsUnderPencils(mf.transform, root)) continue;
            result.Add(mf);
        }
        return result;
    }

    private static bool IsUnderPencils(Transform t, Transform root)
    {
        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            if (p.name == RootName) return true;
        }
        return false;
    }

    private float Rand()
    {
        return (float)rng.NextDouble();
    }

    private float Rand(float min, float max)
    {
        return min + (max - min) * Rand();
    }

    private float AddMesh(MeshFilter mf, List<Pencil> output)
    {
        Mesh mesh = mf.sharedMesh;
        if (!mesh.isReadable)
        {
            if (output != null) Debug.LogWarning("Pencil map: mesh '" + mesh.name + "' isn't in read write mode, skipping.", mf);
            return 0f;
        }
        Renderer renderer = mf.GetComponent<Renderer>();
        Material[] mats = renderer != null ? renderer.sharedMaterials : new Material[0];
        Matrix4x4 l2w = mf.transform.localToWorldMatrix;
        Vector3[] vs = mesh.vertices;
        Vector3[] ns = mesh.normals;
        Vector2[] uvs = mesh.uv;
        bool hasNormals = ns.Length == vs.Length;
        bool hasUv = uvs.Length == vs.Length;
        float density = coverage / (pencilLength * pencilWidth);
        float expected = 0f;

        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            MatInfo info = output != null ? GetMatInfo(mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null) : null;
            int[] tris = mesh.GetTriangles(s);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int i0 = tris[i];
                int i1 = tris[i + 1];
                int i2 = tris[i + 2];
                Vector3 a = l2w.MultiplyPoint3x4(vs[i0]);
                Vector3 b = l2w.MultiplyPoint3x4(vs[i1]);
                Vector3 c = l2w.MultiplyPoint3x4(vs[i2]);
                Vector3 cross = Vector3.Cross(b - a, c - a);
                float area = cross.magnitude * 0.5f;
                if (area < 1e-6f) continue;
                float exact = area * density;
                expected += exact;
                if (output == null) continue;

                int count = Mathf.FloorToInt(exact);
                if (Rand() < exact - count) count++;
                Vector3 faceNormal = cross / (area * 2f);
                Vector3 longest = LongestEdge(a, b, c);
                for (int k = 0; k < count; k++)
                {
                    float r1 = Mathf.Sqrt(Rand());
                    float r2 = Rand();
                    float wa = 1f - r1;
                    float wb = r1 * (1f - r2);
                    float wc = r1 * r2;
                    Vector3 p = a * wa + b * wb + c * wc;
                    Vector3 n = faceNormal;
                    if (hasNormals)
                    {
                        Vector3 sn = l2w.MultiplyVector(ns[i0]) * wa + l2w.MultiplyVector(ns[i1]) * wb + l2w.MultiplyVector(ns[i2]) * wc;
                        if (sn.sqrMagnitude > 1e-6f) n = sn.normalized;
                    }
                    Vector2 uv = hasUv ? uvs[i0] * wa + uvs[i1] * wb + uvs[i2] * wc : Vector2.zero;
                    output.Add(MakePencil(p, n, longest, SampleMat(info, uv), 1f));
                }
            }
        }
        return expected;
    }

    private float AddTerrain(Terrain terrain, List<Pencil> output)
    {
        TerrainData td = terrain.terrainData;
        if (td == null) return 0f;
        Vector3 size = td.size;
        Vector3 origin = terrain.transform.position;
        float len = pencilLength * terrainSizeMultiplier;
        float wid = pencilWidth * terrainSizeMultiplier;
        float expected = size.x * size.z * coverage / (len * wid);
        if (output == null) return expected;

        TerrainLayer[] layers = td.terrainLayers;
        Color[] layerColors = new Color[layers.Length];
        for (int i = 0; i < layers.Length; i++)
        {
            Texture tex = layers[i] != null ? layers[i].diffuseTexture : null;
            layerColors[i] = tex is Texture2D ? AverageColor(GetSampler(tex)) : Color.gray;
        }
        int aw = td.alphamapWidth;
        int ah = td.alphamapHeight;
        float[,,] maps = layers.Length > 0 ? td.GetAlphamaps(0, 0, aw, ah) : null;

        int count = Mathf.RoundToInt(expected);
        for (int i = 0; i < count; i++)
        {
            float u = Rand();
            float v = Rand();
            float x = origin.x + u * size.x;
            float z = origin.z + v * size.z;
            float y = origin.y + td.GetInterpolatedHeight(u, v);
            if (skipCoveredTerrain && Physics.Raycast(new Vector3(x, y + 500f, z), Vector3.down, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Ignore) && !(hit.collider is TerrainCollider)) continue;
            Vector3 n = td.GetInterpolatedNormal(u, v);
            Color col = Color.gray;
            if (maps != null)
            {
                int ax = Mathf.Clamp((int)(u * (aw - 1)), 0, aw - 1);
                int ay = Mathf.Clamp((int)(v * (ah - 1)), 0, ah - 1);
                Color sum = Color.black;
                float total = 0f;
                for (int l = 0; l < layers.Length; l++)
                {
                    float w = maps[ay, ax, l];
                    sum += layerColors[l] * w;
                    total += w;
                }
                if (total > 0.001f) col = sum / total;
            }
            Vector3 contour = Vector3.Cross(n, Vector3.up);
            output.Add(MakePencil(new Vector3(x, y, z), n, contour, col, terrainSizeMultiplier));
        }
        return expected;
    }

    private static Vector3 LongestEdge(Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 e0 = b - a;
        Vector3 e1 = c - b;
        Vector3 e2 = a - c;
        if (e0.sqrMagnitude >= e1.sqrMagnitude && e0.sqrMagnitude >= e2.sqrMagnitude) return e0;
        return e1.sqrMagnitude >= e2.sqrMagnitude ? e1 : e2;
    }

    private Pencil MakePencil(Vector3 p, Vector3 n, Vector3 alongHint, Color col, float sizeMul)
    {
        Vector3 tangent = Vector3.ProjectOnPlane(alongHint, n);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.ProjectOnPlane(Vector3.forward, n);
        if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.ProjectOnPlane(Vector3.right, n);
        tangent.Normalize();
        tangent = Quaternion.AngleAxis(Rand(-alignJitter, alignJitter), n) * tangent;
        if (Rand() < 0.5f) tangent = -tangent;

        float scale = pencilLength * sizeMul * Rand(0.85f, 1.15f);
        float radius = scale * pencilWidth / pencilLength * 0.5f;
        float j = 1f + Rand(-colorJitter, colorJitter);
        Pencil pencil = new Pencil();
        pencil.pos = p + n * (radius * 0.6f);
        pencil.rot = Quaternion.LookRotation(tangent, n);
        pencil.scale = scale;
        pencil.color = Quantize(new Color(col.r * j, col.g * j, col.b * j));
        return pencil;
    }

    private int Quantize(Color c)
    {
        int levels = paletteLevels;
        int r = Mathf.Clamp(Mathf.RoundToInt(c.r * (levels - 1)), 0, levels - 1);
        int g = Mathf.Clamp(Mathf.RoundToInt(c.g * (levels - 1)), 0, levels - 1);
        int b = Mathf.Clamp(Mathf.RoundToInt(c.b * (levels - 1)), 0, levels - 1);
        return (r * levels + g) * levels + b;
    }

    private MatInfo GetMatInfo(Material mat)
    {
        if (mat == null) return fallbackInfo;
        if (matInfos.TryGetValue(mat, out MatInfo cached)) return cached;
        string texProp = mat.HasProperty("_BaseMap") ? "_BaseMap" : (mat.HasProperty("_MainTex") ? "_MainTex" : null);
        string colProp = mat.HasProperty("_BaseColor") ? "_BaseColor" : (mat.HasProperty("_Color") ? "_Color" : null);
        MatInfo info = new MatInfo();
        info.tint = colProp != null ? mat.GetColor(colProp) : Color.white;
        Texture tex = texProp != null ? mat.GetTexture(texProp) : null;
        info.sampler = tex is Texture2D ? GetSampler(tex) : null;
        info.scale = texProp != null ? mat.GetTextureScale(texProp) : Vector2.one;
        info.offset = texProp != null ? mat.GetTextureOffset(texProp) : Vector2.zero;
        matInfos[mat] = info;
        return info;
    }

    private static Color SampleMat(MatInfo info, Vector2 uv)
    {
        if (info == null) return Color.gray;
        if (info.sampler == null) return info.tint;
        Vector2 t = Vector2.Scale(uv, info.scale) + info.offset;
        float u = t.x - Mathf.Floor(t.x);
        float v = t.y - Mathf.Floor(t.y);
        int x = Mathf.Min((int)(u * info.sampler.w), info.sampler.w - 1);
        int y = Mathf.Min((int)(v * info.sampler.h), info.sampler.h - 1);
        Color c = info.sampler.pixels[y * info.sampler.w + x];
        return new Color(c.r * info.tint.r, c.g * info.tint.g, c.b * info.tint.b, 1f);
    }

    private ColorSampler GetSampler(Texture tex)
    {
        if (samplers.TryGetValue(tex, out ColorSampler cached)) return cached;
        int w = Mathf.Min(tex.width, 256);
        int h = Mathf.Min(tex.height, 256);
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D readable = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        readable.Apply(false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        ColorSampler sampler = new ColorSampler();
        sampler.pixels = readable.GetPixels32();
        sampler.w = w;
        sampler.h = h;
        DestroyImmediate(readable);
        samplers[tex] = sampler;
        return sampler;
    }

    private static Color AverageColor(ColorSampler s)
    {
        float r = 0f;
        float g = 0f;
        float b = 0f;
        for (int i = 0; i < s.pixels.Length; i++)
        {
            r += s.pixels[i].r;
            g += s.pixels[i].g;
            b += s.pixels[i].b;
        }
        float n = s.pixels.Length * 255f;
        return new Color(r / n, g / n, b / n, 1f);
    }


    private int WoodIndex { get { return paletteLevels * paletteLevels * paletteLevels; } }

    private int GraphiteIndex { get { return paletteLevels * paletteLevels * paletteLevels + 1; } }

    private void BuildPaletteInfo()
    {
        paletteHeight = Mathf.CeilToInt((paletteLevels * paletteLevels * paletteLevels + 2) / (float)PaletteWidth);
    }

    private Texture2D BuildPalette()
    {
        int levels = paletteLevels;
        Color32[] px = new Color32[PaletteWidth * paletteHeight];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 128, 128, 255);
        for (int i = 0; i < levels * levels * levels; i++)
        {
            int r = i / (levels * levels);
            int g = (i / levels) % levels;
            int b = i % levels;
            px[i] = new Color(r / (levels - 1f), g / (levels - 1f), b / (levels - 1f), 1f);
        }
        px[WoodIndex] = new Color(0.87f, 0.72f, 0.5f, 1f);
        px[GraphiteIndex] = new Color(0.2f, 0.2f, 0.22f, 1f);
        Texture2D tex = new Texture2D(PaletteWidth, paletteHeight, TextureFormat.RGBA32, false, false);
        tex.SetPixels32(px);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply(false, false);
        tex.name = "PencilPalette";
        return tex;
    }

    private Vector2 CellUv(int index)
    {
        return new Vector2((index % PaletteWidth + 0.5f) / PaletteWidth, (index / PaletteWidth + 0.5f) / paletteHeight);
    }

    private static Material BuildMaterial(Texture2D palette)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        Material mat = new Material(shader);
        mat.name = "PencilMaterial";
        mat.SetTexture("_BaseMap", palette);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetColor("_SpecColor", Color.black);
        mat.SetFloat("_Smoothness", 0.1f);
        mat.SetFloat("_Metallic", 0f);
        return mat;
    }

    private static Template BuildTemplate(float radius, bool lite)
    {
        Template t = new Template();
        float zBack = -0.5f;
        float zBodyEnd = lite ? 0.5f : 0.26f;
        AddRing(t, radius, radius, zBack, zBodyEnd, 0);
        if (!lite)
        {
            float graphiteRadius = radius * 0.28f;
            AddRing(t, radius, graphiteRadius, zBodyEnd, 0.44f, 1);
            AddCone(t, graphiteRadius, 0.44f, 0.5f, 2);
            AddCap(t, radius, zBack, 0);
        }
        return t;
    }

    private static Vector3 RingPoint(float radius, int i, float z)
    {
        float a = i * Mathf.PI / 3f;
        return new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, z);
    }

    private static void AddRing(Template t, float r0, float r1, float z0, float z1, byte kind)
    {
        float slope = (r0 - r1) / (z1 - z0);
        for (int i = 0; i < 6; i++)
        {
            float am = (i + 0.5f) * Mathf.PI / 3f;
            Vector3 n = new Vector3(Mathf.Cos(am), Mathf.Sin(am), slope).normalized;
            AddQuad(t, RingPoint(r0, i, z0), RingPoint(r0, i + 1, z0), RingPoint(r1, i + 1, z1), RingPoint(r1, i, z1), n, kind);
        }
    }

    private static void AddCone(Template t, float radius, float z0, float z1, byte kind)
    {
        float slope = radius / (z1 - z0);
        for (int i = 0; i < 6; i++)
        {
            float am = (i + 0.5f) * Mathf.PI / 3f;
            Vector3 n = new Vector3(Mathf.Cos(am), Mathf.Sin(am), slope).normalized;
            Vector3 a = RingPoint(radius, i, z0);
            Vector3 b = RingPoint(radius, i + 1, z0);
            Vector3 tip = new Vector3(0f, 0f, z1);
            int s = t.v.Count;
            t.v.Add(a);
            t.v.Add(b);
            t.v.Add(tip);
            for (int k = 0; k < 3; k++)
            {
                t.n.Add(n);
                t.kind.Add(kind);
            }
            bool flip = Vector3.Dot(Vector3.Cross(b - a, tip - a), n) < 0f;
            t.t.AddRange(flip ? new int[] { s, s + 2, s + 1 } : new int[] { s, s + 1, s + 2 });
        }
    }

    private static void AddQuad(Template t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, byte kind)
    {
        int s = t.v.Count;
        t.v.Add(a);
        t.v.Add(b);
        t.v.Add(c);
        t.v.Add(d);
        for (int k = 0; k < 4; k++)
        {
            t.n.Add(n);
            t.kind.Add(kind);
        }
        bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f;
        t.t.AddRange(flip ? new int[] { s, s + 2, s + 1, s, s + 3, s + 2 } : new int[] { s, s + 1, s + 2, s, s + 2, s + 3 });
    }

    private static void AddCap(Template t, float radius, float z, byte kind)
    {
        Vector3 n = new Vector3(0f, 0f, -1f);
        int s = t.v.Count;
        for (int i = 0; i < 6; i++)
        {
            t.v.Add(RingPoint(radius, i, z));
            t.n.Add(n);
            t.kind.Add(kind);
        }
        bool flip = Vector3.Dot(Vector3.Cross(t.v[s + 1] - t.v[s], t.v[s + 2] - t.v[s]), n) < 0f;
        for (int i = 1; i < 5; i++) t.t.AddRange(flip ? new int[] { s, s + i + 1, s + i } : new int[] { s, s + i, s + i + 1 });
    }

    private Mesh BuildChunkMesh(List<Pencil> list, int start, int count, Template tpl, Matrix4x4 worldToLocal, string meshName)
    {
        int vc = tpl.v.Count;
        int tc = tpl.t.Count;
        Vector3[] verts = new Vector3[count * vc];
        Vector3[] normals = new Vector3[count * vc];
        Vector2[] uvs = new Vector2[count * vc];
        int[] tris = new int[count * tc];
        Vector2 woodUv = CellUv(WoodIndex);
        Vector2 graphiteUv = CellUv(GraphiteIndex);
        for (int p = 0; p < count; p++)
        {
            Pencil pen = list[start + p];
            Vector2 bodyUv = CellUv(pen.color);
            int vo = p * vc;
            for (int k = 0; k < vc; k++)
            {
                Vector3 world = pen.pos + pen.rot * (tpl.v[k] * pen.scale);
                verts[vo + k] = worldToLocal.MultiplyPoint3x4(world);
                normals[vo + k] = worldToLocal.MultiplyVector(pen.rot * tpl.n[k]).normalized;
                byte kind = tpl.kind[k];
                uvs[vo + k] = kind == 0 ? bodyUv : (kind == 1 ? woodUv : graphiteUv);
            }
            int to = p * tc;
            for (int k = 0; k < tc; k++) tris[to + k] = vo + tpl.t[k];
        }
        Mesh mesh = new Mesh();
        mesh.name = meshName;
        if (verts.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Renderer CreateRenderer(Transform parent, string name, Mesh mesh, Material material, int layer)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        if (layer >= 0) go.layer = layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = true;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return mr;
    }

    private static long EstimateAssetBytes(Mesh m)
    {
        long indexBytes = m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2;
        return (m.vertexCount * 32L + m.GetIndexCount(0) * indexBytes) * 2L;
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets", "PencilWorld");
    }

    private static string SafeName(string s)
    {
        return System.Text.RegularExpressions.Regex.Replace(s, "[^A-Za-z0-9_\\-]", "_");
    }
}