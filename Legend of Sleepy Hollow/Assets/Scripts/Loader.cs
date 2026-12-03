using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Loader
{
    const string LoadingSceneName = "LoadingScene";

    static string _targetSceneName;
    static bool _loading;

    public static string TargetSceneName => _targetSceneName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        _targetSceneName = null;
        _loading = false;
    }

    public static bool CanLoad(string targetSceneName)
    {
        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogError("Cannot load a scene when the target scene name is empty.");
            return false;
        }

        if (targetSceneName == LoadingSceneName)
        {
            Debug.LogError($"'{LoadingSceneName}' is a transition scene and cannot be a load target.");
            return false;
        }

        if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
        {
            Debug.LogError($"Target scene '{targetSceneName}' is missing from the Scene List.");
            return false;
        }

        if (!Application.CanStreamedLevelBeLoaded(LoadingSceneName))
        {
            Debug.LogError($"Loading scene '{LoadingSceneName}' is missing from the Scene List.");
            return false;
        }

        return true;
    }

    public static void Load(string targetSceneName)
    {
        if (!CanLoad(targetSceneName)) return;
        if (_loading)
        {
            Debug.LogWarning($"A scene transition to '{_targetSceneName}' is already in progress.");
            return;
        }

        _loading = true;
        _targetSceneName = targetSceneName;
        AsyncOperation operation = SceneManager.LoadSceneAsync(LoadingSceneName, LoadSceneMode.Single);
        if (operation == null)
        {
            _loading = false;
            _targetSceneName = null;
            Debug.LogError($"Could not start loading scene '{LoadingSceneName}'.");
        }
    }

    public static IEnumerator LoaderCallback(Action<float> reportProgress)
    {
        if (string.IsNullOrWhiteSpace(_targetSceneName))
        {
            Debug.LogError("LoadingScene was opened without a target scene. Use Loader.Load(sceneName).");
            _loading = false;
            yield break;
        }

        AsyncOperation operation = SceneManager.LoadSceneAsync(_targetSceneName, LoadSceneMode.Single);
        if (operation == null)
        {
            Debug.LogError($"Could not start loading scene '{_targetSceneName}'.");
            _loading = false;
            _targetSceneName = null;
            yield break;
        }

        operation.allowSceneActivation = false;
        while (operation.progress < 0.9f)
        {
            reportProgress?.Invoke(Mathf.Clamp01(operation.progress / 0.9f));
            yield return null;
        }

        reportProgress?.Invoke(1f);
        yield return null;
        operation.completed += HandleTargetLoadCompleted;
        operation.allowSceneActivation = true;
        while (!operation.isDone) yield return null;

        HandleTargetLoadCompleted(operation);
    }

    static void HandleTargetLoadCompleted(AsyncOperation operation)
    {
        _loading = false;
        _targetSceneName = null;
    }
}
