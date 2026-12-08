using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(1100)]
public class MinimapTerrainOverlay : MonoBehaviour
{
    private const int BandCount = 9;
    private const int WallIndex = BandCount;

    [Header("Terrain")]
    [SerializeField] private bool showTerrain = true;
    [Range(16, 256)] [SerializeField] private int terrainDetail = 160;
    [Min(1f)] [SerializeField] private float mapPadding = 1.12f;
    [SerializeField] private string minimapLayerName = "MinimapOnly";
    [SerializeField] private Color lowTerrainColor = new Color(0.22f, 0.33f, 0.22f, 1f);
    [SerializeField] private Color middleTerrainColor = new Color(0.46f, 0.44f, 0.29f, 1f);
    [SerializeField] private Color highTerrainColor = new Color(0.66f, 0.66f, 0.62f, 1f);
    [Range(10f, 80f)] [SerializeField] private float wallSlopeAngle = 38f;
    [SerializeField] private Color wallColor = new Color(0.9f, 0.88f, 0.8f, 1f);

    private readonly List<GameObject> terrainProxies = new List<GameObject>();
    private readonly List<Mesh> terrainMeshes = new List<Mesh>();
    private readonly List<Material> bandMaterials = new List<Material>();

    private IEnumerator Start()
    {
        if (!showTerrain)
            yield break;
        yield return null;
        CreateTerrainOverlay();
    }

    private void CreateTerrainOverlay()
    {
        int layer = LayerMask.NameToLayer(minimapLayerName);
        if (layer < 0)
        {
            Debug.LogError("MinimapTerrainOverlay: Create the '" + minimapLayerName + "' layer first.", this);
            return;
        }

        Camera mapCamera = null;
        GameObject cameraObject = GameObject.Find("Track Minimap Camera");
        if (cameraObject != null)
            mapCamera = cameraObject.GetComponent<Camera>();
        if (mapCamera == null)
        {
            Debug.LogWarning("MinimapTerrainOverlay: Track Minimap Camera was not found.", this);
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        if (shader == null)
            shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("MinimapTerrainOverlay: no usable shader found.", this);
            return;
        }

        CreateBandMaterials(shader);

        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains == null || terrains.Length == 0)
        {
            Debug.LogWarning("MinimapTerrainOverlay: no active terrains.", this);
            return;
        }

        Bounds combinedBounds = new Bounds();
        bool hasBounds = false;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain terrain = terrains[i];
            if (terrain == null || terrain.terrainData == null || !terrain.gameObject.activeInHierarchy)
                continue;

            GameObject proxy = new GameObject(terrain.name + " Minimap Terrain");
            proxy.layer = layer;
            proxy.hideFlags = HideFlags.HideInHierarchy;
            proxy.transform.SetParent(terrain.transform, false);
            Mesh mesh = BuildTerrainMesh(terrain.terrainData);
            MeshFilter filter = proxy.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer renderer = proxy.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = bandMaterials.ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
            terrainProxies.Add(proxy);
            terrainMeshes.Add(mesh);

            Bounds terrainBounds = terrain.terrainData.bounds;
            Vector3 worldCenter = terrain.transform.TransformPoint(terrainBounds.center);
            Vector3 worldSize = Vector3.Scale(terrainBounds.size, terrain.transform.lossyScale);
            Bounds worldBounds = new Bounds(worldCenter, worldSize);
            if (!hasBounds)
            {
                combinedBounds = worldBounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(worldBounds);
            }
        }

        Debug.Log("[MinimapTerrain] shader=" + shader.name + " proxies=" + terrainProxies.Count);

        if (!hasBounds)
            return;

        Minimap minimap = FindFirstObjectByType<Minimap>();
        Bounds finalBounds = combinedBounds;
        if (minimap != null)
        {
            FieldInfo boundsField = typeof(Minimap).GetField("mapBounds", BindingFlags.Instance | BindingFlags.NonPublic);
            if (boundsField != null && boundsField.GetValue(minimap) is Bounds trackBounds)
            {
                finalBounds.Encapsulate(trackBounds);
                boundsField.SetValue(minimap, finalBounds);
            }
        }

        float aspect = Mathf.Max(0.1f, mapCamera.aspect);
        float padding = mapPadding;
        float halfHeight = Mathf.Max(finalBounds.extents.z, finalBounds.extents.x / aspect) * padding;
        float halfWidth = halfHeight * aspect;
        if (minimap != null)
        {
            typeof(Minimap).GetField("halfHeight", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(minimap, halfHeight);
            typeof(Minimap).GetField("halfWidth", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(minimap, halfWidth);
        }
        mapCamera.orthographicSize = Mathf.Max(1f, halfHeight);
        Vector3 cameraPosition = mapCamera.transform.position;
        cameraPosition.x = finalBounds.center.x;
        cameraPosition.z = finalBounds.center.z;
        cameraPosition.y = Mathf.Max(cameraPosition.y, finalBounds.max.y + Mathf.Max(100f, finalBounds.extents.y + 50f));
        mapCamera.transform.position = cameraPosition;
        mapCamera.farClipPlane = Mathf.Max(mapCamera.farClipPlane, cameraPosition.y - finalBounds.min.y + 100f);
    }

    private void CreateBandMaterials(Shader shader)
    {
        for (int i = 0; i < BandCount; i++)
        {
            float band = i / 8f;
            Color color = band < 0.5f ? Color.Lerp(lowTerrainColor, middleTerrainColor, band * 2f) : Color.Lerp(middleTerrainColor, highTerrainColor, (band - 0.5f) * 2f);
            bandMaterials.Add(CreateTerrainMaterial(shader, color, "Minimap Terrain Band " + i));
        }
        bandMaterials.Add(CreateTerrainMaterial(shader, wallColor, "Minimap Terrain Wall"));
    }

    private static Material CreateTerrainMaterial(Shader shader, Color color, string materialName)
    {
        Material material = new Material(shader);
        material.name = materialName;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        material.renderQueue = 1000;
        return material;
    }

    private Mesh BuildTerrainMesh(TerrainData data)
    {
        int resolution = Mathf.Clamp(terrainDetail, 16, 256);
        int side = resolution + 1;
        int vertexCount = side * side;
        Vector3[] vertices = new Vector3[vertexCount];
        Vector3 size = data.size;
        float minHeight = float.MaxValue;
        float maxHeight = float.MinValue;
        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                float u = x / (float)resolution;
                float v = z / (float)resolution;
                float height = data.GetInterpolatedHeight(u, v);
                minHeight = Mathf.Min(minHeight, height);
                maxHeight = Mathf.Max(maxHeight, height);
                vertices[z * side + x] = new Vector3(u * size.x, height, v * size.z);
            }
        }

        float heightRange = Mathf.Max(0.01f, maxHeight - minHeight);
        float cellSize = (size.x + size.z) * 0.5f / resolution;
        List<int>[] bandTriangles = new List<int>[BandCount + 1];
        for (int i = 0; i < bandTriangles.Length; i++)
            bandTriangles[i] = new List<int>();

        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int a = z * side + x;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;

                List<int> first = bandTriangles[GetSubMesh(vertices[a].y, vertices[c].y, vertices[b].y, minHeight, heightRange, cellSize)];
                first.Add(a);
                first.Add(c);
                first.Add(b);

                List<int> second = bandTriangles[GetSubMesh(vertices[b].y, vertices[c].y, vertices[d].y, minHeight, heightRange, cellSize)];
                second.Add(b);
                second.Add(c);
                second.Add(d);
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "Minimap Terrain Height Mesh";
        if (vertexCount > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.subMeshCount = bandTriangles.Length;
        for (int i = 0; i < bandTriangles.Length; i++)
            mesh.SetTriangles(bandTriangles[i], i, false);
        mesh.RecalculateBounds();
        return mesh;
    }

    private int GetSubMesh(float h0, float h1, float h2, float minHeight, float heightRange, float cellSize)
    {
        float highest = Mathf.Max(h0, Mathf.Max(h1, h2));
        float lowest = Mathf.Min(h0, Mathf.Min(h1, h2));
        if (Mathf.Atan2(highest - lowest, Mathf.Max(0.01f, cellSize)) * Mathf.Rad2Deg >= wallSlopeAngle)
            return WallIndex;
        float normalized = Mathf.Clamp01((highest - minHeight) / heightRange);
        return Mathf.Clamp(Mathf.FloorToInt(normalized * 8f), 0, BandCount - 1);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < terrainProxies.Count; i++)
        {
            if (terrainProxies[i] != null)
                Destroy(terrainProxies[i]);
        }
        for (int i = 0; i < terrainMeshes.Count; i++)
        {
            if (terrainMeshes[i] != null)
                Destroy(terrainMeshes[i]);
        }
        for (int i = 0; i < bandMaterials.Count; i++)
        {
            if (bandMaterials[i] != null)
                Destroy(bandMaterials[i]);
        }
    }
}