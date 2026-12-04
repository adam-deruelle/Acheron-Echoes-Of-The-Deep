using System.Collections;
using UnityEngine;

public class FuseBoxVR : MonoBehaviour
{
    [Header("Réglages")]
    [SerializeField] private int fusesRequired = 4;

    [Header("Lumières à allumer")]
    [SerializeField] private Light[] lights;

    [Header("Porte")]
    [SerializeField] private Transform door;
    [SerializeField] private Vector3 openRotation = new Vector3(0f, 90f, 0f);
    [SerializeField] private float openDuration = 1.5f;

    private int fusesInserted = 0;
    private bool activated = false;

    private void Start()
    {
        foreach (Light l in lights)
            l.enabled = false;
    }

    // À brancher sur "Select Entered" de chaque socket
    public void AddFuse()
    {
        if (activated) return;

        fusesInserted++;
        Debug.Log($"Fusibles : {fusesInserted}/{fusesRequired}");

        if (fusesInserted >= fusesRequired)
            Activate();
    }

    // À brancher sur "Select Exited" de chaque socket
    public void RemoveFuse()
    {
        if (activated) return;
        fusesInserted = Mathf.Max(0, fusesInserted - 1);
    }

    private void Activate()
    {
        activated = true;

        foreach (Light l in lights)
            l.enabled = true;

        if (door != null)
            StartCoroutine(OpenDoor());
    }

    private IEnumerator OpenDoor()
    {
        Quaternion start = door.localRotation;
        Quaternion end = start * Quaternion.Euler(openRotation);
        float t = 0f;

        while (t < 1f)
        {
            t += Time.deltaTime / openDuration;
            door.localRotation = Quaternion.Slerp(start, end, t);
            yield return null;
        }
    }
}
