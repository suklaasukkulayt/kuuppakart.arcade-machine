using TMPro;
using UnityEngine;

public class BasicCarColorSelector : MonoBehaviour
{
    [SerializeField] private TMP_Text selectedCarNameText;
    [SerializeField] private GameObject selectorRoot;
    [SerializeField] private TMP_Text colorNameText;
    private int selectedColorIndex;
    private GameObject previewObject;
    private int appliedPreviewColor = -1;
    private KuuppaKartControls controls;

    private void Start()
    {
        controls = KuuppaKartControls.EnsureInstance();
        selectedColorIndex = CarColorUtility.GetSelectedIndex();
        Refresh();
    }

    private void Update()
    {
        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();

        bool basicSelected = selectedCarNameText != null && selectedCarNameText.text.ToLowerInvariant().Contains("basic car");
        if (selectorRoot != null && selectorRoot.activeSelf != basicSelected)
            selectorRoot.SetActive(basicSelected);
        if (!basicSelected)
        {
            previewObject = null;
            appliedPreviewColor = -1;
            return;
        }

        if (controls != null)
        {
            if (controls.WasPressed(KuuppaKartAction.MenuUp))
                ChangeColor(-1);
            else if (controls.WasPressed(KuuppaKartAction.MenuDown))
                ChangeColor(1);
        }

        GameObject foundPreview = GameObject.Find("Basic car Preview");
        if (foundPreview != previewObject || appliedPreviewColor != selectedColorIndex)
        {
            previewObject = foundPreview;
            if (previewObject != null)
            {
                CarColorUtility.Apply(previewObject, CarColorUtility.Colors[selectedColorIndex]);
                appliedPreviewColor = selectedColorIndex;
            }
        }
    }

    public void PreviousColor()
    {
        ChangeColor(-1);
    }

    public void NextColor()
    {
        ChangeColor(1);
    }

    public void ChangeColor(int direction)
    {
        selectedColorIndex = (selectedColorIndex + direction + CarColorUtility.Colors.Length) % CarColorUtility.Colors.Length;
        PlayerPrefs.SetInt(CarColorUtility.BasicColorKey, selectedColorIndex);
        PlayerPrefs.Save();
        appliedPreviewColor = -1;
        Refresh();
    }

    private void Refresh()
    {
        if (colorNameText != null)
        {
            colorNameText.text = CarColorUtility.Names[selectedColorIndex];
            colorNameText.color = CarColorUtility.Colors[selectedColorIndex];
        }
    }
}