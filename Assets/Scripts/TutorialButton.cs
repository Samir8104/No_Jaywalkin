using UnityEngine;
using UnityEngine.UI;

public class TutorialButton : MonoBehaviour
{
    private bool isInTutorial = false;
    [SerializeField] GameObject tutorialScreen;

    public void onButtonClick()
    {
        Debug.Log("Button clicked!");
        isInTutorial = true;
        tutorialScreen.SetActive(true);
    }

    private void Update()
    {
        if (isInTutorial)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                isInTutorial = false;
                tutorialScreen.SetActive(false);
            }
        }
    }
}
