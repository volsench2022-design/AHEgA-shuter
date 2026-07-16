using Fusion;
using UnityEngine;
using NexusArena.Core;
using NexusArena.Weapons;

namespace NexusArena.Network
{
    /// <summary>
    /// Networked weapon logic. The important rule: FixedUpdateNetwork only
    /// truly executes gameplay effects (ammo, raycast, damage) when this
    /// object's State Authority is simulating — in Host-mode topology that's
    /// the host. Clients still get GetInput() called and Fusion still
    /// predicts + reconciles movement/visuals, but the actual "did this bullet
    /// hit" decision is made once, by the host, which is what stops a hacked
    /// client from just claiming every shot is a headshot.
    /// </summary>
    public class NetworkWeaponController : NetworkBehaviour
    {
        [SerializeField] private Camera fireCamera;
        [SerializeField] private LayerMask hittableLayers;
        [SerializeField] private WeaponData[] loadout;

        [Networked] private int CurrentIndex { get; set; }
        [Networked, Capacity(3)] private NetworkArray<int> MagAmmo => default;
        [Networked, Capacity(3)] private NetworkArray<int> ReserveAmmo => default;
        [Networked] private NetworkBool Reloading { get; set; }
        [Networked] private TickTimer ReloadTimer { get; set; }
        [Networked] private TickTimer FireCooldown { get; set; }

        // Local-only events for HUD wiring (fired on the owning client via Render)
        public event System.Action OnFiredLocal;
        public event System.Action<int, int> OnAmmoChangedLocal;
        public event System.Action<int> OnWeaponSwitchedLocal;

        public override void Spawned()
        {
            if (Object.HasStateAuthority)
            {
                for (int i = 0; i < loadout.Length; i++)
                {
                    MagAmmo.Set(i, loadout[i].magSize);
                    ReserveAmmo.Set(i, loadout[i].reserveAmmo);
                }
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!GetInput(out NetworkInputData input)) return;

            // Only the state authority (host) actually mutates ammo/health state.
            // Non-authority peers still run this method (for prediction of their
            // own object) but effects that matter — damage, ammo counts — should
            // only be treated as "real" once they've round-tripped through the
            // authority, which [Networked] properties handle automatically.
            if (!Object.HasStateAuthority) return;

            if (input.weaponSwitch > 0 && !Reloading)
            {
                int newIndex = input.weaponSwitch - 1;
                if (newIndex != CurrentIndex && newIndex < loadout.Length)
                {
                    CurrentIndex = newIndex;
                }
            }

            if (input.IsDown(NetworkInputData.BUTTON_RELOAD)) TryReload();

            var w = loadout[CurrentIndex];
            if (input.IsDown(NetworkInputData.BUTTON_FIRE) && !Reloading && FireCooldown.ExpiredOrNotRunning(Runner))
            {
                Fire(w);
            }

            if (Reloading && ReloadTimer.Expired(Runner))
            {
                FinishReload(w);
            }
        }

        private void Fire(WeaponData w)
        {
            int mag = MagAmmo[CurrentIndex];
            if (mag <= 0)
            {
                TryReload();
                return;
            }

            FireCooldown = TickTimer.CreateFromSeconds(Runner, w.fireRateMs / 1000f);
            MagAmmo.Set(CurrentIndex, mag - 1);

            int shots = Mathf.Max(1, w.pelletsPerShot);
            for (int s = 0; s < shots; s++)
            {
                FireRay(w);
            }

            if (MagAmmo[CurrentIndex] <= 0) TryReload();
        }

        private void FireRay(WeaponData w)
        {
            Vector3 origin = fireCamera.transform.position;
            Vector3 dir = fireCamera.transform.forward;
            dir += fireCamera.transform.right * Random.Range(-w.spread, w.spread);
            dir += fireCamera.transform.up * Random.Range(-w.spread, w.spread);
            dir.Normalize();

            // NOTE ON LAG COMPENSATION: at higher ping, the host's view of other
            // players' positions is slightly "in the past" relative to what the
            // shooter saw on their screen. For a competitive-feeling shooter,
            // rewind other players'/bots' hitboxes to the shooter's timestamp
            // before this raycast using Runner.LagCompensation (Fusion's built-in
            // helper) instead of a plain Physics.Raycast. Left as a plain raycast
            // here to keep the scaffold readable — swap in lag compensation once
            // basic hit-reg is confirmed working.
            if (Physics.Raycast(origin, dir, out RaycastHit hit, w.range, hittableLayers))
            {
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive)
                {
                    bool isHead = hit.collider.CompareTag("Head");
                    float dmg = w.damage * (isHead ? w.headshotMultiplier : 1f);
                    damageable.TakeDamage(dmg, isHead, Object.InputAuthority.PlayerId.ToString());
                }
            }
        }

        private void TryReload()
        {
            var w = loadout[CurrentIndex];
            if (Reloading || MagAmmo[CurrentIndex] >= w.magSize || ReserveAmmo[CurrentIndex] <= 0) return;
            Reloading = true;
            ReloadTimer = TickTimer.CreateFromSeconds(Runner, w.reloadTimeMs / 1000f);
        }

        private void FinishReload(WeaponData w)
        {
            int need = w.magSize - MagAmmo[CurrentIndex];
            int take = Mathf.Min(need, ReserveAmmo[CurrentIndex]);
            MagAmmo.Set(CurrentIndex, MagAmmo[CurrentIndex] + take);
            ReserveAmmo.Set(CurrentIndex, ReserveAmmo[CurrentIndex] - take);
            Reloading = false;
        }

        public override void Render()
        {
            // Drive local-only HUD events for the owning client each frame.
            if (Object.HasInputAuthority)
            {
                OnAmmoChangedLocal?.Invoke(MagAmmo[CurrentIndex], ReserveAmmo[CurrentIndex]);
            }
        }
    }
}
