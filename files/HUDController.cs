using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NexusArena.UI
{
    /// <summary>
    /// Once the local player object spawns over the network, this finds it
    /// and hooks its health/weapon/kill events to on-screen UI. Attach to a
    /// HUD Canvas that stays active in the gameplay scene.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField] private Slider healthBar;
        [SerializeField] private TextMeshProUGUI healthText;

        [Header("Ammo")]
        [SerializeField] private TextMeshProUGUI ammoText;
        [SerializeField] private TextMeshProUGUI weaponNameText;

        [Header("Kill Feed")]
        [SerializeField] private TextMeshProUGUI killFeedEntryPrefab;
        [SerializeField] private Transform killFeedParent;

        [Header("Death Screen")]
        [SerializeField] private GameObject deathScreen;
        [SerializeField] private TextMeshProUGUI deathStatsText;

        private bool wired = false;

        private void Update()
        {
            if (wired) return;
            TryWireLocalPlayer();
        }

        private void TryWireLocalPlayer()
        {
            var health = FindLocalComponent<NexusArena.Network.NetworkPlayerHealth>();
            var weapon = FindLocalComponent<NexusArena.Network.NetworkWeaponController>();
            if (health == null || weapon == null) return; // not spawned yet, try again next frame

            health.OnHealthChangedLocal += HandleHealthChanged;
            health.OnDiedLocal += HandleDied;
            weapon.OnAmmoChangedLocal += HandleAmmoChanged;

            wired = true;
        }

        private T FindLocalComponent<T>() where T : Fusion.NetworkBehaviour
        {
            foreach (var comp in FindObjectsOfType<T>())
            {
                if (comp.Object != null && comp.Object.HasInputAuthority) return comp;
            }
            return null;
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (healthBar) healthBar.value = max > 0 ? current / max : 0;
            if (healthText) healthText.text = Mathf.CeilToInt(current).ToString();
        }

        private void HandleAmmoChanged(int mag, int reserve)
        {
            if (ammoText) ammoText.text = $"{mag} / {reserve}";
        }

        private void HandleDied(string attackerId)
        {
            if (deathScreen)
            {
                deathScreen.SetActive(true);
                if (deathStatsText) deathStatsText.text = $"Eliminated by {attackerId}";
            }
        }

        public void AddKillFeedMessage(string msg)
        {
            if (!killFeedEntryPrefab || !killFeedParent) return;
            var entry = Instantiate(killFeedEntryPrefab, killFeedParent);
            entry.text = msg;
            StartCoroutine(RemoveAfter(entry.gameObject, 3.2f));
        }

        private IEnumerator RemoveAfter(GameObject obj, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            Destroy(obj);
        }
    }
}
