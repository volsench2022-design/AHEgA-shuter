using System.Collections.Generic;
using System.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NexusArena.Network
{
    /// <summary>
    /// Entry point for starting/joining a match. Attach to a persistent
    /// GameObject in your lobby scene (or a bootstrap scene loaded first).
    ///
    /// SETUP CHECKLIST:
    /// 1. Import Photon Fusion 2 via Package Manager, sign up for a free
    ///    App ID at Photon's dashboard, and paste it into the Fusion Hub
    ///    settings window (Fusion > Realtime Settings in the Unity menu).
    /// 2. Your player prefab needs: NetworkObject, NetworkTransform,
    ///    NetworkPlayerController, NetworkPlayerHealth, NetworkWeaponController.
    /// 3. Bot prefab needs: NetworkObject, NetworkTransform, NetworkBotAI.
    /// 4. Register both prefabs in a NetworkPrefabRef field (drag in Inspector)
    ///    or via the NetworkProjectConfig prefab table.
    /// 5. Test locally with two builds, or use ParrelSync to run a second
    ///    Editor instance without building.
    /// </summary>
    public class GameLauncher : MonoBehaviour, INetworkRunnerCallbacks
    {
        [SerializeField] private NetworkPrefabRef playerPrefab;
        [SerializeField] private Transform[] spawnPoints;

        private NetworkRunner runner;
        private readonly Dictionary<PlayerRef, NetworkObject> spawnedPlayers = new();

        public Task<StartGameResult> HostGame(string roomName) => StartGame(GameMode.Host, roomName);
        public Task<StartGameResult> JoinGame(string roomName) => StartGame(GameMode.Client, roomName);

        private async Task<StartGameResult> StartGame(GameMode mode, string roomName)
        {
            runner = gameObject.AddComponent<NetworkRunner>();
            runner.ProvideInput = true;

            var sceneInfo = new NetworkSceneInfo();
            var activeScene = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex);
            sceneInfo.AddSceneRef(activeScene);

            var result = await runner.StartGame(new StartGameArgs
            {
                GameMode = mode,
                SessionName = roomName,
                Scene = sceneInfo,
                SceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>()
            });

            return result;
        }

        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (!runner.IsServer) return; // only the host spawns players

            Vector3 spawnPos = (spawnPoints != null && spawnPoints.Length > 0)
                ? spawnPoints[Random.Range(0, spawnPoints.Length)].position
                : new Vector3(Random.Range(-5f, 5f), 1.7f, Random.Range(-5f, 5f));

            NetworkObject obj = runner.Spawn(playerPrefab, spawnPos, Quaternion.identity, player);
            spawnedPlayers[player] = obj;
        }

        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (spawnedPlayers.TryGetValue(player, out var obj))
            {
                runner.Despawn(obj);
                spawnedPlayers.Remove(player);
            }
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            var data = new NetworkInputData
            {
                horizontal = Input.GetAxisRaw("Horizontal"),
                vertical = Input.GetAxisRaw("Vertical"),
                mouseX = Input.GetAxis("Mouse X"),
                mouseY = Input.GetAxis("Mouse Y")
            };

            if (Input.GetButton("Fire1")) data.buttons |= NetworkInputData.BUTTON_FIRE;
            if (Input.GetButtonDown("Jump")) data.buttons |= NetworkInputData.BUTTON_JUMP;
            if (Input.GetKey(KeyCode.LeftShift)) data.buttons |= NetworkInputData.BUTTON_SPRINT;
            if (Input.GetKey(KeyCode.LeftControl)) data.buttons |= NetworkInputData.BUTTON_CROUCH;
            if (Input.GetKeyDown(KeyCode.R)) data.buttons |= NetworkInputData.BUTTON_RELOAD;

            for (int i = 0; i < 3; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) data.weaponSwitch = (byte)(i + 1);
            }

            input.Set(data);
        }

        // ---- Remaining INetworkRunnerCallbacks members (required by interface, unused here) ----
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { }
        public void OnConnectedToServer(NetworkRunner runner) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, System.ArraySegment<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        public void OnSceneLoadDone(NetworkRunner runner) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    }
}

// NOTE: Fusion's exact INetworkRunnerCallbacks method signatures can shift
// slightly between package versions. If this doesn't compile against your
// installed version, let your IDE's "implement interface" auto-fix regenerate
// the stub list — the logic in OnPlayerJoined/OnPlayerLeft/OnInput above will
// still be correct, only the empty stub signatures might need adjusting.
