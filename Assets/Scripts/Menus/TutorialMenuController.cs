using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class TutorialMenuController : MonoBehaviour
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
            if (Input.GetKeyDown(KeyCode.Escape) ||
                (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame))
            {
                isInTutorial = false;
                tutorialScreen.SetActive(false);
                if (EventSystem.current)
                {
                    EventSystem.current.SetSelectedGameObject(gameObject);
                }
            }
        }
    }
}
