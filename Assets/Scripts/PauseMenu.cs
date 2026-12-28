using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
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
            AddControlsButton();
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
        // While the controls or the skill screen is open, Esc closes that screen instead.
        if (Input.GetKeyDown(KeyCode.Escape) && !ControlsHelpMenu.OwnsEscape && !SkillMenu.OwnsEscape) TogglePause();
    }

    public void TogglePause()
    {
        if (isPaused) { Resume(); return; }

        // Time already stopped by another screen (class picker, controls): don't stack a pause
        // on top - Resume would set the time scale back to 1 under that screen.
        if (Time.timeScale == 0f) return;
        Pause();
    }

    // Adds a "Controls" button under the lowest button of the pause panel: a copy of it with
    // its prefab OnClick removed. Done in code so the prefab layout doesn't have to change.
    private void AddControlsButton()
    {
        Button[] buttons = pauseMenuCanvas.GetComponentsInChildren<Button>(true);
        if (buttons.Length == 0) return;

        Button lowest = buttons[0];
        foreach (Button b in buttons)
        {
            if (((RectTransform)b.transform).anchoredPosition.y < ((RectTransform)lowest.transform).anchoredPosition.y)
                lowest = b;
        }

        Button controls = Instantiate(lowest, lowest.transform.parent);
        controls.name = "ControlsButton";
        var lowestRt = (RectTransform)lowest.transform;
        ((RectTransform)controls.transform).anchoredPosition =
            lowestRt.anchoredPosition + new Vector2(0f, -(lowestRt.sizeDelta.y + 8f));

        controls.onClick = new Button.ButtonClickedEvent();   // drops the copied Quit / Save call
        controls.onClick.AddListener(GameEvents.ControlsHelpRequested);

        TMP_Text label = controls.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "Controls";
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
