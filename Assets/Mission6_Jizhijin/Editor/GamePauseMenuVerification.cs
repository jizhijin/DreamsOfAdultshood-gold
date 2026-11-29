using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Exercise the shared menu against the actual six mission scenes and crossword UI.
[InitializeOnLoad]
public static class GamePauseMenuVerification
{
    const string Flag = "Gold.PauseVerification";
    const string Report = "docs/GamePauseMenu-verification.txt";
    static readonly List<string> results = new List<string>();
    static readonly List<string> errors = new List<string>();
    static Keyboard keyboard;
    static int step, sceneIndex;
    static double next, deadline;
    static float previousScale, pausedTime, planLeft, elapsed, nightCycle;
    static bool previousCursorVisible, background;
    static CursorLockMode previousLock;
    static Dictionary<Transform, Vector3> positions;

    static GamePauseMenuVerification()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += Changed;
        InputSystem.onBeforeUpdate += EnsureKeyboard;
        Application.logMessageReceived += (message, trace, type) =>
        {
            if (SessionState.GetBool(Flag, false) && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert))
                errors.Add(message + "\n" + trace);
        };
    }

    public static void Run()
    {
        SessionState.SetBool(Flag + ".launch", true);
        next = EditorApplication.timeSinceStartup + 3;
    }

    static void EnsureKeyboard()
    {
        if (!Application.isPlaying || !SessionState.GetBool(Flag, false) || Keyboard.current != null) return;
        keyboard = InputSystem.AddDevice<Keyboard>();
        keyboard.MakeCurrent();
        SessionState.SetInt(Flag + ".keyboard", keyboard.deviceId);
    }

    static void Changed(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Flag, false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            step = 0;
            sceneIndex = 1;
            deadline = EditorApplication.timeSinceStartup + 150;
            next = EditorApplication.timeSinceStartup + 1;
            background = Application.runInBackground;
            Application.runInBackground = true;
            SessionState.SetInt(Flag + ".inputBackground", (int)InputSystem.settings.backgroundBehavior);
            SessionState.SetInt(Flag + ".editorInput", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            EnsureKeyboard();
            keyboard = Keyboard.current;
        }
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.SetBool(Flag, false);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Flag + ".previous", ""));
            var device = InputSystem.GetDeviceById(SessionState.GetInt(Flag + ".keyboard", -1));
            if (device != null) InputSystem.RemoveDevice(device);
            InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)SessionState.GetInt(Flag + ".inputBackground", 0);
            InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt(Flag + ".editorInput", 0);
            EditorApplication.delayCall += () => EditorApplication.Exit(File.ReadAllText(Report).Contains("FAIL:") ? 1 : 0);
        }
    }

    static GamePauseMenu Menu => UnityEngine.Object.FindFirstObjectByType<GamePauseMenu>();
    static Mission6_Campaign_Jizhijin Campaign => UnityEngine.Object.FindFirstObjectByType<Mission6_Campaign_Jizhijin>();
    static Button Button(string name) => Menu.Panel.transform.Find(name).GetComponent<Button>();
    static void SendKeys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    static void Advance(int state, double delay = .2) { step = state; next = EditorApplication.timeSinceStartup + delay; }
    static void Save() => File.WriteAllLines(Report, results.Concat(errors.Select(e => "RUNTIME ERROR: " + e)));
    static void Check(bool ok, string text)
    {
        results.Add((ok ? "PASS: " : "FAIL: ") + SceneManager.GetActiveScene().name + " / " + text);
        Save();
        if (!ok) throw new Exception(text);
    }

    static void Finish()
    {
        results.Add(errors.Count == 0 ? "PASS: no runtime errors" : "FAIL: runtime errors captured");
        Save();
        step = 100;
        Menu.Resume();
        Time.timeScale = 1;
        Application.runInBackground = background;
        EditorApplication.ExitPlaymode();
    }

    static void Tick()
    {
        if (SessionState.GetBool(Flag + ".launch", false) && EditorApplication.timeSinceStartup >= next && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
        {
            SessionState.SetBool(Flag + ".launch", false);
            SessionState.SetBool(Flag, true);
            SessionState.SetString(Flag + ".previous", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(EditorBuildSettings.scenes.First(s => s.enabled).path);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || step == 100 || EditorApplication.timeSinceStartup < next) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Pause verification timed out");
            switch (step)
            {
                case 0:
                    Check(Menu != null && SceneManager.GetActiveScene().name == "MainMenu", "persistent menu installed");
                    SendKeys(Key.Escape); Advance(1); break;
                case 1:
                    Check(!GamePauseMenu.IsPaused && !Menu.Panel.activeSelf, "Escape is ignored on the main menu");
                    SendKeys(); Advance(2); break;
                case 2:
                    Time.timeScale = 1;
                    SceneManager.LoadScene(sceneIndex);
                    Advance(3, 1.2); break;
                case 3:
                    Check(SceneManager.GetActiveScene().path == EditorBuildSettings.scenes.Where(scene => scene.enabled).ElementAt(sceneIndex).path, "the intended mission scene is active");
                    Check(UnityEngine.EventSystems.EventSystem.current != null, "UI event system is available for the pause buttons");
                    previousScale = Time.timeScale;
                    previousLock = Cursor.lockState;
                    previousCursorVisible = Cursor.visible;
                    SendKeys(Key.Escape); Advance(4); break;
                case 4:
                    Check(GamePauseMenu.IsPaused && Menu.Panel.activeInHierarchy && Time.timeScale == 0 && AudioListener.pause, "Escape freezes the game and shows pause UI");
                    Check(Cursor.lockState == CursorLockMode.None && Cursor.visible, "pause releases the pointer");
                    Check(Button("Resume").interactable && Button("MainMenu").interactable, "both navigation buttons are available before completion");
                    pausedTime = Time.time;
                    planLeft = Campaign != null ? Campaign.PlanLeft : 0;
                    elapsed = Campaign != null ? Campaign.Elapsed : 0;
                    positions = UnityEngine.Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None).Select(b => b.transform)
                        .Concat(UnityEngine.Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None).Select(a => a.transform)).Distinct().ToDictionary(t => t, t => t.position);
                    SendKeys(Key.W, Key.Tab, Key.Digit2, Key.E);
                    Advance(5, .8); break;
                case 5:
                    Check(Mathf.Approximately(Time.time, pausedTime) && positions.All(pair => pair.Key == null || Vector3.Distance(pair.Key.position, pair.Value) < .001f), "scaled clock, physics and enemies stay frozen");
                    Check(Campaign == null || (Mathf.Approximately(Campaign.PlanLeft, planLeft) && Mathf.Approximately(Campaign.Elapsed, elapsed) && Campaign.CurrentLevel.stageNumber == 1), "pause blocks gameplay input and the unscaled scoring timer");
                    SendKeys(); Advance(6); break;
                case 6:
                    SendKeys(Key.Escape); Advance(7); break;
                case 7:
                    Check(!GamePauseMenu.IsPaused && !Menu.Panel.activeSelf && Mathf.Approximately(Time.timeScale, previousScale) && !AudioListener.pause, "second Escape restores the previous time state");
                    Check(Application.isBatchMode || (Cursor.lockState == previousLock && Cursor.visible == previousCursorVisible), "resume preserves the original pointer mode");
                    SendKeys();
                    Menu.Pause();
                    Button("Resume").onClick.Invoke();
                    Check(!GamePauseMenu.IsPaused && Mathf.Approximately(Time.timeScale, previousScale), "RESUME GAME button resumes the mission");
                    Advance(sceneIndex == 1 ? 20 : 30); break;
                case 20:
                    Campaign.GoToSecondLevel();
                    Campaign.BeginExploration();
                    Check(Campaign.photo.TryUsePhoto(), "photo opens before pausing");
                    Menu.Pause();
                    elapsed = Campaign.Elapsed;
                    nightCycle = Campaign.night.CycleTime;
                    positions = Campaign.enemies.ToDictionary(enemy => enemy.transform, enemy => enemy.transform.position);
                    Advance(21, 5.5); break;
                case 21:
                    Check(Campaign.photo.IsVisible && Mathf.Approximately(Campaign.Elapsed, elapsed), "five-second photo and scoring timer survive a longer pause");
                    Check(Mathf.Approximately(Campaign.night.CycleTime, nightCycle) && positions.All(pair => Vector3.Distance(pair.Key.position, pair.Value) < .001f), "second-stage night cycle and enemy patrols stay frozen");
                    Menu.Resume();
                    Advance(22, .35); break;
                case 22:
                    Check(Campaign.photo.IsVisible, "resuming preserves remaining photo time");
                    Campaign.photo.Close();
                    Campaign.OpenPuzzle(Campaign.CurrentLevel);
                    Advance(23); break;
                case 23:
                    Check(Campaign.PuzzleOpen && Time.timeScale == 0, "answer panel is already paused independently");
                    Menu.Pause();
                    elapsed = Campaign.Elapsed;
                    Advance(24, .6); break;
                case 24:
                    Check(Mathf.Approximately(Campaign.Elapsed, elapsed), "global pause freezes answer-time scoring");
                    Button("Resume").onClick.Invoke();
                    Check(Campaign.PuzzleOpen && Time.timeScale == 0 && !GamePauseMenu.IsPaused, "resume restores the answer panel without starting the maze");
                    Advance(30); break;
                case 30:
                    Menu.Pause();
                    Button("MainMenu").onClick.Invoke();
                    Advance(31, .7); break;
                case 31:
                    Check(SceneManager.GetActiveScene().name == "MainMenu" && !GamePauseMenu.IsPaused && !Menu.Panel.activeSelf && Time.timeScale == 0 && !AudioListener.pause, "MAIN MENU exits an unfinished mission and restores menu state");
                    if (++sceneIndex < EditorBuildSettings.scenes.Count(scene => scene.enabled)) Advance(2);
                    else Finish();
                    break;
            }
        }
        catch (Exception exception)
        {
            results.Add("FAIL: " + exception);
            Finish();
        }
    }
}
