using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class KuuppaKartAudioSettingsMenu : MonoBehaviour
{
    public enum EntryAction
    {
        Music,
        SoundEffects,
        Back
    }

    [Serializable]
    public sealed class Entry
    {
        public Button button;
        public Graphic highlightGraphic;
        public TMP_Text label;
        public TMP_Text value;
        public EntryAction action;
    }

    private static readonly float[] Steps = { 0f, 0.25f, 0.5f, 0.75f, 1f };

    [SerializeField] private GameObject panel;
    [SerializeField] private Entry[] entries;
    [SerializeField] private KuuppaKartPauseMenu pauseMenu;
    [SerializeField] private Color selectedBackgroundColor = new Color(0.05f, 0.42f, 0.61f, 1f);
    [SerializeField] private Color selectedTextColor = new Color(1f, 0.86f, 0.25f, 1f);

    private readonly Dictionary<Graphic, Color> originalGraphicColors = new Dictionary<Graphic, Color>();
    private readonly Dictionary<TMP_Text, Color> originalTextColors = new Dictionary<TMP_Text, Color>();
    private KuuppaKartControls controls;
    private int selection;
    private int openedFrame = -1;

    public bool IsOpen => panel != null && panel.activeSelf;

    private bool PointerInputEnabled => controls != null && (controls.MouseMenuInputEnabled || controls.TouchInputMode);

    private void Awake()
    {
        controls = KuuppaKartControls.EnsureInstance();
        if (pauseMenu == null)
            pauseMenu = GetComponent<KuuppaKartPauseMenu>();

        CacheEntries();
        if (panel != null)
            panel.SetActive(false);
        RefreshValues();
    }

    private void OnDisable()
    {
        KuuppaKartAudioSettings.SfxPreview = false;
    }

    private void Update()
    {
        if (!IsOpen || Time.frameCount == openedFrame)
            return;

        if (controls == null)
            controls = KuuppaKartControls.EnsureInstance();
        if (controls == null || controls.IsRebinding)
            return;

        if (controls.MenuBackPressed)
        {
            ReturnToPauseMenu();
            return;
        }

        int direction = controls.MenuSelectionDirectionThisFrame;
        if (direction != 0)
        {
            selection = Wrap(selection + direction, entries.Length);
            RefreshHighlights();
        }

        int horizontal = controls.MenuHorizontalDirectionThisFrame;
        if (horizontal != 0 && entries[selection].action != EntryAction.Back)
        {
            SetVolume(entries[selection].action, Mathf.Round((GetVolume(entries[selection].action) + horizontal * 0.1f) * 10f) / 10f);
            RefreshValues();
        }

        if (controls.MenuConfirmPressed)
            Confirm();
    }

    public void Open()
    {
        if (panel == null || entries == null || entries.Length == 0)
            return;

        panel.SetActive(true);
        openedFrame = Time.frameCount;
        selection = 0;
        RefreshValues();
        RefreshHighlights();
    }

    public void Close()
    {
        if (panel != null && panel.activeSelf)
            panel.SetActive(false);
        KuuppaKartAudioSettings.SfxPreview = false;
    }

    private void ReturnToPauseMenu()
    {
        if (pauseMenu != null)
            pauseMenu.ReturnFromAudioSettings();
        else
            Close();
    }

    private void Confirm()
    {
        Entry entry = entries[selection];
        if (entry.action == EntryAction.Back)
        {
            ReturnToPauseMenu();
            return;
        }

        float current = GetVolume(entry.action);
        float next = Steps[0];
        for (int i = 0; i < Steps.Length; i++)
        {
            if (Steps[i] > current + 0.01f)
            {
                next = Steps[i];
                break;
            }
        }

        SetVolume(entry.action, next);
        RefreshValues();
    }

    private static float GetVolume(EntryAction action)
    {
        return action == EntryAction.Music ? KuuppaKartAudioSettings.MusicVolume : KuuppaKartAudioSettings.SfxVolume;
    }

    private static void SetVolume(EntryAction action, float value)
    {
        if (action == EntryAction.Music)
            KuuppaKartAudioSettings.SetMusicVolume(value);
        else
            KuuppaKartAudioSettings.SetSfxVolume(value);
    }

    private static string Format(float value)
    {
        int percent = Mathf.RoundToInt(value * 100f);
        return percent <= 0 ? "OFF" : percent + "%";
    }

    private void CacheEntries()
    {
        if (entries == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry == null || entry.button == null)
                continue;

            entry.button.navigation = new Navigation { mode = Navigation.Mode.None };
            entry.button.transition = Selectable.Transition.None;
            if (entry.highlightGraphic == null)
                entry.highlightGraphic = entry.button.targetGraphic;
            if (entry.label == null)
                entry.label = entry.button.GetComponentInChildren<TMP_Text>();

            int index = i;
            entry.button.onClick.AddListener(() => HandleClick(index));
            RegisterPointerEnter(entry.button, () => HandleHover(index));
            CacheColors(entry);
        }
    }

    private void CacheColors(Entry entry)
    {
        if (entry.highlightGraphic != null && !originalGraphicColors.ContainsKey(entry.highlightGraphic))
            originalGraphicColors.Add(entry.highlightGraphic, entry.highlightGraphic.color);
        if (entry.label != null && !originalTextColors.ContainsKey(entry.label))
            originalTextColors.Add(entry.label, entry.label.color);
        if (entry.value != null && !originalTextColors.ContainsKey(entry.value))
            originalTextColors.Add(entry.value, entry.value.color);
    }

    private void RefreshValues()
    {
        if (entries == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry == null || entry.value == null)
                continue;
            entry.value.text = entry.action == EntryAction.Back ? string.Empty : Format(GetVolume(entry.action));
        }
    }

    private void RefreshHighlights()
    {
        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry == null)
                continue;

            bool selected = i == selection;
            if (entry.highlightGraphic != null && originalGraphicColors.TryGetValue(entry.highlightGraphic, out Color graphicColor))
                entry.highlightGraphic.color = selected ? selectedBackgroundColor : graphicColor;
            if (entry.label != null && originalTextColors.TryGetValue(entry.label, out Color labelColor))
                entry.label.color = selected ? selectedTextColor : labelColor;
            if (entry.value != null && originalTextColors.TryGetValue(entry.value, out Color valueColor))
                entry.value.color = selected ? selectedTextColor : valueColor;
        }

        KuuppaKartAudioSettings.SfxPreview = IsOpen && entries[selection] != null && entries[selection].action == EntryAction.SoundEffects;
    }

    private void HandleHover(int index)
    {
        if (!IsOpen || !PointerInputEnabled)
            return;
        selection = index;
        RefreshHighlights();
    }

    private void HandleClick(int index)
    {
        if (!IsOpen || !PointerInputEnabled)
            return;
        selection = index;
        Confirm();
        RefreshHighlights();
    }

    private static void RegisterPointerEnter(Button button, Action callback)
    {
        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null)
            trigger = button.gameObject.AddComponent<EventTrigger>();
        if (trigger.triggers == null)
            trigger.triggers = new List<EventTrigger.Entry>();

        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        entry.callback.AddListener(_ => callback());
        trigger.triggers.Add(entry);
    }

    private static int Wrap(int value, int length)
    {
        return (value % length + length) % length;
    }
}