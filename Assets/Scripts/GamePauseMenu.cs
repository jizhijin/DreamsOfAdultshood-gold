using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-10000)]
public sealed class GamePauseMenu : MonoBehaviour
{
    public static bool IsPaused { get; private set; }
    public static float UnpausedDeltaTime => IsPaused ? 0 : Time.unscaledDeltaTime;
    public GameObject Panel { get; private set; }

    static GamePauseMenu instance;
    float previousTimeScale;
    bool previousAudioPause;
    bool previousCursorVisible;
    CursorLockMode previousCursorLock;
    GameObject previousSelection;
    Button resumeButton;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        instance = null;
        IsPaused = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        new GameObject("GamePauseMenu").AddComponent<GamePauseMenu>();
    }

    void Awake()
    {
        instance = this;
        DontDestroyOnLoad(gameObject);
        CreateMenu();
        SceneManager.sceneLoaded += SceneLoaded;
    }

    void Update()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu" || Keyboard.current == null) return;
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (IsPaused) Resume();
            else Pause();
        }
    }

    public void Pause()
    {
        if (IsPaused || SceneManager.GetActiveScene().name == "MainMenu") return;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        IsPaused = true;
        Time.timeScale = 0;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Panel.SetActive(true);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        if (Panel != null) Panel.SetActive(false);
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy ? previousSelection : null);
    }

    public void ReturnToMenu()
    {
        Resume();
        var campaign = FindFirstObjectByType<Mission6_Campaign_Jizhijin>();
        if (campaign != null)
        {
            campaign.ReturnToMenu();
            return;
        }
        Time.timeScale = 1;
        AudioListener.pause = false;
        SceneManager.LoadScene("MainMenu");
    }

    void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Resume();
        // Some missions use only world interactions and have no UI event system.
        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("PauseEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        if (scene.name == "MainMenu")
        {
            Time.timeScale = 1;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public static IEnumerator WaitUnpaused(float seconds)
    {
        float elapsed = 0;
        while (elapsed < seconds)
        {
            yield return null;
            elapsed += UnpausedDeltaTime;
        }
    }

    void CreateMenu()
    {
        var canvasObject = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        Panel = new GameObject("PausePanel", typeof(RectTransform), typeof(Image));
        var background = Panel.GetComponent<RectTransform>();
        background.SetParent(canvasObject.transform, false);
        background.anchorMin = Vector2.zero;
        background.anchorMax = Vector2.one;
        background.offsetMin = background.offsetMax = Vector2.zero;
        Panel.GetComponent<Image>().color = new Color(.015f, .035f, .045f, .9f);
        Label("PAUSED", 52, new Vector2(0, 132), new Vector2(650, 76));
        resumeButton = CreateButton("Resume", "RESUME GAME", new Vector2(0, 18), Resume);
        CreateButton("MainMenu", "MAIN MENU", new Vector2(0, -64), ReturnToMenu);
        Label("ESC TO RESUME", 18, new Vector2(0, -152), new Vector2(650, 34));
        Panel.SetActive(false);
    }

    Button CreateButton(string name, string text, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var element = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = element.GetComponent<RectTransform>();
        rect.SetParent(Panel.transform, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(350, 62);
        var image = element.GetComponent<Image>();
        image.color = new Color(.1f, .37f, .43f);
        var button = element.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        var label = Label(text, 25, Vector2.zero, rect.sizeDelta);
        label.transform.SetParent(element.transform, false);
        return button;
    }

    TextMeshProUGUI Label(string text, float size, Vector2 position, Vector2 dimensions)
    {
        var label = new GameObject(text, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(Panel.transform, false);
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = dimensions;
        return label;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        if (instance != this) return;
        Resume();
        instance = null;
    }
}
