
namespace FishStock.Engine.Moves
{
    public readonly struct Move
    {
        private readonly ushort Data;
        private Move(ushort data)
        {
            Data = data;
        }
        public static Move ConstructMove(ushort from, ushort to, ushort flag)
        {
            return new Move((ushort)(from | to << 6 | flag << 12));
        }
        public readonly ushort From => (ushort)(Data & 63);
        public readonly ushort To => (ushort)((Data >> 6) & 63);
        public readonly ushort Flag => (ushort)(Data >> 12);
        public readonly bool IsCapture => (Flag & 4) != 0;
        public readonly bool IsPromotion => (Flag & 8) != 0;
    }
}
