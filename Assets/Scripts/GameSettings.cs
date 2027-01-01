// ============================================================
//  GameSettings.cs  -  Assets/Scripts/
//  The player's options: touch controls, graphics, volume, map, goal
//  arrow, aim line of enemy archers.
//  Static, PlayerPrefs, like SaveSystem - but separate from it:
//  a new game keeps the options.
//
//  SettingsMenu changes them, everybody else only reads them or
//  listens to GameEvents.OnSettingsChanged (HudLayout, MiniMap, GoalGuide).
//  An option nobody has touched follows the device: touch
//  controls on for phones, off on a PC; graphics = the platform's
//  default in Project Settings -> Quality.
// ============================================================
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class GameSettings
{
    private const string TouchKey = "OptTouchControls";
    private const string GraphicsKey = "OptGraphics";
    private const string VolumeKey = "OptVolume";
    private const string MapKey = "OptMap";
    private const string GoalArrowKey = "OptGoalArrow";
    private const string AimLineKey = "OptAimLine";

    public const int VolumeSteps = 10;

    // ---- Touch controls ---------------------------------------

    public static bool TouchControls
    {
        get => PlayerPrefs.GetInt(TouchKey, Application.isMobilePlatform ? 1 : 0) == 1;
        set => Store(TouchKey, value ? 1 : 0);
    }

    // ---- Graphics: a level of Project Settings -> Quality ------

    public static string[] GraphicsNames => QualitySettings.names;   // Low, Medium, High

    public static int Graphics
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(GraphicsKey, QualitySettings.GetQualityLevel()), 0, GraphicsNames.Length - 1);
        set
        {
            PlayerPrefs.SetInt(GraphicsKey, value);
            ApplyGraphics();
            Store(GraphicsKey, value);
        }
    }

    // ---- Volume of everything, 0..VolumeSteps ------------------

    public static int Volume
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(VolumeKey, VolumeSteps), 0, VolumeSteps);
        set
        {
            int steps = Mathf.Clamp(value, 0, VolumeSteps);
            AudioListener.volume = steps / (float)VolumeSteps;
            Store(VolumeKey, steps);
        }
    }

    // ---- Help on the screen -----------------------------------

    public static bool Map
    {
        get => PlayerPrefs.GetInt(MapKey, 1) == 1;
        set => Store(MapKey, value ? 1 : 0);
    }

    public static bool GoalArrow
    {
        get => PlayerPrefs.GetInt(GoalArrowKey, 0) == 1;   // off unless the player wants it
        set => Store(GoalArrowKey, value ? 1 : 0);
    }

    // The line along which an enemy archer is going to shoot. AimLine asks every frame.
    private static int aimLine = -1;   // -1 = not read yet
    public static bool AimLine
    {
        get
        {
            if (aimLine < 0) aimLine = PlayerPrefs.GetInt(AimLineKey, 1);
            return aimLine == 1;
        }
        set
        {
            aimLine = value ? 1 : 0;
            Store(AimLineKey, aimLine);
        }
    }

    // -----------------------------------------------------------

    private static void Store(string key, int value)
    {
        PlayerPrefs.SetInt(key, value);
        PlayerPrefs.Save();
        GameEvents.SettingsChanged();
    }

    // Before the first scene, whichever scene that is.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyAtStart()
    {
#if UNITY_EDITOR
        // In the editor a quality change would stay in the project after Play.
        int before = QualitySettings.GetQualityLevel();
        Application.quitting += () => QualitySettings.SetQualityLevel(before, true);
#endif
        if (Application.isMobilePlatform) Application.targetFrameRate = 60;   // Unity's default on phones is 30
        AudioListener.volume = Volume / (float)VolumeSteps;
        ApplyGraphics();
        SceneManager.sceneLoaded += (scene, mode) => ApplyToCamera();   // every scene has its own camera
    }

    private static void ApplyGraphics()
    {
        if (Graphics != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(Graphics, true);
        ApplyToCamera();
    }

    // The lowest level also drops the post-processing (bloom).
    private static void ApplyToCamera()
    {
        Camera cam = Camera.main;
        if (cam != null) cam.GetUniversalAdditionalCameraData().renderPostProcessing = Graphics > 0;
    }
}
