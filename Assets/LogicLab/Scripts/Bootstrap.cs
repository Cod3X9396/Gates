using UnityEngine;

namespace LogicLab
{
    /// <summary>
    /// Starts the game automatically when you press Play, in any scene.
    /// That's why the project doesn't need any special scene setup.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
#if UNITY_2023_1_OR_NEWER
            if (Object.FindAnyObjectByType<GameManager>() != null) return;
#else
            if (Object.FindObjectOfType<GameManager>() != null) return;
#endif
            new GameObject("LogicLab").AddComponent<GameManager>();
        }
    }
}
