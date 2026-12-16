using System.Collections;
using UnityEngine;
using TMPro;

public class TutorialManager : MonoBehaviour
{
    [System.Serializable]
    public class Step
    {
        [TextArea(2, 4)] public string message;
        [Tooltip("Passe à l'étape suivante dès que le joueur s'est déplacé")]
        public bool completeOnMove = false;
        [Tooltip("Si décoché (et pas completeOnMove), passe à la suite tout seul après 'duration'")]
        public bool waitForSignal = true;
        public float duration = 5f;
    }

    [Header("Étapes (dans l'ordre)")]
    [SerializeField] private Step[] steps;

    [Header("Interface")]
    [SerializeField] private GameObject panel;   // l'objet Canvas (World Space)
    [SerializeField] private TMP_Text text;
    [SerializeField] private Transform head;     // la Main Camera du joueur

    [Header("Position du panneau")]
    [SerializeField] private float distance = 1.5f;
    [SerializeField] private float heightOffset = -0.1f;
    [SerializeField] private float followSpeed = 3f;

    [Header("Réglages")]
    [SerializeField] private float startDelay = 2f;
    [SerializeField] private float pauseBetweenSteps = 0.6f;
    [SerializeField] private float moveDistance = 1.5f;

    private int current = -1;
    private Vector3 stepStartPos;
    private Coroutine hideRoutine;

    private void Start()
    {
        panel.SetActive(false);
        StartCoroutine(BeginAfterDelay());
    }

    private IEnumerator BeginAfterDelay()
    {
        yield return new WaitForSeconds(startDelay);
        ShowStep(0);
    }

    private void Update()
    {
        if (!panel.activeSelf) return;

        FollowHead();

        // Étape "déplace-toi" : on mesure la distance parcourue (à plat)
        if (current >= 0 && current < steps.Length && steps[current].completeOnMove)
        {
            Vector3 a = head.position; a.y = 0f;
            Vector3 b = stepStartPos; b.y = 0f;
            if (Vector3.Distance(a, b) > moveDistance)
                CompleteStep(current);
        }
    }

    private void FollowHead()
    {
        Vector3 fwd = head.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = head.forward;
        fwd.Normalize();

        Vector3 targetPos = head.position + fwd * distance + Vector3.up * heightOffset;
        panel.transform.position = Vector3.Lerp(panel.transform.position, targetPos, followSpeed * Time.deltaTime);

        Vector3 away = panel.transform.position - head.position;
        if (away.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(away);
            panel.transform.rotation = Quaternion.Slerp(panel.transform.rotation, targetRot, followSpeed * Time.deltaTime);
        }
    }

    private void SnapToHead()
    {
        Vector3 fwd = head.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = head.forward;
        fwd.Normalize();

        panel.transform.position = head.position + fwd * distance + Vector3.up * heightOffset;
        panel.transform.rotation = Quaternion.LookRotation(panel.transform.position - head.position);
    }

    private void ShowStep(int i)
    {
        current = i;

        if (i >= steps.Length)
        {
            panel.SetActive(false);
            return;
        }

        text.text = steps[i].message;
        stepStartPos = head.position;
        SnapToHead();
        panel.SetActive(true);

        if (!steps[i].waitForSignal && !steps[i].completeOnMove)
            StartCoroutine(AutoAdvance(i, steps[i].duration));
    }

    private IEnumerator AutoAdvance(int i, float delay)
    {
        yield return new WaitForSeconds(delay);
        CompleteStep(i);
    }

    // À appeler depuis les événements (grab, socket...) avec le numéro de l'étape à valider.
    // Ne fait rien si le joueur n'est pas sur cette étape : pas de risque de sauter des étapes.
    public void CompleteStep(int index)
    {
        if (index != current) return;
        StartCoroutine(GoToNext(index + 1));
    }

    private IEnumerator GoToNext(int next)
    {
        current = -1;
        panel.SetActive(false);
        yield return new WaitForSeconds(pauseBetweenSteps);
        ShowStep(next);
    }

    // Affiche un message ponctuel (par exemple après l'ouverture de la porte)
    public void ShowMessage(string message, float seconds = 4f)
    {
        if (hideRoutine != null) StopCoroutine(hideRoutine);
        current = -1;
        text.text = message;
        SnapToHead();
        panel.SetActive(true);
        hideRoutine = StartCoroutine(HideAfter(seconds));
    }

    private IEnumerator HideAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        panel.SetActive(false);
    }
}