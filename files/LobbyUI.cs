using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NexusArena.Network
{
    /// <summary>
    /// Minimal host/join screen. Wire this to a Canvas with a room-code
    /// input field and two buttons.
    /// </summary>
    public class LobbyUI : MonoBehaviour
    {
        [SerializeField] private GameLauncher launcher;
        [SerializeField] private TMP_InputField roomNameField;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private TextMeshProUGUI statusText;

        private void Start()
        {
            hostButton.onClick.AddListener(OnHostClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
        }

        private async void OnHostClicked()
        {
            string room = string.IsNullOrWhiteSpace(roomNameField.text) ? RandomRoomCode() : roomNameField.text.Trim();
            SetStatus($"Hosting room {room}...");
            var result = await launcher.HostGame(room);
            HandleResult(result, room);
        }

        private async void OnJoinClicked()
        {
            string room = roomNameField.text.Trim();
            if (string.IsNullOrWhiteSpace(room))
            {
                SetStatus("Enter a room code to join.");
                return;
            }
            SetStatus($"Joining {room}...");
            var result = await launcher.JoinGame(room);
            HandleResult(result, room);
        }

        private void HandleResult(Fusion.StartGameResult result, string room)
        {
            if (result.Ok)
            {
                SetStatus($"Connected: {room}");
                if (lobbyPanel) lobbyPanel.SetActive(false);
            }
            else
            {
                SetStatus($"Failed to connect: {result.ShutdownReason}");
            }
        }

        private void SetStatus(string msg)
        {
            if (statusText) statusText.text = msg;
        }

        private string RandomRoomCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var code = new char[5];
            for (int i = 0; i < code.Length; i++) code[i] = chars[Random.Range(0, chars.Length)];
            return new string(code);
        }
    }
}
