using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class FuseBoxVR : MonoBehaviour
{
    [Header("Réglages")]
    [SerializeField] private int fusesRequired = 4;

    [Header("Lumières à allumer (sans la lampe du joueur)")]
    [SerializeField] private Light[] lights;
    [SerializeField] private bool controlAmbientLight = true;
    [SerializeField] private bool restoreAmbientAfter = true;

    [Header("Effet vieilles lampes")]
    [SerializeField] private float maxStartDelay = 1.5f;     // chaque lampe démarre à un moment différent
    [SerializeField] private int minFlickers = 3;
    [SerializeField] private int maxFlickers = 8;
    [SerializeField] private float warmUpDuration = 2f;       // montée progressive en puissance
    [Range(0f, 1f)]
    [SerializeField] private float unstableChance = 0.3f;     // part des lampes qui re-clignotent de temps en temps

    [Header("Son (optionnel)")]
    [SerializeField] private AudioSource buzzSound;

    [Header("Porte")]
    [SerializeField] private Transform door;
    [SerializeField] private Vector3 openRotation = new Vector3(0f, 90f, 0f);
    [SerializeField] private float openDuration = 1.5f;

    private int fusesInserted = 0;
    private bool activated = false;
    private int pending = 0;

    private float[] baseIntensities;
    private float baseAmbientIntensity;
    private float baseReflectionIntensity;
    private Color baseAmbientColor;

    private void Awake()
    {
        baseIntensities = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null)
                baseIntensities[i] = lights[i].intensity;
        }

        baseAmbientIntensity = RenderSettings.ambientIntensity;
        baseReflectionIntensity = RenderSettings.reflectionIntensity;
        baseAmbientColor = RenderSettings.ambientLight;
    }

    private void Start()
    {
        foreach (Light l in lights)
            SetIntensity(l, 0f);

        if (controlAmbientLight)
        {
            RenderSettings.ambientIntensity = 0f;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.ambientLight = Color.black;
            DynamicGI.UpdateEnvironment();
        }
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
        StartCoroutine(PowerOnSequence());
    }

    private IEnumerator PowerOnSequence()
    {
        if (buzzSound != null)
            buzzSound.Play();

        // Chaque lampe a sa propre séquence d'allumage
        pending = 0;
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] == null) continue;
            pending++;
            StartCoroutine(LightWarmUp(i, Random.value < unstableChance));
        }

        // On attend que toutes les lampes soient stabilisées
        yield return new WaitUntil(() => pending == 0);

        if (controlAmbientLight && restoreAmbientAfter)
        {
            RenderSettings.ambientIntensity = baseAmbientIntensity;
            RenderSettings.reflectionIntensity = baseReflectionIntensity;
            RenderSettings.ambientLight = baseAmbientColor;
            DynamicGI.UpdateEnvironment();
        }

        if (door != null)
            yield return StartCoroutine(OpenDoor());
    }

    private IEnumerator LightWarmUp(int index, bool unstable)
    {
        Light l = lights[index];
        float target = baseIntensities[index];

        // 1. Délai aléatoire : les lampes ne démarrent pas ensemble
        yield return new WaitForSeconds(Random.Range(0f, maxStartDelay));

        // 2. Étincelles : la lampe tente de s'allumer, faiblement et brièvement
        int flickers = Random.Range(minFlickers, maxFlickers + 1);
        for (int i = 0; i < flickers; i++)
        {
            float p = (float)i / flickers;

            SetIntensity(l, target * Random.Range(0.3f, 0.9f));
            yield return new WaitForSeconds(Random.Range(0.02f, 0.12f) * (1f + p * 2f));

            SetIntensity(l, 0f);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.4f) * (1f - p * 0.5f));
        }

        // 3. Montée en puissance progressive, avec un léger tremblement
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / warmUpDuration;
            float level = Mathf.Lerp(0.15f, 1f, t * t);
            float shake = Mathf.Lerp(Random.Range(0.75f, 1f), 1f, t);
            SetIntensity(l, target * level * shake);
            yield return null;
        }

        // 4. Lumière stable
        SetIntensity(l, target);
        pending--;

        // 5. Certaines lampes restent instables et re-clignotent de temps en temps
        if (unstable)
        {
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(4f, 12f));

                int n = Random.Range(1, 4);
                for (int i = 0; i < n; i++)
                {
                    SetIntensity(l, target * Random.Range(0f, 0.4f));
                    yield return new WaitForSeconds(Random.Range(0.03f, 0.12f));
                    SetIntensity(l, target);
                    yield return new WaitForSeconds(Random.Range(0.03f, 0.15f));
                }
            }
        }
    }

    private void SetIntensity(Light l, float value)
    {
        if (l == null) return;
        l.intensity = value;
        l.enabled = value > 0.001f;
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
