using System.Collections;
using TMPro;
using UnityEngine;

public class LoaderCallback : MonoBehaviour
{
    [SerializeField] TMP_Text _loadingText;

    IEnumerator Start()
    {
        yield return null;
        yield return Loader.LoaderCallback(progress =>
        {
            if (_loadingText != null)
                _loadingText.text = $"LOADING {Loader.TargetSceneName}... {progress:P0}";
        });
    }
}
