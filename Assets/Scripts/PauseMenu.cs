using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    private GameObject pauseMenuCanvas;
    private bool isPaused = false;

    private InventoryManager inventoryManager;
    private EquipmentManager equipmentManager;

    void Start()
    {
        var refs = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (refs != null)
        {
            inventoryManager = refs.Inventory;
            equipmentManager = refs.Equipment;
        }

        var ui = PauseUIRefs.Instance;
        if (ui != null) pauseMenuCanvas = ui.pausePanel;
        else Debug.LogWarning("PauseMenu: no PauseMenuCanvas in scene.", this);

        if (pauseMenuCanvas != null)
        {
            AddButtons();
            pauseMenuCanvas.SetActive(false);
        }
    }

    void OnEnable()
    {
        GameEvents.OnPausePressed += TogglePause;   // II button on the HUD (phones have no Esc)
    }

    void OnDisable()
    {
        GameEvents.OnPausePressed -= TogglePause;
    }

    void Update()
    {
        // While the controls, settings or skill screen is open, Esc closes that screen instead.
        if (Input.GetKeyDown(KeyCode.Escape) && !ControlsHelpMenu.OwnsEscape && !SettingsMenu.OwnsEscape &&
            !SkillMenu.OwnsEscape) TogglePause();
    }

    public void TogglePause()
    {
        if (isPaused) { Resume(); return; }

        // Time already stopped by another screen (class picker, controls): don't stack a pause
        // on top - Resume would set the time scale back to 1 under that screen.
        if (Time.timeScale == 0f) return;
        Pause();
    }

    // Top to bottom. Some are buttons of the prefab, the others are added below.
    private static readonly string[] ButtonOrder =
    {
        "ContinueButton", "SaveButton", "ControlsButton", "SettingsButton",
        "RestartButton", "NewGame", "MainMenuButton", "QuitButton"
    };
    private const float ButtonStep = 86f;   // canvas units from one button to the next

    // Adds How to play, Settings and Main menu as copies of a prefab button, then puts all
    // buttons in order. In code, so the prefab layout doesn't have to change.
    private void AddButtons()
    {
        Button template = pauseMenuCanvas.GetComponentInChildren<Button>(true);
        if (template == null) return;

        AddButton(template, "ControlsButton", "How to play", GameEvents.ControlsHelpRequested);
        AddButton(template, "SettingsButton", "Settings", GameEvents.SettingsRequested);
        if (Application.CanStreamedLevelBeLoaded(MainMenu.SceneName))
            AddButton(template, "MainMenuButton", "Save + Main menu", OnMainMenuButton);

        List<RectTransform> found = new List<RectTransform>();
        foreach (string buttonName in ButtonOrder)
        {
            Transform button = template.transform.parent.Find(buttonName);
            if (button != null) found.Add((RectTransform)button);
        }
        for (int i = 0; i < found.Count; i++)
            found[i].anchoredPosition = new Vector2(0f, ((found.Count - 1) / 2f - i) * ButtonStep);
    }

    private static void AddButton(Button template, string buttonName, string text, UnityAction onClick)
    {
        Button button = Instantiate(template, template.transform.parent);
        button.name = buttonName;
        button.onClick = new Button.ButtonClickedEvent();   // drops the copied call
        button.onClick.AddListener(onClick);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }

    private void OnMainMenuButton()
    {
        OnSaveButton();
        Time.timeScale = 1f;
        SceneManager.LoadScene(MainMenu.SceneName);
    }

    public void Pause()
    {
        isPaused = true;
        Time.timeScale = 0f; // freezes all Update-based movement/physics, but not UI
        if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(true);
    }

    public void Resume()
    {
        isPaused = false;
        Time.timeScale = 1f;
        if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(false);
    }

    // Wire this to the Save button
    public void OnSaveButton()
    {
        SaveSystem.Save(GameManager.Instance != null ? GameManager.Instance.Player : null);
    }

    public void OnNewGameButton()
    {
        SaveSystem.ClearSave();
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Wire this to the Restart button
    public void OnRestartButton()
    {
        Time.timeScale = 1f; // must reset before reload, or the new scene loads frozen
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Wire this to the Quit button
    public void OnQuitButton()
    {
        Debug.Log("Quitting game...");
        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
