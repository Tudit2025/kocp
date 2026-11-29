using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kocp.Appearance.Samples
{
    // Retained scene files remain valid bookmarks, while Play has one shared demo.
    [DefaultExecutionOrder(-10000)]
    public sealed class LegacyDemoRedirect:MonoBehaviour
    {
        void Start(){SceneManager.LoadScene("Assets/Scenes/CharacterDemo.unity",LoadSceneMode.Single);}
    }
}
