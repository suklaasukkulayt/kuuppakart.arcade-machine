using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class KuuppaKartTouchIconSetup
{
    private const string TemplatePath = "Assets/_Scenes/KKartOG.unity";

    [MenuItem("KuuppaKart/Apply Touch Icons")]
    public static void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (!File.Exists(TemplatePath))
        {
            Debug.LogError("Template scene not found: " + TemplatePath);
            return;
        }

        string originalScene = SceneManager.GetActiveScene().path;
        foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
        {
            if (entry.path == TemplatePath || !File.Exists(entry.path))
                continue;

            Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
            RectTransform buttons = FindRoot(scene, "Buttons");

            if (buttons == null)
                continue;

            Scene template = EditorSceneManager.OpenScene(TemplatePath, OpenSceneMode.Additive);
            RectTransform templateButtons = FindRoot(template, "Buttons");

            if (templateButtons == null)
            {
                Debug.LogError("Template scene has no Buttons gameobject");
                EditorSceneManager.CloseScene(template, true);
                break;
            }

            CopyNode(templateButtons, buttons);
            DisableMissingButtons(templateButtons, buttons);
            RectTransform menu = FindRoot(scene, "MenuButtons");
            RectTransform templateMenu = FindRoot(template, "MenuButtons");

            if (menu != null && templateMenu != null)
                CopyNode(templateMenu, menu);

            EditorSceneManager.CloseScene(template, true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("KKartOG's buttons copied: " + entry.path);
        }

        if (!string.IsNullOrEmpty(originalScene))
            EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
    }

    private static RectTransform FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
                if (rect.name == name)
                    return rect;

        return null;
    }

    private static void CopyNode(RectTransform source, RectTransform target)
    {
        target.anchorMin = source.anchorMin;
        target.anchorMax = source.anchorMax;
        target.pivot = source.pivot;
        target.sizeDelta = source.sizeDelta;
        target.anchoredPosition = source.anchoredPosition;
        target.localRotation = source.localRotation;
        target.localScale = source.localScale;

        if (source.TryGetComponent(out Image sourceImage) && target.TryGetComponent(out Image targetImage))
        {
            targetImage.sprite = sourceImage.sprite;
            targetImage.color = sourceImage.color;
            targetImage.type = sourceImage.type;
            targetImage.preserveAspect = sourceImage.preserveAspect;
            targetImage.raycastTarget = sourceImage.raycastTarget;
        }

        foreach (Transform child in source)
        {
            Transform match = target.Find(child.name);

            if (match == null)
            {
                if (child.TryGetComponent(out Button _))
                {
                    Debug.LogWarning("No button, no copy: " + target.gameObject.scene.name + "/" + child.name);
                    continue;
                }
                GameObject clone = Object.Instantiate(child.gameObject, target);
                clone.name = child.name;
                continue;
            }
            match.gameObject.SetActive(child.gameObject.activeSelf);
            CopyNode((RectTransform)child, (RectTransform)match);
        }
    }

    private static void DisableMissingButtons(RectTransform source, RectTransform target)
    {
        foreach (Transform child in target)
            if (source.Find(child.name) == null)
                child.gameObject.SetActive(false);
    }
}