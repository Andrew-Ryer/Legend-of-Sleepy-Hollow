using UnityEngine;
using UnityEngine.SceneManagement;

public static class Loader
{
    const string LoadingSceneName = "LoadingScene";

    static string _targetSceneName;

    public static bool CanLoad(string targetSceneName)
    {
        if (string.IsNullOrWhiteSpace(targetSceneName))
        {
            Debug.LogError("Cannot load a scene when the target scene name is empty.");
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

        _targetSceneName = targetSceneName;
        SceneManager.LoadScene(LoadingSceneName, LoadSceneMode.Single);
    }

    public static void LoaderCallback()
    {
        if (string.IsNullOrWhiteSpace(_targetSceneName))
        {
            Debug.LogError("LoadingScene was opened without a target scene. Use Loader.Load(sceneName).");
            return;
        }

        SceneManager.LoadScene(_targetSceneName, LoadSceneMode.Single);
        _targetSceneName = null;
    }
}
