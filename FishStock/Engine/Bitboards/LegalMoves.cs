using FishStock.Engine.Move_Generation;
using System.Numerics;

namespace FishStock.Engine.Bitboards
{
    public class LegalMoves : Attackers
    {
        public UInt64 kingMoves(string sideToMove, UInt64 sameColourPieces)
        {
            //Return king moves that are not attacked and no pieces of the same colour lie on them,
            //while being in the kings attacking range
            return sideToMove == "white" ? (WhiteKing & (Black | sameColourPieces)) ^ WhiteKing : (BlackKing & (White | sameColourPieces)) ^ BlackKing;
        }
        public UInt64 Check(string sideToMove, UInt64 sameColourPieces, Pieces position)
        {
            int kingSquare = sideToMove == "white" ? BitOperations.TrailingZeroCount(position.WhiteKing) : BitOperations.TrailingZeroCount(position.BlackKing);
            UInt64 legalMoves = 0UL;
            UInt64 rookCheckers = InitialiseMoves.Rook(kingSquare , position.All) & (sideToMove == "white" ? position.BlackRooks : position.WhiteRooks);
            rookCheckers |= 
            legalMoves |= kingMoves(sideToMove, sameColourPieces);
            return legalMoves;
        }
    }
}
