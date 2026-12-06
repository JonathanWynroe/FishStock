using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using System.Numerics;

namespace FishStock.Engine.Moves
{
    public class MoveList
    {
        public Move[] AllMoves = new Move[256];
        public int[] MVVLVA_MoveScores = new int[256]; //Most-Valuable-Victim, Least-Valuable-Attacker.
        public int LegalMovesCount = 0;
        public void Add(int from, ulong destinations, int flag)
        {
            while (destinations != 0UL)
            {
                int to = BitOperations.TrailingZeroCount(destinations);
                AllMoves[LegalMovesCount] = Move.ConstructMove((ushort)from, (ushort)to, (ushort)flag);
                destinations &= destinations - 1;
                LegalMovesCount++;
            }
        }
        // Adds moves for a non-pawn piece: squares holding an enemy piece get Capture (4), the rest get Quiet (0)
        public void AddPiece(int from, ulong destinations, ulong enemy)
        {
            Add(from, destinations & enemy, 4);
            Add(from, destinations & ~enemy, 0);
        }
        public void AddKing(int from, int to, ulong enemy)
        {
            AllMoves[LegalMovesCount] = Move.ConstructMove((ushort)from, (ushort)to, (ushort)((enemy & (1UL << to)) == 0UL ? 0 : 4));
            LegalMovesCount++;
        }
        public void AddCastle(int from, ulong destinations)
        {
            while (destinations != 0UL)
            {
                int to = BitOperations.TrailingZeroCount(destinations);
                AllMoves[LegalMovesCount] = Move.ConstructMove((ushort)from, (ushort)to, (ushort)(((1UL << to) & Globals.cFile) == 0UL ? 2 : 3));
                destinations &= destinations - 1;
                LegalMovesCount++;
            }
        }
        public void Clear()
        {
            LegalMovesCount = 0;
        }
    }
}
