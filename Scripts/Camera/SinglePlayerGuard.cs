// Single Player Guard (2026-12-02 Claude, Sean: "only 1 person can ever have the player tag at any one time in a scene").
// PlayerFocus.EnforceSinglePlayer() already runs twice a second from the Game Camera. This makes sure it also runs in scenes
// without a Game Camera, and right after every scene load (before anyone can see two players). Created automatically, nothing to add.
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ParadiZe.CameraSystem
{
    public class SinglePlayerGuard : MonoBehaviour
    {
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("[Single Player Guard]") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            go.AddComponent<SinglePlayerGuard>();
            PlayerFocus.EnforceSinglePlayer();
            SceneManager.sceneLoaded += (s, m) => PlayerFocus.EnforceSinglePlayer();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            var cam = GameCamera.FindAnyObjectByType<GameCamera>();
            if (cam == null || !cam.isActiveAndEnabled) PlayerFocus.EnforceSinglePlayer();   // the Game Camera does it itself when present
        }
    }
}
