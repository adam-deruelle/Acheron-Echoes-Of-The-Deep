using UnityEngine;

/// <summary>Rotation continue (ventilateurs, helices...).</summary>
public class RotationContinue : MonoBehaviour
{
    public Vector3 axe = Vector3.forward;
    public float vitesse = 180f;

    void Update() { transform.Rotate(axe, vitesse * Time.deltaTime, Space.Self); }
}
