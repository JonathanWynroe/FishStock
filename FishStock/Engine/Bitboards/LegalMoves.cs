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
                //If not pinned, then generate moves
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
                //If pinned, remove any moves except the pinned moves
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
                //If pinned, remove any moves except the pinned moves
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
                //If pinned, remove any moves except the pinned moves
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
                    //legal moves includes: pushes, attacks on enemy pieces and moves that will not cause check
                    legalMoves[pawnSquare] = ((CreateAllMoves.WhitePawnPushes(pawnSquare, position.All)) |
                                             (position.Black & allPawnAttacks)) & checkMask;
                    //check if an en passant attack that doesn't cause check and is a legal move under the LegalMoves.Piece() function
                    if ((position.EnPassant & allPawnAttacks) != 0UL
                        && !EnPassantIntoCheck(whiteToMove, position, 1UL << pawnSquare)
                        && (checkMask & (position.EnPassant >> 8)) != 0UL)
                        legalMoves[pawnSquare] |= position.EnPassant;
                    //If pinned, remove all moves but pinned moves, do last as it supercedes anything else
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
                    //legal moves includes: pushes, attacks on enemy pieces and moves that will not cause check
                    legalMoves[pawnSquare] = ((CreateAllMoves.BlackPawnPushes(pawnSquare, position.All)) |
                                             (position.White & allPawnAttacks)) & checkMask;
                    //check if an en passant attack that doesn't cause check and is a legal move under the LegalMoves.Piece() function
                    if ((position.EnPassant & allPawnAttacks) != 0UL
                        && !EnPassantIntoCheck(whiteToMove, position, 1UL << pawnSquare)
                        && (checkMask & (position.EnPassant << 8)) != 0UL)
                        legalMoves[pawnSquare] |= position.EnPassant;
                    //If pinned, remove all moves but pinned moves, do last as it supercedes anything else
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
                //return true if there is a checking piece, found by reverse lookup only on horiztonal or vertical lines
                return (InitialiseMoves.Rook(kingSquare, position.All & ~pawnSquare & ~(position.EnPassant >> 8) | position.EnPassant)
                       & (position.BlackRooks | position.BlackQueens)) != 0UL;
            }
            else
            {
                kingSquare = BitOperations.TrailingZeroCount(position.BlackKing);
                //return true if there is a checking piece, found by reverse lookup only on horiztonal or vertical lines
                return (InitialiseMoves.Rook(kingSquare, position.All & ~pawnSquare & ~(position.EnPassant << 8) | position.EnPassant)
                       & (position.WhiteRooks | position.WhiteQueens)) != 0UL;
            }
        }
        public ulong Castle(bool whiteToMove, Pieces position)
        {
            ulong legalMoves = 0UL;
            if (whiteToMove)
            {
                if ((Black & position.WhiteKing) != 0UL) return 0UL;
                //Check if squares are empty and unattacked
                if ((Board.Globals.WhiteKingShortCastlingSquare & position.CastlingRights) != 0UL
                    && (position.All & Board.Globals.WhiteShortCastlingDangerSquares) == 0UL
                    && (Black & Board.Globals.WhiteShortCastlingDangerSquares) == 0UL)
                {
                    legalMoves |= Board.Globals.WhiteKingShortCastlingSquare;
                }

                if ((Board.Globals.WhiteKingLongCastlingSquare & position.CastlingRights) != 0UL
                    && (position.All & Board.Globals.WhiteLongCastlingEmptySquares) == 0UL
                    && (Black & Board.Globals.WhiteLongCastlingDangerSquares) == 0UL)
                {
                    legalMoves |= Board.Globals.WhiteKingLongCastlingSquare;
                }
            }
            else
            {
                if ((White & position.BlackKing) != 0UL) return 0UL;
                //Check if squares are empty and unattacked
                if ((Board.Globals.BlackKingShortCastlingSquare & position.CastlingRights) != 0UL
                    && (position.All & Board.Globals.BlackShortCastlingDangerSquares) == 0UL
                    && (White & Board.Globals.BlackShortCastlingDangerSquares) == 0UL)
                {
                    legalMoves |= Board.Globals.BlackKingShortCastlingSquare;
                }

                if ((Board.Globals.BlackKingLongCastlingSquare & position.CastlingRights) != 0UL
                    && (position.All & Board.Globals.BlackLongCastlingEmptySquares) == 0UL
                    && (White & Board.Globals.BlackLongCastlingDangerSquares) == 0UL)
                {
                    legalMoves |= Board.Globals.BlackKingLongCastlingSquare;
                }
            }
            //Returned the king's castling squares, rook squares can be inferred from those
            return legalMoves;
        }
    }
}
