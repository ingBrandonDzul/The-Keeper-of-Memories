using System.Collections;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>Utilidades compartidas por los enemigos nuevos: animación por nombre de estado y muerte.</summary>
    public static class EnemyUtility
    {
        /// <summary>Animator.Play solo si el estado existe y no es el actual (los controladores no tienen transiciones).</summary>
        public static void Play(Animator animator, string state, bool restart = false)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(state)) return;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash)) return;
            if (!restart && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == hash) return;
            animator.Play(hash, 0, 0f);
        }

        public static void Face(Transform visualRoot, float direction)
        {
            if (visualRoot == null || Mathf.Approximately(direction, 0f)) return;
            Vector3 s = visualRoot.localScale;
            s.x = Mathf.Abs(s.x) * Mathf.Sign(direction);
            visualRoot.localScale = s;
        }

        /// <summary>Desactiva colisiones, desvanece los sprites con un estallido y destruye el objeto.</summary>
        public static void Die(MonoBehaviour owner, Color burstColor, float fadeSeconds = 0.6f)
        {
            GameObject go = owner.gameObject;
            CombatEvents.RaiseEnemyKilled(go, go.transform.position);
            foreach (Collider2D col in go.GetComponentsInChildren<Collider2D>()) col.enabled = false;
            if (go.TryGetComponent(out Rigidbody2D body))
            {
                body.linearVelocity = Vector2.zero;
                body.bodyType = RigidbodyType2D.Kinematic;
            }
            SpriteFx.Burst((Vector2)go.transform.position + Vector2.up, burstColor, 20, 3f, 0.9f, -0.5f);
            owner.StartCoroutine(FadeAndDestroy(go, fadeSeconds));
        }

        private static IEnumerator FadeAndDestroy(GameObject go, float seconds)
        {
            SpriteRenderer[] renderers = go.GetComponentsInChildren<SpriteRenderer>();
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float a = 1f - t / seconds;
                foreach (SpriteRenderer r in renderers)
                    if (r != null) r.color = new Color(r.color.r, r.color.g, r.color.b, a);
                yield return null;
            }
            Object.Destroy(go);
        }
    }
}
