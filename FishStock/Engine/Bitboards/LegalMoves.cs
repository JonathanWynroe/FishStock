using FishStock.Engine.Move_Generation;
using System.Numerics;

namespace FishStock.Engine.Bitboards
{
    public class LegalMoves : Attackers
    {
        public UInt64 King(string sideToMove, UInt64 sameColourPieces)
        {
            //Return king moves that are not attacked and no pieces of the same colour lie on them,
            //while being in the kings attacking range
            return sideToMove == "white" ? (WhiteKing & (Black | sameColourPieces)) ^ WhiteKing : (BlackKing & (White | sameColourPieces)) ^ BlackKing;
        }
        public UInt64 Piece(string sideToMove, Pieces position)
        {
            int kingSquare = -1;
            UInt64 legalMoves = 0UL;
            UInt64 knightCheckers = 0UL;
            UInt64 pawnCheckers = 0UL;
            UInt64 slidingCheckers = 0UL;

            //Return all the positions of checking pieces
            if (sideToMove == "white")
            {
                kingSquare = BitOperations.TrailingZeroCount(position.WhiteKing);
                knightCheckers = InitialiseMoves.Knight(kingSquare) & (position.BlackKnights);
                pawnCheckers = InitialiseMoves.WhitePawn(kingSquare) & (position.BlackPawns);
                slidingCheckers = InitialiseMoves.Rook(kingSquare, position.All) & (position.BlackRooks | position.BlackQueens);
                slidingCheckers |= InitialiseMoves.Bishop(kingSquare, position.All) & (position.BlackBishops | position.BlackQueens);
                if ((pawnCheckers & (WhiteEnPassent >> 8)) != 0UL) legalMoves |= WhiteEnPassent;
            }
            else
            {
                kingSquare = BitOperations.TrailingZeroCount(position.BlackKing);
                knightCheckers = InitialiseMoves.Knight(kingSquare) & (position.WhiteKnights);
                pawnCheckers = InitialiseMoves.BlackPawn(kingSquare) & (position.WhitePawns);
                slidingCheckers = InitialiseMoves.Rook(kingSquare, position.All) & (position.WhiteRooks | position.WhiteQueens);
                slidingCheckers |= InitialiseMoves.Bishop(kingSquare, position.All) & (position.WhiteBishops | position.WhiteQueens);
                if ((pawnCheckers & (BlackEnPassent << 8)) != 0UL) legalMoves |= BlackEnPassent;
            }
            //Double Check - return empty bitboard
            if (BitOperations.PopCount(slidingCheckers | knightCheckers | pawnCheckers) == 2) return 0UL;
            //No Check - return full bitboard
            if (BitOperations.PopCount(slidingCheckers | knightCheckers | pawnCheckers) == 0) return 0xFFFFFFFFFFFFFFFF;
            //Since there can only be 1 checker, we can safely return the legal moves to block check as the path between the king and the checkers square.
            if (slidingCheckers != 0UL) legalMoves |= InitialiseMoves.Between(BitOperations.TrailingZeroCount(slidingCheckers), kingSquare);
            legalMoves |= slidingCheckers | knightCheckers | pawnCheckers;
            return legalMoves;
        }
        public UInt64[] Pinned(string sideToMove, Pieces position)
        {
            int kingSquare = sideToMove == "white" ? BitOperations.TrailingZeroCount(position.WhiteKing) : BitOperations.TrailingZeroCount(position.BlackKing);
            UInt64[] pinnedPieces = position.Pinned(sideToMove, kingSquare);
            UInt64[] pinnedPieceMoves = new UInt64[64];
            for (int i = 0; i < 64; i++)
            {
                if (pinnedPieces[i] != 0UL)
                {
                    //Add the moves of the pinned piece to the index corresponding to the square in pinnedPieceMoves
                    pinnedPieceMoves[BitOperations.TrailingZeroCount(pinnedPieces[i])] = InitialiseMoves.Between(kingSquare, i) | (1UL << i);
                }
            }
            return pinnedPieceMoves;
        }
    }
}
