using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Core;
using KeeperOfMemories.Enemies;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Arena de un jefe de zona. Al cruzar el Guardián el trigger, las puertas (rejas con colisión) bajan y
    /// empieza el combate; al caer el jefe se levantan. Si el jefe ya fue derrotado en esta partida, las
    /// puertas se quedan abiertas y el jefe no aparece.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class BossArena : MonoBehaviour
    {
        [SerializeField] private ZoneBoss boss;
        [Tooltip("Rejas que cierran la arena. Cada una con su BoxCollider2D en la capa Ground.")]
        [SerializeField] private Transform[] gates;
        [SerializeField, Min(0.1f)] private float gateHeight = 6f;
        [SerializeField, Min(0.05f)] private float gateSeconds = 0.45f;

        private Vector3[] _closedPositions;
        private bool _closed;
        private bool _done;

        private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void Awake()
        {
            _closedPositions = new Vector3[gates.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i] == null) continue;
                _closedPositions[i] = gates[i].position;
                // Abiertas al empezar: suben por encima del hueco y no colisionan.
                gates[i].position = _closedPositions[i] + Vector3.up * gateHeight;
                SetGateSolid(gates[i], false);
            }
        }

        private void Start()
        {
            if (boss == null || PlayerProgress.IsBossDefeated(boss.BossId)) _done = true;
            else boss.Defeated += OnBossDefeated;
        }

        private void OnDestroy()
        {
            if (boss != null) boss.Defeated -= OnBossDefeated;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_done || _closed || boss == null || other.isTrigger) return;
            if (other.GetComponentInParent<PlayerController>() == null) return;
            _closed = true;
            StartCoroutine(MoveGates(true));
            boss.StartFight();
        }

        private void OnBossDefeated()
        {
            _done = true;
            if (_closed) StartCoroutine(OpenAfterDelay());
        }

        private IEnumerator OpenAfterDelay()
        {
            yield return new WaitForSeconds(2.5f);
            _closed = false;
            yield return MoveGates(false);
        }

        private IEnumerator MoveGates(bool close)
        {
            AudioManager.PlaySfx(close ? Sfx.SealOpen : Sfx.Portal, 0.9f, close ? 0.55f : 1.2f);
            CameraShake.AddTrauma(close ? 0.3f : 0.15f);
            if (close) foreach (Transform gate in gates) if (gate != null) SetGateSolid(gate, true);
            for (float t = 0f; t <= gateSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / gateSeconds);
                for (int i = 0; i < gates.Length; i++)
                {
                    if (gates[i] == null) continue;
                    Vector3 open = _closedPositions[i] + Vector3.up * gateHeight;
                    gates[i].position = close ? Vector3.Lerp(open, _closedPositions[i], k) : Vector3.Lerp(_closedPositions[i], open, k);
                }
                yield return null;
            }
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i] == null) continue;
                gates[i].position = close ? _closedPositions[i] : _closedPositions[i] + Vector3.up * gateHeight;
                if (close) SpriteFx.Burst(_closedPositions[i], new Color(0.6f, 0.55f, 0.5f), 8, 3f, 0.4f, -5f);
                else SetGateSolid(gates[i], false);
            }
        }

        /// <summary>Colisión y dibujo a la vez: subido por encima del techo, el rastrillo no se ve ni estorba.</summary>
        private static void SetGateSolid(Transform gate, bool solid)
        {
            foreach (Collider2D col in gate.GetComponentsInChildren<Collider2D>(true)) col.enabled = solid;
            foreach (SpriteRenderer r in gate.GetComponentsInChildren<SpriteRenderer>(true)) r.enabled = solid;
        }

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider2D>();
            Gizmos.color = new Color(0.86f, 0.16f, 0.24f, 0.4f);
            Gizmos.DrawWireCube(transform.TransformPoint(box.offset), box.size);
        }
    }
}
