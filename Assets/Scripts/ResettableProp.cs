using UnityEngine;

public class ResettableProp : MonoBehaviour
{
    private Vector3 startingPosition;
    private Quaternion startingRotation;

    void Awake()
    {
        startingPosition = transform.position;
        startingRotation = transform.rotation;
    }

    public void ResetProp()
    {
        transform.position = startingPosition;
        transform.rotation = startingRotation;
    }
}
