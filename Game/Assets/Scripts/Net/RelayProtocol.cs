// Shared by the game and the relay server (the relay project compiles this same file).
namespace Together.Net
{
    public static class RelayProtocol
    {
        public const int Version = 1;
        public const int DefaultPort = 7777;
        public const int MaxPlayers = 7;          // host included: six people and an AI companion
        public const byte HostId = 0;
        public const byte Everyone = 255;

        // First byte of every packet a peer sends to the relay.
        public const byte SendToHost = 1;         // [1][payload]
        public const byte SendToPeer = 2;         // [2][targetId][payload]   host only
        public const byte SendToOthers = 3;       // [3][payload]             everyone in the room except the sender

        // First byte of every packet the relay delivers.
        public const byte RoomCreated = 10;       // [10][string code]
        public const byte Joined = 11;            // [11][byte yourId][string hostName]
        public const byte PeerJoined = 12;        // [12][byte id][string name]
        public const byte PeerLeft = 13;          // [13][byte id]
        public const byte Data = 14;              // [14][byte senderId][payload]

        // Connection request modes.
        public const byte ModeHost = 0;
        public const byte ModeJoin = 1;

        // Reject / disconnect reasons (single byte in the disconnect data).
        public const byte ReasonBadKey = 1;
        public const byte ReasonBadVersion = 2;
        public const byte ReasonNoSuchRoom = 3;
        public const byte ReasonRoomFull = 4;
        public const byte ReasonHostLeft = 5;
        public const byte ReasonServerFull = 6;

        public static string Describe(byte reason)
        {
            switch (reason)
            {
                case ReasonBadKey: return "The relay key doesn't match this relay.";
                case ReasonBadVersion: return "This game version doesn't match the relay.";
                case ReasonNoSuchRoom: return "No room has that invite code.";
                case ReasonRoomFull: return "That room is full.";
                case ReasonHostLeft: return "The host closed the room.";
                case ReasonServerFull: return "The relay has no free rooms.";
                default: return "Disconnected.";
            }
        }
    }
}
