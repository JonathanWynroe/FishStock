using FishStock.Engine.Move_Generation;
using System.Numerics;

namespace FishStock.Engine.Bitboards
{
    public class LegalMoves : Attackers
    {
        public UInt64 King(bool whiteToMove, UInt64 sameColourPieces)
        {
            //Return king moves that are not attacked and no pieces of the same colour lie on them,
            //while being in the kings attacking range
            return whiteToMove ? (WhiteKing & (Black | sameColourPieces)) ^ WhiteKing : (BlackKing & (White | sameColourPieces)) ^ BlackKing;
        }
        public UInt64 Piece(bool whiteToMove, Pieces position)
        {
            int kingSquare = -1;
            UInt64 legalMoves = 0UL;
            UInt64 knightCheckers = 0UL;
            UInt64 pawnCheckers = 0UL;
            UInt64 slidingCheckers = 0UL;

            //Return all the positions of checking pieces
            if (whiteToMove)
            {
                kingSquare = BitOperations.TrailingZeroCount(position.WhiteKing);
                knightCheckers = InitialiseMoves.Knight(kingSquare) & (position.BlackKnights);
                pawnCheckers = InitialiseMoves.WhitePawn(kingSquare) & (position.BlackPawns);
                slidingCheckers = InitialiseMoves.Rook(kingSquare, position.All) & (position.BlackRooks | position.BlackQueens);
                slidingCheckers |= InitialiseMoves.Bishop(kingSquare, position.All) & (position.BlackBishops | position.BlackQueens);
            }
            else
            {
                kingSquare = BitOperations.TrailingZeroCount(position.BlackKing);
                knightCheckers = InitialiseMoves.Knight(kingSquare) & (position.WhiteKnights);
                pawnCheckers = InitialiseMoves.BlackPawn(kingSquare) & (position.WhitePawns);
                slidingCheckers = InitialiseMoves.Rook(kingSquare, position.All) & (position.WhiteRooks | position.WhiteQueens);
                slidingCheckers |= InitialiseMoves.Bishop(kingSquare, position.All) & (position.WhiteBishops | position.WhiteQueens);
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
        public UInt64[] Pinned(bool whiteToMove, Pieces position)
        {
            int kingSquare = whiteToMove ? BitOperations.TrailingZeroCount(position.WhiteKing) : BitOperations.TrailingZeroCount(position.BlackKing);
            UInt64[] pinnedPieces = position.Pinned(whiteToMove, kingSquare);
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
        public UInt64[] Knight(bool whiteToMove, Pieces position, UInt64 checkMask, UInt64[] pinnedPieces)
        {
            UInt64 knightSquares;
            UInt64 sameColourPieces;
            if (whiteToMove)
            {
                knightSquares = position.WhiteKnights;
                sameColourPieces = position.White;
            }
            else
            {
                knightSquares = position.BlackKnights;
                sameColourPieces = position.Black;
            }
            UInt64[] legalMoves = new ulong[64];
            while (knightSquares != 0UL)
            {
                int knightSquare = BitOperations.TrailingZeroCount(knightSquares);
                if (pinnedPieces[knightSquare] == 0UL)
                {
                    legalMoves[knightSquare] = InitialiseMoves.Knight(knightSquare) & ~sameColourPieces & checkMask;
                }
                knightSquares &= knightSquares - 1;
            }
            return legalMoves;
        }
        public UInt64[] Rook(bool whiteToMove, Pieces position, ulong checkMask, ulong[] pinnedPieces)
        {
            UInt64 rookSquares;
            UInt64 sameColourPieces;
            if(whiteToMove)
            {
                rookSquares = position.WhiteRooks;
                sameColourPieces = position.White;
            }
            else
            {
                rookSquares = position.BlackRooks;
                sameColourPieces = position.Black;
            }
            UInt64[] legalMoves = new ulong[64];
            while (rookSquares != 0UL)
            {
                int rookSquare = BitOperations.TrailingZeroCount(rookSquares);
                legalMoves[rookSquare] = InitialiseMoves.Rook(rookSquare, position.All) & ~sameColourPieces & checkMask;
                if (pinnedPieces[rookSquare] != 0UL) legalMoves[rookSquare] &= pinnedPieces[rookSquare];
                rookSquares &= rookSquares - 1;
            }
            return legalMoves;
        }
        public UInt64[] Bishop(bool whiteToMove, Pieces position, ulong checkMask, ulong[] pinnedPieces)
        {
            UInt64 bishopSquares;
            UInt64 sameColourPieces;
            if (whiteToMove)
            {
                bishopSquares = position.WhiteBishops;
                sameColourPieces = position.White;
            }
            else
            {
                bishopSquares = position.BlackBishops;
                sameColourPieces = position.Black;
            }
            UInt64[] legalMoves = new ulong[64];
            while (bishopSquares != 0UL)
            {
                int bishopSquare = BitOperations.TrailingZeroCount(bishopSquares);
                legalMoves[bishopSquare] = InitialiseMoves.Bishop(bishopSquare, position.All) & ~sameColourPieces & checkMask;
                if (pinnedPieces[bishopSquare] != 0UL) legalMoves[bishopSquare] &= pinnedPieces[bishopSquare];
                bishopSquares &= bishopSquares - 1;
            }
            return legalMoves;
        }
        public UInt64[] Queen(bool whiteToMove, Pieces position, ulong checkMask, ulong[] pinnedPieces)
        {
            UInt64 queenSquares;
            UInt64 sameColourPieces;
            if (whiteToMove)
            {
                queenSquares = position.WhiteQueens;
                sameColourPieces = position.White;
            }
            else
            {
                queenSquares = position.BlackQueens;
                sameColourPieces = position.Black;
            }
            UInt64[] legalMoves = new ulong[64];
            while (queenSquares != 0UL)
            {
                int queenSquare = BitOperations.TrailingZeroCount(queenSquares);
                legalMoves[queenSquare] = InitialiseMoves.Queen(queenSquare, position.All) & ~sameColourPieces & checkMask;
                if (pinnedPieces[queenSquare] != 0UL) legalMoves[queenSquare] &= pinnedPieces[queenSquare];
                queenSquares &= queenSquares - 1;
            }
            return legalMoves;
        }
        public ulong[] Pawn(bool whiteToMove, Pieces position, ulong checkMask, ulong[] pinnedPieces)
        {
            ulong pawnSquares;
            ulong allPawnAttacks;
            ulong[] legalMoves = new ulong[64];
            if (whiteToMove)
            {
                pawnSquares = position.WhitePawns;
                while (pawnSquares != 0UL)
                {
                    int pawnSquare = BitOperations.TrailingZeroCount(pawnSquares);
                    allPawnAttacks = InitialiseMoves.WhitePawn(pawnSquare);
                    legalMoves[pawnSquare] = ((CreateAllMoves.WhitePawnPushes(pawnSquare, position.All)) |
                                             (position.Black & allPawnAttacks)) & checkMask;
                    if ((WhiteEnPassant & allPawnAttacks) != 0UL && !EnPassantIntoCheck(whiteToMove, position, 1UL << pawnSquare) && (checkMask & (WhiteEnPassant >> 8)) != 0UL) legalMoves[pawnSquare] |= WhiteEnPassant;
                    if (pinnedPieces[pawnSquare] != 0UL) legalMoves[pawnSquare] &= pinnedPieces[pawnSquare];
                    pawnSquares &= pawnSquares - 1;
                }
            }
            else
            {
                pawnSquares = position.BlackPawns;
                while (pawnSquares != 0UL)
                {
                    int pawnSquare = BitOperations.TrailingZeroCount(pawnSquares);
                    allPawnAttacks = InitialiseMoves.BlackPawn(pawnSquare);
                    legalMoves[pawnSquare] = ((CreateAllMoves.BlackPawnPushes(pawnSquare, position.All)) |
                                             (position.White & allPawnAttacks)) & checkMask;
                    if ((BlackEnPassant & allPawnAttacks) != 0UL && !EnPassantIntoCheck(whiteToMove, position, 1UL << pawnSquare) && (checkMask & (BlackEnPassant << 8)) != 0UL) legalMoves[pawnSquare] |= BlackEnPassant;
                    if (pinnedPieces[pawnSquare] != 0UL) legalMoves[pawnSquare] &= pinnedPieces[pawnSquare];
                    pawnSquares &= pawnSquares - 1;
                }
            }
            return legalMoves;
        }
        public bool EnPassantIntoCheck(bool whiteToMove, Pieces position, ulong pawnSquare)
        {
            int kingSquare;
            if (whiteToMove)
            {
                kingSquare = BitOperations.TrailingZeroCount(position.WhiteKing);
                return (InitialiseMoves.Rook(kingSquare, position.All & ~pawnSquare & ~(WhiteEnPassant >> 8) | WhiteEnPassant)
                       & (position.BlackRooks | position.BlackQueens)) != 0UL;
            }
            else
            {
                kingSquare = BitOperations.TrailingZeroCount(position.BlackKing);
                return (InitialiseMoves.Rook(kingSquare, position.All & ~pawnSquare & ~(BlackEnPassant << 8) | BlackEnPassant)
                       & (position.WhiteRooks | position.WhiteQueens)) != 0UL;
            }
        }
        public ulong Castle(bool whiteToMove, Pieces position, bool isKingUnmoved, bool isHRookUnmoved, bool isARookUnmoved)
        {
            if (!isKingUnmoved || (!isARookUnmoved && !isHRookUnmoved)) return 0UL;
            ulong legalMoves = 0UL;
            if (whiteToMove)
            {
                if ((Black & position.WhiteKing) != 0UL) return 0UL;
                if (isHRookUnmoved
                    && (position.All & Board.Constants.WhiteShortCastlingDangerSquares) == 0UL
                    && (Black & Board.Constants.WhiteShortCastlingDangerSquares) == 0UL)
                    legalMoves |= 0x0000000000000040;

                if (isARookUnmoved
                    && (position.All & Board.Constants.WhiteLongCastlingEmptySquares) == 0UL
                    && (Black & Board.Constants.WhiteLongCastlingDangerSquares) == 0UL)
                    legalMoves |= 0x0000000000000004;
            }
            else
            {
                if ((White & position.BlackKing) != 0UL) return 0UL;
                if (isHRookUnmoved
                    && (position.All & Board.Constants.BlackShortCastlingDangerSquares) == 0UL
                    && (White & Board.Constants.BlackShortCastlingDangerSquares) == 0UL)
                    legalMoves |= 0x4000000000000000;

                if (isARookUnmoved
                    && (position.All & Board.Constants.BlackLongCastlingEmptySquares) == 0UL
                    && (White & Board.Constants.BlackLongCastlingDangerSquares) == 0UL)
                    legalMoves |= 0x0400000000000000;
            }
            return legalMoves;
        }
    }
}
