using System.Reflection.Metadata.Ecma335;

namespace FishStock.Engine.Move
{
    public readonly struct Move(ushort move)
    {
        public readonly ushort Data = move;
        public readonly ushort From => (ushort)(Data & 63);
        public readonly ushort To => (ushort)((Data >> 6) & 63);
        public readonly ushort Flag => (ushort)(Data >> 12);
        public readonly bool IsCapture => (Flag & 4) != 0;
        public readonly bool IsPromotion => (Flag & 8) != 0;
        public readonly ushort ConstructMove() => (ushort)(From | To << 6 | Flag << 12);
    }
}
