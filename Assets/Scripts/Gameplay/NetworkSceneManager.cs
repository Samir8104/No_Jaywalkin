using UnityEngine;
using PurrNet;
using PurrNet.Modules;

public class NetworkSceneManager : MonoBehaviour
{
    [SerializeField] NetworkManager networkManager;

    public void LoadGameScene()
    {
        if (!networkManager.isServer)
        {
            return;
        }
        var settings = new PurrSceneSettings
        {
            isPublic = true,
            mode = UnityEngine.SceneManagement.LoadSceneMode.Single
        };

        networkManager.sceneModule.LoadSceneAsync("SampleScene", settings);
    }
}
