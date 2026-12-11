using System.Collections.Generic;
using UnityEngine;

namespace Acheron.Enigmes.Labo
{
    /// <summary>
    /// Balle de 9 mm : projectile qui avance réellement (environ 360 m/s, soumis à la gravité),
    /// testé par lancer de rayon à chaque image pour ne jamais traverser un mur.
    /// À l'impact : trou dans la surface, étincelles, poussière, son, et poussée sur les objets
    /// physiques. Les objets touchés reçoivent aussi le message "QuandToucheParBalle(RaycastHit)".
    /// </summary>
    public class Balle : MonoBehaviour
    {
        private const int MaxTrous = 60;
        private const float DureeVie = 3f;
        private const float ImpulsionImpact = 2.6f;   // N·s (≈ 8 g à 360 m/s, arrondi pour que ce soit visible)

        private static readonly Queue<GameObject> trous = new Queue<GameObject>();
        private static Transform conteneurTrous;

        private Vector3 vitesse;
        private Transform tireur;
        private Material matTrou, matEtincelle, matFumee;
        private float age;

        public static void Tirer(Vector3 origine, Vector3 direction, float vitesseInitiale, Transform tireur,
                                 Material trou, Material etincelle, Material fumee, Material trainee)
        {
            GameObject go = new GameObject("Balle_9mm");
            go.transform.SetPositionAndRotation(origine, Quaternion.LookRotation(direction));
            Balle b = go.AddComponent<Balle>();
            b.vitesse = direction.normalized * vitesseInitiale;
            b.tireur = tireur;
            b.matTrou = trou;
            b.matEtincelle = etincelle;
            b.matFumee = fumee;

            if (trainee != null)
            {
                TrailRenderer tr = go.AddComponent<TrailRenderer>();
                tr.sharedMaterial = trainee;
                tr.time = 0.035f;
                tr.startWidth = 0.003f;
                tr.endWidth = 0f;
                tr.minVertexDistance = 0.05f;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                tr.receiveShadows = false;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            if (age > DureeVie) { Destroy(gameObject); return; }

            Vector3 depart = transform.position;
            vitesse += Physics.gravity * dt;
            Vector3 deplacement = vitesse * dt;
            float distance = deplacement.magnitude;
            if (distance <= 0f) return;

            if (TrouverImpact(depart, deplacement / distance, distance, out RaycastHit hit))
            {
                transform.position = hit.point;
                Impact(hit, vitesse.normalized);
                Destroy(gameObject, 0.04f);   // laisse la traînée finir
                enabled = false;
                return;
            }

            transform.position = depart + deplacement;
            transform.rotation = Quaternion.LookRotation(vitesse);
        }

        private bool TrouverImpact(Vector3 depart, Vector3 dir, float distance, out RaycastHit meilleur)
        {
            meilleur = default;
            RaycastHit[] hits = Physics.RaycastAll(depart, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            float min = float.MaxValue;
            bool trouve = false;
            foreach (RaycastHit h in hits)
            {
                if (h.distance >= min || Ignorer(h.collider)) continue;
                min = h.distance;
                meilleur = h;
                trouve = true;
            }
            return trouve;
        }

        private bool Ignorer(Collider c)
        {
            if (tireur != null && c.transform.IsChildOf(tireur)) return true;   // l'arme elle-même
            if (c is CharacterController) return true;                         // le corps du joueur
            if (c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) return true;
            if (c.GetComponent<Douille>() != null) return true;
            return false;
        }

        private void Impact(RaycastHit hit, Vector3 direction)
        {
            // Poussée sur les objets physiques
            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(direction * ImpulsionImpact, hit.point, ForceMode.Impulse);

            PoserTrou(hit);
            Etincelles(hit.point, hit.normal, direction);
            SonsArme.JouerA(SonsArme.Impact(), hit.point, 0.9f, 0.12f);

            hit.collider.SendMessageUpwards("QuandToucheParBalle", hit, SendMessageOptions.DontRequireReceiver);
        }

        private void PoserTrou(RaycastHit hit)
        {
            if (matTrou == null) return;
            if (conteneurTrous == null) conteneurTrous = new GameObject("Impacts_Balles").transform;
            while (trous.Count >= MaxTrous)
            {
                GameObject vieux = trous.Dequeue();
                if (vieux != null) Destroy(vieux);
            }

            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "Trou_Balle";
            q.transform.position = hit.point + hit.normal * 0.0015f;
            q.transform.rotation = Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float taille = Random.Range(0.022f, 0.032f);
            q.transform.localScale = new Vector3(taille, taille, 1f);
            Renderer rend = q.GetComponent<Renderer>();
            rend.sharedMaterial = matTrou;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Sur un objet mobile, le trou suit l'objet ; sinon il reste dans le décor
            if (hit.rigidbody != null) q.transform.SetParent(hit.rigidbody.transform, true);
            else q.transform.SetParent(conteneurTrous, true);
            trous.Enqueue(q);
        }

        private void Etincelles(Vector3 point, Vector3 normale, Vector3 direction)
        {
            Vector3 rebond = Vector3.Reflect(direction, normale);
            Vector3 axe = (normale + rebond).normalized;

            GameObject go = new GameObject("Impact_Effet");
            go.transform.SetPositionAndRotation(point + normale * 0.005f, Quaternion.LookRotation(axe));

            if (matEtincelle != null)
            {
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 0.2f; main.loop = false; main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f), new Color(1f, 0.55f, 0.2f));
                main.gravityModifier = 1.2f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.stopAction = ParticleSystemStopAction.Destroy;
                var em = ps.emission; em.rateOverTime = 0f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.003f;
                var pr = go.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = matEtincelle;
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.02f;
                pr.lengthScale = 1f;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ps.Emit(Random.Range(8, 16));
                ps.Play();
            }

            if (matFumee != null)
            {
                GameObject f = new GameObject("Poussiere");
                f.transform.SetParent(go.transform, false);
                ParticleSystem ps = f.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.duration = 0.5f; main.loop = false; main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.55f, 0.55f, 0.52f, 0.35f);
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 0f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25f; sh.radius = 0.005f;
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.8f));
                var col = ps.colorOverLifetime; col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var pr = f.GetComponent<ParticleSystemRenderer>();
                pr.sharedMaterial = matFumee;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ps.Emit(Random.Range(3, 6));
                ps.Play();
            }

            Light l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 1.2f; l.intensity = 1.5f; l.color = new Color(1f, 0.7f, 0.35f);
            Destroy(l, 0.04f);
            Destroy(go, 1.5f);
        }
    }
}
