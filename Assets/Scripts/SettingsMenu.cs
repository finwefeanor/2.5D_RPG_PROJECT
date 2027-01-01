// ============================================================
//  SettingsMenu.cs  -  Assets/Scripts/
//  "Settings" screen: graphics, touch controls, volume, map, goal arrow,
//  aim line of enemy archers.
//  On the GameManager prefab (opened from the pause menu) and on
//  the MainMenu prefab. Opens on GameEvents.SettingsRequested.
//
//  UI only: the values live in GameSettings and work at once,
//  there is no Apply button. Builds its own UI, nothing to wire.
// ============================================================
using UnityEngine;
using UnityEngine.UI;

public class SettingsMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    // Same as ControlsHelpMenu: Esc closes this screen, not the pause menu behind it.
    public static bool OwnsEscape => IsOpen || closedFrame == Time.frameCount;
    private static int closedFrame = -1;

    private GameObject panel;
    private Button[] graphicsButtons;
    private Button[] touchButtons;
    private Button[] mapButtons;
    private Button[] arrowButtons;
    private Button[] aimLineButtons;
    private Text volumeText;
    private float timeScaleBefore = 1f;

    void OnEnable() => GameEvents.OnSettingsRequested += Open;
    void OnDisable() => GameEvents.OnSettingsRequested -= Open;

    void OnDestroy()
    {
        IsOpen = false;   // static: don't carry "open" into the next scene
    }

    void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    public void Open()
    {
        if (IsOpen) return;
        if (panel == null) BuildUI();
        timeScaleBefore = Time.timeScale;   // 0 when opened from the pause menu, and stays 0
        Time.timeScale = 0f;
        IsOpen = true;
        panel.SetActive(true);
        Redraw();
    }

    public void Close()
    {
        if (!IsOpen) return;
        panel.SetActive(false);
        Time.timeScale = timeScaleBefore;
        IsOpen = false;
        closedFrame = Time.frameCount;
    }

    // -----------------------------------------------------------

    private void SetGraphics(int level)
    {
        GameSettings.Graphics = level;
        Redraw();
    }

    private void SetTouch(int choice)
    {
        GameSettings.TouchControls = choice == 1;
        Redraw();
    }

    private void SetMap(int choice)
    {
        GameSettings.Map = choice == 1;
        Redraw();
    }

    private void SetArrow(int choice)
    {
        GameSettings.GoalArrow = choice == 1;
        Redraw();
    }

    private void SetAimLine(int choice)
    {
        GameSettings.AimLine = choice == 1;
        Redraw();
    }

    private void ChangeVolume(int steps)
    {
        GameSettings.Volume += steps;
        Redraw();
    }

    private void Redraw()
    {
        Mark(graphicsButtons, GameSettings.Graphics);
        Mark(touchButtons, GameSettings.TouchControls ? 1 : 0);
        Mark(mapButtons, GameSettings.Map ? 1 : 0);
        Mark(arrowButtons, GameSettings.GoalArrow ? 1 : 0);
        Mark(aimLineButtons, GameSettings.AimLine ? 1 : 0);
        volumeText.text = GameSettings.Volume * 100 / GameSettings.VolumeSteps + " %";
    }

    // The chosen option is gold, the others grey.
    private static void Mark(Button[] options, int chosen)
    {
        for (int i = 0; i < options.Length; i++)
            options[i].GetComponent<Image>().color = i == chosen ? MenuUI.ButtonColor : MenuUI.ButtonOff;
    }

    private void BuildUI()
    {
        Transform canvas = MenuUI.Canvas(transform, "SettingsCanvas", 60);   // above pause menu, shop and HUD
        panel = MenuUI.Image(canvas, "SettingsPanel", MenuUI.Dim, Vector2.zero, Vector2.one).gameObject;
        Transform box = MenuUI.Image(panel.transform, "Box", MenuUI.Box, new Vector2(0.18f, 0.05f), new Vector2(0.82f, 0.95f)).transform;

        MenuUI.Text(box, "Title", "Settings", 48, FontStyle.Bold, MenuUI.Gold, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0.89f), new Vector2(1f, 0.99f));

        string[] offOn = { "Off", "On" };

        Row(box, "Graphics", "Low runs best on phones and old laptops: less sharp, no glow", 0.755f);
        graphicsButtons = Options(box, GameSettings.GraphicsNames, 0.755f, SetGraphics);

        Row(box, "Touch controls", "Stick and buttons on the screen. Off = keyboard and mouse", 0.63f);
        touchButtons = Options(box, offOn, 0.63f, SetTouch);

        const float volume = 0.505f;
        Row(box, "Volume", "Music and sounds", volume);
        MenuUI.Button(box, "Quieter", "-", 44, () => ChangeVolume(-1), new Vector2(0.52f, volume + 0.02f), new Vector2(0.62f, volume + 0.12f));
        MenuUI.Button(box, "Louder", "+", 44, () => ChangeVolume(1), new Vector2(0.86f, volume + 0.02f), new Vector2(0.96f, volume + 0.12f));
        volumeText = MenuUI.Text(box, "VolumeText", "", 34, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                                 new Vector2(0.62f, volume + 0.02f), new Vector2(0.86f, volume + 0.12f));

        Row(box, "Map", "Small map with your goal above it. M switches it while playing", 0.38f);
        mapButtons = Options(box, offOn, 0.38f, SetMap);

        Row(box, "Goal arrow", "A gold arrow that points to the next goal", 0.255f);
        arrowButtons = Options(box, offOn, 0.255f, SetArrow);

        Row(box, "Aim line", "Shows where an enemy archer is going to shoot. Off = watch the arrow", 0.13f);
        aimLineButtons = Options(box, offOn, 0.13f, SetAimLine);

        MenuUI.Button(box, "CloseButton", "Back", 32, Close, new Vector2(0.36f, 0.02f), new Vector2(0.64f, 0.10f));
    }

    private static void Row(Transform box, string heading, string hint, float bottom)
    {
        MenuUI.Text(box, heading, heading, 34, FontStyle.Bold, MenuUI.Gold, TextAnchor.LowerLeft,
                    new Vector2(0.04f, bottom + 0.07f), new Vector2(0.50f, bottom + 0.13f));
        MenuUI.Text(box, heading + "Hint", hint, 22, FontStyle.Normal, Color.white, TextAnchor.UpperLeft,
                    new Vector2(0.04f, bottom - 0.01f), new Vector2(0.50f, bottom + 0.065f));
    }

    private static Button[] Options(Transform box, string[] names, float bottom, System.Action<int> choose)
    {
        const float left = 0.52f, right = 0.96f, gap = 0.012f;
        var buttons = new Button[names.Length];
        float width = (right - left + gap) / names.Length;
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;   // each button remembers its own number
            float x = left + i * width;
            buttons[i] = MenuUI.Button(box, names[i], names[i], 30, () => choose(index),
                                       new Vector2(x, bottom + 0.02f), new Vector2(x + width - gap, bottom + 0.12f));
        }
        return buttons;
    }
}
