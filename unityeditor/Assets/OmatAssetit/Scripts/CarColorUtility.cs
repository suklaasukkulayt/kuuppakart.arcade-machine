using UnityEngine;

public static class CarColorUtility
{
    public const string BasicColorKey = "KuuppaKart.BasicCarColor";
    public static readonly Color KuuppaGreen = new Color(0.16647385f, 0.4056604f, 0.2484193f, 1f);
    public static readonly string[] Names = { "Green", "Blue", "Red", "Yellow", "Purple", "Orange", "Cyan", "Pink" };
    public static readonly Color[] Colors =
    {
        KuuppaGreen,
        new Color(0.06f, 0.38f, 1f, 1f),
        new Color(0.92f, 0.08f, 0.08f, 1f),
        new Color(1f, 0.82f, 0.04f, 1f),
        new Color(0.55f, 0.18f, 0.9f, 1f),
        new Color(1f, 0.34f, 0.03f, 1f),
        new Color(0.02f, 0.82f, 0.82f, 1f),
        new Color(0.96f, 0.22f, 0.58f, 1f)
    };

    public static int GetSelectedIndex()
    {
        return Mathf.Abs(PlayerPrefs.GetInt(BasicColorKey, 0)) % Colors.Length;
    }

    public static Color GetSelectedColor()
    {
        return Colors[GetSelectedIndex()];
    }

    public static string GetSelectedName()
    {
        return Names[GetSelectedIndex()];
    }

    public static int RandomIndex()
    {
        return Random.Range(0, Colors.Length);
    }

    public static Color GetBodyColor(GameObject root, Color fallback)
    {
        if (root == null)
            return fallback;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] materials = renderers[i].sharedMaterials;
            for (int j = 0; j < materials.Length; j++)
            {
                Material material = materials[j];
                if (material == null)
                    continue;
                string materialName = material.name.ToLowerInvariant();
                if (!materialName.Contains("carmaterial") && !materialName.Contains("carpaint") && !materialName.Contains("bodypaint"))
                    continue;
                if (material.HasProperty("_BaseColor"))
                    return material.GetColor("_BaseColor");
                if (material.HasProperty("_Color"))
                    return material.GetColor("_Color");
            }
        }
        return fallback;
    }

    public static Color GetMinimapColor(GameObject root, CarDefinition car, Color fallback)
    {
        if (car != null && car.overrideMinimapColor)
            return car.minimapColor;
        return GetBodyColor(root, fallback);
    }

    public static string GetClosestName(Color color)
    {
        int bestIndex = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < Colors.Length; i++)
        {
            Color difference = Colors[i] - color;
            float distance = difference.r * difference.r + difference.g * difference.g + difference.b * difference.b;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = i;
            }
        }
        return Names[bestIndex];
    }

    public static void Apply(GameObject root, Color color)
    {
        if (root == null)
            return;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
                continue;

            Material[] materials = renderer.materials;
            bool changed = false;
            for (int j = 0; j < materials.Length; j++)
            {
                Material material = materials[j];
                if (material == null)
                    continue;

                string materialName = material.name.ToLowerInvariant();
                bool bodyMaterial = materialName.Contains("carmaterial") || materialName.Contains("carpaint") || materialName.Contains("bodypaint");
                if (!bodyMaterial)
                    continue;

                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", color);
                if (material.HasProperty("_Color"))
                    material.SetColor("_Color", color);
                changed = true;
            }

            if (changed)
                renderer.materials = materials;
        }
    }
}