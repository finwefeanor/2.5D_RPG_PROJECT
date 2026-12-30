// ============================================================
//  MainMenu.cs  -  Assets/Scripts/
//  On the MainMenu prefab, which is the whole MainMenu scene
//  (first scene in the build): camera, EventSystem, music, menus.
//
//  Background picture, title and the buttons. Continue is only
//  there with a save. New Game with a save asks once more,
//  because it deletes the save. The class picker opens in the
//  game scene, as before.
//  Settings and How to play are the same screens as in the game.
//  Builds its own UI; picture, title and scene are fields.
// ============================================================
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    public const string SceneName = "MainMenu";   // PauseMenu goes back to it

    [Tooltip("Scene that New Game loads. Continue goes to the scene of the save. It must be in the build (File -> Build Profiles).")]
    [SerializeField] private string gameScene = "Scene_Level1";

    [SerializeField] private string title = "2.5D ARPG";

    [Tooltip("Fills the screen, the sides are cut off on narrow screens.")]
    [SerializeField] private Sprite background;

    private Transform column;
    private Text newGameLabel;
    private bool askedAgain;
    private int rows;

    void Start()
    {
        Time.timeScale = 1f;   // left from a paused game
        BuildUI();
    }

    // -----------------------------------------------------------

    // Back to the scene of the save; the Game Scene if it is not in this build (any more).
    private void Continue()
    {
        string saved = SaveSystem.SavedScene;
        LoadGame(saved != "" && Application.CanStreamedLevelBeLoaded(saved) ? saved : gameScene);
    }

    private void NewGame()
    {
        //if (SaveSystem.HasProgress() && !askedAgain)
        //{
        //    askedAgain = true;
        //    //newGameLabel.text = "Delete old save?";
        //    return;
        //}
        SaveSystem.ClearSave();
        LoadGame(gameScene);
    }

    private void LoadGame(string scene)
    {
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogError($"MainMenu: scene '{scene}' is not in the build. Add it in File -> Build Profiles, " +
                           "or change Game Scene on the MainMenu prefab.", this);
            return;
        }
        SceneManager.LoadScene(scene);
    }

    private void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // -----------------------------------------------------------

    private void BuildUI()
    {
        Transform canvas = MenuUI.Canvas(transform, "MainMenuCanvas", 0);

        if (background != null)
        {
            Image picture = MenuUI.Image(canvas, "Background", Color.white, Vector2.zero, Vector2.one);
            picture.sprite = background;
            var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = background.rect.width / background.rect.height;
        }

        bool portrait = Screen.height > Screen.width;
        column = MenuUI.Image(canvas, "Column", new Color(0.03f, 0.02f, 0.05f, 0.72f),
                              portrait ? new Vector2(0.08f, 0.10f) : Vector2.zero,
                              portrait ? new Vector2(0.92f, 0.74f) : new Vector2(0.34f, 1f)).transform;

        MenuUI.Text(column, "Title", title, 84, FontStyle.Bold, MenuUI.Gold, TextAnchor.MiddleCenter,
                    new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.94f));

        if (SaveSystem.HasProgress()) AddButton("Continue\n<size=22>" + SaveSystem.Summary() + "</size>", Continue);
        newGameLabel = AddButton("New Game", NewGame);
        AddButton("How to play", GameEvents.ControlsHelpRequested);
        AddButton("Settings", GameEvents.SettingsRequested);
        if (Application.platform != RuntimePlatform.WebGLPlayer) AddButton("Quit", Quit);   // a browser tab can't quit

        MenuUI.Text(column, "Credits", "v" + Application.version + "  -  Art: KayKit by Kay Lousberg", 20, FontStyle.Normal, new Color(1f, 1f, 1f, 0.5f),
                    TextAnchor.LowerCenter, new Vector2(0.06f, 0.02f), new Vector2(0.94f, 0.07f));
    }

    private Text AddButton(string label, UnityAction onClick)
    {
        float top = 0.72f - rows * 0.125f;
        rows++;
        Button button = MenuUI.Button(column, label, label, 36, onClick, new Vector2(0.14f, top - 0.105f), new Vector2(0.86f, top));
        return button.GetComponentInChildren<Text>();
    }
}
