using System.Collections.Generic;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Traduce el estado del jugador al Animator y al parpadeo de invulnerabilidad. Solo lee: nunca cambia
    /// la lógica. Los parámetros que el Animator Controller no tenga se ignoran sin avisos repetidos.
    ///
    /// Parámetros esperados: State (int, PlayerStateId), Grounded (bool), SpeedX (float, valor absoluto),
    /// VelocityY (float), Gliding (bool), AttackStep (int) y Attack (trigger).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public class PlayerAnimator : MonoBehaviour
    {
        private static readonly int StateHash = Animator.StringToHash("State");
        private static readonly int GroundedHash = Animator.StringToHash("Grounded");
        private static readonly int SpeedXHash = Animator.StringToHash("SpeedX");
        private static readonly int VelocityYHash = Animator.StringToHash("VelocityY");
        private static readonly int GlidingHash = Animator.StringToHash("Gliding");
        private static readonly int AttackStepHash = Animator.StringToHash("AttackStep");
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        [SerializeField] private Animator animator;
        [Tooltip("Sprites que parpadean durante la invulnerabilidad por daño (no durante el backdash).")]
        [SerializeField] private SpriteRenderer[] blinkRenderers;
        [SerializeField, Min(0.01f)] private float blinkInterval = 0.06f;

        private readonly HashSet<int> _parameters = new HashSet<int>();
        private PlayerController _controller;

        private void Awake()
        {
            _controller = GetComponent<PlayerController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (blinkRenderers == null || blinkRenderers.Length == 0)
                blinkRenderers = GetComponentsInChildren<SpriteRenderer>();
            CacheParameters();
        }

        private void OnEnable() => _controller.AttackStarted += OnAttackStarted;
        private void OnDisable() => _controller.AttackStarted -= OnAttackStarted;

        private void CacheParameters()
        {
            _parameters.Clear();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                _parameters.Add(parameter.nameHash);
        }

        private void OnAttackStarted(int step)
        {
            SetInt(AttackStepHash, step);
            if (animator != null && _parameters.Contains(AttackHash)) animator.SetTrigger(AttackHash);
        }

        private void LateUpdate()
        {
            if (animator != null && _parameters.Count > 0)
            {
                Vector2 velocity = _controller.Body.linearVelocity;
                SetInt(StateHash, (int)_controller.CurrentStateId);
                SetBool(GroundedHash, _controller.IsGrounded);
                SetFloat(SpeedXHash, Mathf.Abs(velocity.x));
                SetFloat(VelocityYHash, velocity.y);
                SetBool(GlidingHash, _controller.IsGliding);
            }

            bool visible = !_controller.IsInDamageInvulnerability ||
                           Mathf.Repeat(Time.time, blinkInterval * 2f) < blinkInterval;
            foreach (SpriteRenderer spriteRenderer in blinkRenderers)
                if (spriteRenderer != null) spriteRenderer.enabled = visible;
        }

        private void SetInt(int hash, int value)
        {
            if (_parameters.Contains(hash)) animator.SetInteger(hash, value);
        }

        private void SetBool(int hash, bool value)
        {
            if (_parameters.Contains(hash)) animator.SetBool(hash, value);
        }

        private void SetFloat(int hash, float value)
        {
            if (_parameters.Contains(hash)) animator.SetFloat(hash, value);
        }
    }
}
