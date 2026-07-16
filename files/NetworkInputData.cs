using Fusion;

namespace NexusArena.Network
{
    /// <summary>
    /// Fusion samples local input once per tick and ships it to whichever
    /// peer simulates the object (the host, in Host-mode topology).
    /// Keep this struct small — it's sent every tick for every player.
    /// </summary>
    public struct NetworkInputData : INetworkInput
    {
        public const byte BUTTON_FIRE = 1 << 0;
        public const byte BUTTON_JUMP = 1 << 1;
        public const byte BUTTON_SPRINT = 1 << 2;
        public const byte BUTTON_CROUCH = 1 << 3;
        public const byte BUTTON_RELOAD = 1 << 4;

        public float horizontal;
        public float vertical;
        public float mouseX;
        public float mouseY;
        public byte buttons;
        public byte weaponSwitch; // 0 = no switch this tick, 1-3 = weapon index+1

        public bool IsDown(byte button) => (buttons & button) != 0;
    }
}
