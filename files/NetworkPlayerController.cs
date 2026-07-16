using Fusion;
using UnityEngine;

namespace NexusArena.Network
{
    /// <summary>
    /// Networked movement + look. Runs in FixedUpdateNetwork so it's
    /// simulated deterministically by whichever peer has state authority
    /// (the host, in the recommended Host-mode topology).
    ///
    /// SIMPLIFICATION NOTE: this scaffold does not yet implement full
    /// client-side prediction reconciliation (i.e. re-simulating past ticks
    /// when a correction arrives). Fusion gives you this mostly for free via
    /// its built-in prediction system as long as FixedUpdateNetwork only
    /// reads [Networked] state and GetInput() — which this does — but you
    /// should read Photon's "Network Movement" doc once you're testing over
    /// real latency, since edge cases (e.g. mid-air collisions) sometimes
    /// need extra handling.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class NetworkPlayerController : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float crouchSpeed = 2.2f;
        [SerializeField] private float jumpForce = 6.0f;
        [SerializeField] private float gravity = -16f;

        [Header("Height")]
        [SerializeField] private float standHeight = 1.7f;
        [SerializeField] private float crouchHeight = 1.05f;

        [Header("Look")]
        [SerializeField] private float mouseSensitivity = 2.2f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        [Networked] private float NetYaw { get; set; }
        [Networked] private float NetPitch { get; set; }
        [Networked] private float VerticalVelocity { get; set; }
        [Networked] private NetworkBool NetCrouching { get; set; }
        [Networked] private NetworkBool NetSprinting { get; set; }

        private CharacterController controller;

        public override void Spawned()
        {
            controller = GetComponent<CharacterController>();
            controller.height = standHeight;
            controller.center = new Vector3(0, standHeight / 2f, 0);

            // Only the owning client needs an active camera/audio listener —
            // otherwise you get N cameras rendering for N players in the scene.
            bool isLocal = Object.HasInputAuthority;
            if (playerCamera) playerCamera.enabled = isLocal;
            if (audioListener) audioListener.enabled = isLocal;
            if (isLocal) Cursor.lockState = CursorLockMode.Locked;
        }

        public override void FixedUpdateNetwork()
        {
            if (!GetInput(out NetworkInputData input)) return;

            NetYaw += input.mouseX * mouseSensitivity;
            NetPitch = Mathf.Clamp(NetPitch - input.mouseY * mouseSensitivity, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0, NetYaw, 0);
            if (cameraPivot) cameraPivot.localRotation = Quaternion.Euler(NetPitch, 0, 0);

            NetCrouching = input.IsDown(NetworkInputData.BUTTON_CROUCH);
            NetSprinting = input.IsDown(NetworkInputData.BUTTON_SPRINT) && !NetCrouching && input.vertical > 0;

            float targetHeight = NetCrouching ? crouchHeight : standHeight;
            controller.height = Mathf.Lerp(controller.height, targetHeight, Runner.DeltaTime * 8f);
            controller.center = new Vector3(0, controller.height / 2f, 0);

            Vector3 move = (transform.right * input.horizontal + transform.forward * input.vertical);
            if (move.sqrMagnitude > 1f) move.Normalize();

            float speed = NetCrouching ? crouchSpeed : (NetSprinting ? sprintSpeed : walkSpeed);
            controller.Move(move * speed * Runner.DeltaTime);

            float vVel = VerticalVelocity;
            if (controller.isGrounded && vVel < 0) vVel = -2f;
            if (input.IsDown(NetworkInputData.BUTTON_JUMP) && controller.isGrounded && !NetCrouching)
            {
                vVel = jumpForce;
            }
            vVel += gravity * Runner.DeltaTime;
            controller.Move(new Vector3(0, vVel, 0) * Runner.DeltaTime);
            VerticalVelocity = vVel;
        }

        public override void Render()
        {
            // Remote copies (other players seeing this one) interpolate pitch here
            // between network ticks so the head doesn't visibly snap.
            if (!Object.HasInputAuthority && cameraPivot)
            {
                cameraPivot.localRotation = Quaternion.Euler(NetPitch, 0, 0);
            }
        }

        public bool IsSprinting => NetSprinting;
        public bool IsCrouching => NetCrouching;
    }
}
