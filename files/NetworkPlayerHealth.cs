using Fusion;
using UnityEngine;
using NexusArena.Core;

namespace NexusArena.Network
{
    /// <summary>
    /// Networked HP. TakeDamage() is safe to call from ANY client (e.g. the
    /// shooter's own hit detection) because it only requests damage via RPC —
    /// the actual health subtraction happens in RPC_RequestDamage, which only
    /// ever executes on the State Authority (the host). A modified client
    /// calling TakeDamage() with a huge number does nothing except send a
    /// request the host is free to validate or ignore.
    /// </summary>
    public class NetworkPlayerHealth : NetworkBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 100f;

        [Networked] public float CurrentHealth { get; set; }
        [Networked] public NetworkBool Alive { get; set; }

        public bool IsAlive => Alive;
        public float MaxHealth => maxHealth;

        public event System.Action<float, float> OnHealthChangedLocal;
        public event System.Action<string> OnDiedLocal; // attackerId

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                CurrentHealth = maxHealth;
                Alive = true;
            }
        }

        public override void Render()
        {
            if (Object.HasInputAuthority)
            {
                OnHealthChangedLocal?.Invoke(CurrentHealth, maxHealth);
            }
        }

        public void TakeDamage(float amount, bool isHeadshot, string attackerId)
        {
            RPC_RequestDamage(amount, attackerId);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestDamage(float amount, string attackerId, RpcInfo info = default)
        {
            if (!Alive) return;

            // TODO before shipping: validate `amount` against the weapon the
            // attacker claims to be holding (e.g. look up their WeaponController's
            // current weapon server-side) rather than trusting the raw number,
            // otherwise a modified client can send arbitrary damage values.
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);

            if (CurrentHealth <= 0)
            {
                Alive = false;
                RPC_NotifyDeath(attackerId);
            }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyDeath(string attackerId)
        {
            if (Object.HasInputAuthority)
            {
                OnDiedLocal?.Invoke(attackerId);
            }
        }

        public void RequestRespawn(Vector3 position)
        {
            if (Object.HasStateAuthority)
            {
                transform.position = position;
                CurrentHealth = maxHealth;
                Alive = true;
            }
        }
    }
}
