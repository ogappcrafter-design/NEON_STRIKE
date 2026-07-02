// Assets/Scripts/Core/SceneLoader.cs
// Neon Strike — SCENE LOADER
// Thin wrapper over SceneManager with an async load + optional progress callback.
// (For networked scene transitions during a match, use NGO's NetworkSceneManager
// instead; this is for menu → game and back.)
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    private static SceneLoader _runner;
    private static SceneLoader Runner
    {
        get
        {
            if (_runner == null)
            {
                var go = new GameObject("SceneLoader");
                DontDestroyOnLoad(go);
                _runner = go.AddComponent<SceneLoader>();
            }
            return _runner;
        }
    }

    public static void Load(string sceneName) => SceneManager.LoadScene(sceneName);

    public static void LoadAsync(string sceneName, Action<float> onProgress = null, Action onDone = null)
        => Runner.StartCoroutine(Runner.LoadRoutine(sceneName, onProgress, onDone));

    private IEnumerator LoadRoutine(string sceneName, Action<float> onProgress, Action onDone)
    {
        var op = SceneManager.LoadSceneAsync(sceneName);
        while (!op.isDone)
        {
            onProgress?.Invoke(Mathf.Clamp01(op.progress / 0.9f));
            yield return null;
        }
        onDone?.Invoke();
    }
}
