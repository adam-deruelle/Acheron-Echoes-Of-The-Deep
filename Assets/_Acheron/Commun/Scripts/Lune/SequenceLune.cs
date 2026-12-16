using System.Collections;
using UnityEngine;

/// <summary>
/// Arrivee sur la Lune : l'ecran reste noir le temps que tout soit charge et stable,
/// puis l'image apparait doucement, et la musique demarre une fois qu'on voit bien tout.
/// </summary>
public class SequenceLune : MonoBehaviour
{
    [Header("Fondu")]
    [Tooltip("Materiau avec le shader Acheron/Fondu")]
    public Material materiauFondu;
    [Tooltip("Temps passe au noir apres le chargement (laisse le casque et les shaders se stabiliser)")]
    public float attenteAuNoir = 1.2f;
    public float dureeApparition = 3.5f;

    [Header("Musique")]
    public AudioSource musique;
    public float volumeMusique = 0.8f;
    [Tooltip("Pause entre la fin du fondu et le debut de la musique")]
    public float delaiMusique = 0.4f;
    public float monteeVolume = 2f;

    FonduEcran fondu;

    void Awake()
    {
        // avant la premiere image : tout noir
        fondu = FonduEcran.Sur(FonduEcran.CameraJoueur(), materiauFondu);
        if (fondu != null) fondu.Regler(1f);
        if (musique != null) { musique.playOnAwake = false; musique.Stop(); }
    }

    IEnumerator Start()
    {
        // quelques images pour que la scene soit vraiment en place
        for (int i = 0; i < 3; i++) yield return null;

        if (musique != null && musique.clip != null && musique.clip.loadState != AudioDataLoadState.Loaded)
        {
            musique.clip.LoadAudioData();
            float limite = Time.realtimeSinceStartup + 5f;
            while (musique.clip.loadState == AudioDataLoadState.Loading && Time.realtimeSinceStartup < limite) yield return null;
        }

        float fin = Time.realtimeSinceStartup + attenteAuNoir;
        while (Time.realtimeSinceStartup < fin) yield return null;

        if (fondu != null) yield return fondu.Fondu(0f, dureeApparition);

        fin = Time.realtimeSinceStartup + delaiMusique;
        while (Time.realtimeSinceStartup < fin) yield return null;

        if (musique != null)
        {
            musique.volume = 0f;
            musique.Play();
            for (float t = 0f; t < monteeVolume; t += Time.unscaledDeltaTime)
            {
                musique.volume = volumeMusique * (t / monteeVolume);
                yield return null;
            }
            musique.volume = volumeMusique;
        }
    }
}
