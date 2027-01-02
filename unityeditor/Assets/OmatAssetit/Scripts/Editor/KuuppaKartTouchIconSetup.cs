using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class KuuppaKartTouchIconSetup
{
    private const string IconFolder = "Assets/OmatAssetit/Graphics/Buttons/";
    private const float GameButtonSize = 72f;
    private const float MenuButtonSize = 64f;
    private const float JoystickSize = 220f;
    private const float HandleSize = 100f;
    private static readonly Vector2 JoystickPosition = new Vector2(-480f, -220f);
    private static readonly Color IconColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    private static readonly Color JoystickBaseColor = new Color(1f, 1f, 1f, 0.25f);
    private static readonly Color JoystickHandleColor = new Color(1f, 1f, 1f, 0.9f);

    [MenuItem("KuuppaKart/Apply Touch Icons")]
    public static void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        foreach (string name in new[] { "boost", "drift", "pause", "lookback", "arrow", "cancel", "confirm", "reset", "circle" })
        {
            if (LoadIcon(name) == null)
            {
                Debug.LogError("Puuttuva kuvake: " + IconFolder + name + ".png");
                return;
            }
        }

        string originalScene = SceneManager.GetActiveScene().path;

        foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
        {
            if (!File.Exists(entry.path))
                continue;

            Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            bool changed = false;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
                {
                    if (rect.name == "Buttons")
                        changed |= SetupGameButtons(rect);
                    else if (rect.name == "MenuButtons" || rect.name == "Menu Buttons")
                        changed |= SetupMenuButtons(rect);
                }
            }

            if (!changed)
                continue;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Kuvakkeet lisätty: " + entry.path);
        }

        if (!string.IsNullOrEmpty(originalScene))
            EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
    }

    private static bool SetupGameButtons(RectTransform root)
    {
        KuuppaKartTouchButton[] buttons = root.GetComponentsInChildren<KuuppaKartTouchButton>(true);

        if (buttons.Length == 0)
            return false;

        foreach (KuuppaKartTouchButton button in buttons)
        {
            RectTransform rect = (RectTransform)button.transform;

            switch (button.action)
            {
                case KuuppaKartAction.Accelerate:
                case KuuppaKartAction.Brake:
                case KuuppaKartAction.TurnLeft:
                case KuuppaKartAction.TurnRight:
                    button.gameObject.SetActive(false);
                    break;
                case KuuppaKartAction.Boost: SetIcon(rect, "boost", GameButtonSize, 0f); break;
                case KuuppaKartAction.Drift: SetIcon(rect, "drift", GameButtonSize, 0f); break;
                case KuuppaKartAction.LookBack: SetIcon(rect, "lookback", GameButtonSize, 0f); break;
                case KuuppaKartAction.Pause: SetIcon(rect, "pause", GameButtonSize, 0f); break;
                case KuuppaKartAction.Reset: SetIcon(rect, "reset", GameButtonSize, 0f); break;
            }
        }

        SetupJoystick(root);
        return true;
    }

    private static bool SetupMenuButtons(RectTransform root)
    {
        bool changed = false;

        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            RectTransform rect = (RectTransform)button.transform;

            switch (button.name)
            {
                case "Previous": SetIcon(rect, "arrow", MenuButtonSize, 90f); break;
                case "Next": SetIcon(rect, "arrow", MenuButtonSize, -90f); break;
                case "UP": SetIcon(rect, "arrow", MenuButtonSize, 0f); break;
                case "DOWN": SetIcon(rect, "arrow", MenuButtonSize, 180f); break;
                case "Confirm": SetIcon(rect, "confirm", MenuButtonSize, 0f); break;
                case "Back": SetIcon(rect, "cancel", MenuButtonSize, 0f); break;
                default: continue;
            }

            changed = true;
        }

        return changed;
    }

    private static void SetIcon(RectTransform button, string iconName, float size, float rotation)
    {
        button.sizeDelta = new Vector2(size, size);

        foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
            label.gameObject.SetActive(false);

        Image icon = GetOrCreateImage("Icon", button, iconName, IconColor);
        icon.raycastTarget = false;

        RectTransform rect = icon.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(10f, 10f);
        rect.offsetMax = new Vector2(-10f, -10f);
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
    }

    private static void SetupJoystick(RectTransform root)
    {
        bool isNew = root.Find("TouchJoystick") == null;
        Image area = GetOrCreateImage("TouchJoystick", root, "circle", JoystickBaseColor);

        if (isNew)
        {
            area.rectTransform.sizeDelta = new Vector2(JoystickSize, JoystickSize);
            area.rectTransform.anchoredPosition = JoystickPosition;
        }

        Image handle = GetOrCreateImage("Handle", area.rectTransform, "circle", JoystickHandleColor);
        handle.raycastTarget = false;
        handle.rectTransform.sizeDelta = new Vector2(HandleSize, HandleSize);
        handle.rectTransform.anchoredPosition = Vector2.zero;

        Transform oldIcon = handle.transform.Find("Icon");

        if (oldIcon != null)
            Object.DestroyImmediate(oldIcon.gameObject);

        if (!area.TryGetComponent(out KuuppaKartTouchJoystick joystick))
            joystick = area.gameObject.AddComponent<KuuppaKartTouchJoystick>();

        joystick.handle = handle.rectTransform;
    }

    private static Image GetOrCreateImage(string name, RectTransform parent, string iconName, Color color)
    {
        Transform existing = parent.Find(name);
        GameObject host = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));

        if (existing == null)
        {
            host.layer = parent.gameObject.layer;
            host.transform.SetParent(parent, false);
        }

        Image image = host.GetComponent<Image>();
        image.sprite = LoadIcon(iconName);
        image.color = color;
        image.preserveAspect = true;
        return image;
    }

    private static Sprite LoadIcon(string name)
    {
        string path = IconFolder + name + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (importer == null)
            return null;

        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
