using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class KuuppaKartGameplaySettingsMenu : MonoBehaviour
{
    public enum EntryAction
    {
        Night,
        Terrain,
        LookBackAnimation,
        ChangeSeason,
        Freecam,
        Back,
        HideHud,
        RetroMode,
        PencilMode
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

    [SerializeField] private GameObject panel;
    [SerializeField] private Entry[] entries;
    [SerializeField] private KuuppaKartGameplaySettings settings;
    [SerializeField] private KuuppaKartPauseMenu pauseMenu;
    [SerializeField] private Color selectedBackgroundColor = new Color(0.05f, 0.42f, 0.61f, 1f);
    [SerializeField] private Color selectedTextColor = new Color(1f, 0.86f, 0.25f, 1f);
    [SerializeField] private KuuppaKartHUDVisibility hudVisibility;

    private readonly Dictionary<Graphic, Color> originalGraphicColors = new Dictionary<Graphic, Color>();
    private readonly Dictionary<TMP_Text, Color> originalTextColors = new Dictionary<TMP_Text, Color>();
    private KuuppaKartControls controls;
    private int selection;
    private int openedFrame = -1;
    public bool IsOpen => panel != null && panel.activeSelf;

    private bool PointerInputEnabled => controls != null && (controls.MouseMenuInputEnabled || controls.TouchInputMode);

    private void Awake()
    {
        if (hudVisibility == null)
            hudVisibility = GetComponent<KuuppaKartHUDVisibility>();
        if (hudVisibility == null)
            hudVisibility = FindFirstObjectByType<KuuppaKartHUDVisibility>();
        controls = KuuppaKartControls.EnsureInstance();
        if (settings == null)
            settings = GetComponent<KuuppaKartGameplaySettings>();
        if (pauseMenu == null)
            pauseMenu = GetComponent<KuuppaKartPauseMenu>();

        CacheEntries();
        if (panel != null)
            panel.SetActive(false);
        RefreshValues();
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
        if (direction != 0 && entries != null && entries.Length > 0)
        {
            selection = WrapIndex(selection + direction, entries.Length);
            RefreshHighlights();
        }

        if (controls.MenuConfirmPressed)
            ConfirmSelection();
    }

    public void Open()
    {
        if (panel == null)
            return;

        panel.SetActive(true);
        openedFrame = Time.frameCount;
        selection = FindFirstValidEntry();
        RefreshValues();
        RefreshHighlights();
    }

    public void Close()
    {
        if (panel != null)
            panel.SetActive(false);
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

    private void RegisterPointerEnter(Button button, Action callback)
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

    private void CacheColors(Entry entry)
    {
        if (entry.highlightGraphic != null && !originalGraphicColors.ContainsKey(entry.highlightGraphic))
            originalGraphicColors.Add(entry.highlightGraphic, entry.highlightGraphic.color);
        if (entry.label != null && !originalTextColors.ContainsKey(entry.label))
            originalTextColors.Add(entry.label, entry.label.color);
        if (entry.value != null && !originalTextColors.ContainsKey(entry.value))
            originalTextColors.Add(entry.value, entry.value.color);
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
        ConfirmSelection();
    }

    private void ConfirmSelection()
    {
        Debug.Log("GameplaySettingsMenu confirm: selection=" + selection + " settingsNull=" + (settings == null) + " entries=" + (entries == null ? -1 : entries.Length));
        if (settings == null || entries == null || selection < 0 || selection >= entries.Length || entries[selection] == null)
            return;

        switch (entries[selection].action)
        {
            case EntryAction.Night:
                settings.ToggleNight();
                break;
            case EntryAction.Terrain:
                settings.ToggleTerrain();
                break;
            case EntryAction.LookBackAnimation:
                settings.ToggleLookBackAnimation();
                break;
            case EntryAction.ChangeSeason:
                settings.NextTheme();
                break;
            case EntryAction.Freecam:
                settings.ToggleFreecam();
                break;
            case EntryAction.HideHud:
                if (hudVisibility != null)
                    hudVisibility.ToggleHud();
                break;
            case EntryAction.RetroMode:
                KuuppaKartRetroMode.CycleMode();
                break;
            case EntryAction.PencilMode:
                settings.TogglePencilMode();
                break;
            case EntryAction.Back:
                ReturnToPauseMenu();
                return;
        }

        RefreshValues();
        RefreshHighlights();
    }

    private void ReturnToPauseMenu()
    {
        if (pauseMenu != null)
            pauseMenu.ReturnFromGameplaySettings();
        else
            Close();
    }

    private void RefreshValues()
    {
        if (settings == null || entries == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry == null || entry.value == null)
                continue;

            switch (entry.action)
            {
                case EntryAction.Night:
                    entry.value.text = settings.NightActive ? "ON" : "OFF";
                    break;
                case EntryAction.Terrain:
                    entry.value.text = settings.TerrainRemoved ? "OFF" : "ON";
                    break;
                case EntryAction.LookBackAnimation:
                    entry.value.text = settings.LookBackAnimationDisabled ? "OFF" : "ON";
                    break;
                case EntryAction.Freecam:
                    entry.value.text = settings.FreecamEnabled ? "ON" : "OFF";
                    break;
                case EntryAction.HideHud:
                    entry.value.text = hudVisibility != null ? (hudVisibility.IsHudHidden ? "ON" : "OFF") : "GAME ONLY";
                    break;
                case EntryAction.RetroMode:
                    entry.value.text = KuuppaKartRetroMode.CurrentModeName;
                    break;
                case EntryAction.PencilMode:
                    entry.value.text = settings.PencilModeEnabled ? "ON" : "OFF";
                    break;
                case EntryAction.ChangeSeason:
                    entry.value.text = settings.CurrentThemeName;
                    break;
                default:
                    entry.value.text = string.Empty;
                    break;
            }
        }
    }

    private void RefreshHighlights()
    {
        if (entries == null)
            return;

        for (int i = 0; i < entries.Length; i++)
        {
            Entry entry = entries[i];
            if (entry == null)
                continue;

            if (entry.highlightGraphic != null && originalGraphicColors.TryGetValue(entry.highlightGraphic, out Color graphicColor))
                entry.highlightGraphic.color = i == selection ? selectedBackgroundColor : graphicColor;
            if (entry.label != null && originalTextColors.TryGetValue(entry.label, out Color labelColor))
                entry.label.color = i == selection ? selectedTextColor : labelColor;
            if (entry.value != null && originalTextColors.TryGetValue(entry.value, out Color valueColor))
                entry.value.color = i == selection ? selectedTextColor : valueColor;
        }
    }

    private int FindFirstValidEntry()
    {
        if (entries == null)
            return 0;
        for (int i = 0; i < entries.Length; i++)
            if (entries[i] != null && entries[i].button != null)
                return i;
        return 0;
    }

    private static int WrapIndex(int value, int length)
    {
        return (value % length + length) % length;
    }
}