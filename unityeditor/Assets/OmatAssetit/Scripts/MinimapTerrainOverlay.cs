using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

[DefaultExecutionOrder(1100)]
public class MinimapTerrainOverlay : MonoBehaviour
{
    [Header("Terrain")]
    [SerializeField] private bool showTerrain = true;
    [Range(16, 256)] [SerializeField] private int terrainResolution = 64;
    [Min(1f)] [SerializeField] private float mapPadding = 1.12f;
    [SerializeField] private string minimapLayerName = "MinimapOnly";
    [SerializeField] private Color lowTerrainColor = new Color(0.22f, 0.33f, 0.22f, 1f);
    [SerializeField] private Color middleTerrainColor = new Color(0.46f, 0.44f, 0.29f, 1f);
    [SerializeField] private Color highTerrainColor = new Color(0.66f, 0.66f, 0.62f, 1f);

    private readonly List<GameObject> terrainProxies = new List<GameObject>();
    private readonly List<Mesh> terrainMeshes = new List<Mesh>();
    private Material terrainMaterial;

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

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");
        if (shader == null)
            return;
        terrainMaterial = new Material(shader);
        terrainMaterial.name = "Minimap Terrain Height Material";

        Terrain[] terrains = Terrain.activeTerrains;
        if (terrains == null || terrains.Length == 0)
            return;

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
            renderer.sharedMaterial = terrainMaterial;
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

        float padding = mapPadding;
        float halfHeight = Mathf.Max(finalBounds.extents.z, finalBounds.extents.x / Mathf.Max(0.1f, mapCamera.aspect)) * padding;
        float halfWidth = halfHeight * mapCamera.aspect;
        float aspect = Mathf.Max(0.1f, mapCamera.aspect);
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

    private Mesh BuildTerrainMesh(TerrainData data)
    {
        int resolution = Mathf.Clamp(terrainResolution, 16, 256);
        int side = resolution + 1;
        int vertexCount = side * side;
        Vector3[] vertices = new Vector3[vertexCount];
        Vector2[] uv = new Vector2[vertexCount];
        Color[] colors = new Color[vertexCount];
        int[] triangles = new int[resolution * resolution * 6];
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
                int index = z * side + x;
                vertices[index] = new Vector3(u * size.x, height, v * size.z);
                uv[index] = new Vector2(u, v);
            }
        }

        int triangleIndex = 0;
        for (int z = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int a = z * side + x;
                int b = a + 1;
                int c = a + side;
                int d = c + 1;
                triangles[triangleIndex++] = a;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = b;
                triangles[triangleIndex++] = b;
                triangles[triangleIndex++] = c;
                triangles[triangleIndex++] = d;
            }
        }

        float heightRange = Mathf.Max(0.01f, maxHeight - minHeight);
        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                int index = z * side + x;
                float normalized = Mathf.Clamp01((vertices[index].y - minHeight) / heightRange);
                float band = Mathf.Floor(normalized * 8f) / 8f;
                Color color = band < 0.5f
                    ? Color.Lerp(lowTerrainColor, middleTerrainColor, band * 2f)
                    : Color.Lerp(middleTerrainColor, highTerrainColor, (band - 0.5f) * 2f);
                colors[index] = color;
            }
        }

        Mesh mesh = new Mesh();
        mesh.name = "Minimap Terrain Height Mesh";
        if (vertexCount > 65000)
            mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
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
        if (terrainMaterial != null)
            Destroy(terrainMaterial);
    }
}