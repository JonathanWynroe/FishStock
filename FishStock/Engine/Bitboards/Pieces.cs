using FishStock.Engine.Move_Generation;
using System.Numerics;

namespace FishStock.Engine.Bitboards
{
    public class Pieces
    {
        public UInt64 WhiteRooks { get; private set; }
        public UInt64 WhiteKnights { get; private set; }
        public UInt64 WhiteBishops { get; private set; }
        public UInt64 WhiteQueens { get; private set; }
        public UInt64 WhitePawns { get; private set; }
        public UInt64 WhiteKing { get; private set; }
        public UInt64 BlackRooks { get; private set; }
        public UInt64 BlackKnights { get; private set; }
        public UInt64 BlackBishops { get; private set; }
        public UInt64 BlackQueens { get; private set; }
        public UInt64 BlackPawns { get; private set; }
        public UInt64 BlackKing { get; private set; }
        public UInt64 White => WhiteRooks | WhiteQueens | WhitePawns | WhiteKnights | WhiteKing | WhiteBishops;
        public UInt64 Black => BlackRooks | BlackQueens | BlackPawns | BlackKnights | BlackKing | BlackBishops;
        public UInt64 All => White | Black;
        public Board.Constants.Colours SideToMove { get; private set; }
        public void Add(string colour, string type, int row, int col)
        {
            UInt64 bit = 1UL << (row * 8 + col);
            switch (colour, type)
            {
                case ("white", "pawn"): WhitePawns |= bit; break;
                case ("white", "rook"): WhiteRooks |= bit; break;
                case ("white", "knight"): WhiteKnights |= bit; break;
                case ("white", "bishop"): WhiteBishops |= bit; break;
                case ("white", "queen"): WhiteQueens |= bit; break;
                case ("white", "king"): WhiteKing |= bit; break;
                case ("black", "pawn"): BlackPawns |= bit; break;
                case ("black", "rook"): BlackRooks |= bit; break;
                case ("black", "knight"): BlackKnights |= bit; break;
                case ("black", "bishop"): BlackBishops |= bit; break;
                case ("black", "queen"): BlackQueens |= bit; break;
                case ("black", "king"): BlackKing |= bit; break;
                default: throw new ArgumentException($"Unknown piece {colour} {type}");
            }
        }
        public UInt64[] Pinned(string sideToMove, int kingSquare)
        {
            UInt64[] pinnedPieces = new UInt64[64];
            UInt64 potentialPinners = 0UL;
            //Find potential pinners utilising reverse lookups
            if (sideToMove == "white")
            {
                potentialPinners = (InitialiseMoves.Rook(kingSquare, 0UL) & (BlackRooks | BlackQueens)) |
                                    InitialiseMoves.Bishop(kingSquare, 0UL) & (BlackBishops | BlackQueens);
            }
            else
            {
                potentialPinners = (InitialiseMoves.Rook(kingSquare, 0UL) & (WhiteRooks | WhiteQueens)) |
                                    InitialiseMoves.Bishop(kingSquare, 0UL) & (WhiteBishops | WhiteQueens);
            }
            //Cycle through all pinners and pop the bit of the previous pinner until none left
            while (potentialPinners != 0UL)
            {
                int pinnerSquare = BitOperations.TrailingZeroCount(potentialPinners);
                UInt64 potentialPinnedPiece = InitialiseMoves.Between(kingSquare, pinnerSquare) & All;
                if (BitOperations.PopCount(potentialPinnedPiece) == 1 && (potentialPinnedPiece & (sideToMove == "white" ? White : Black)) != 0UL)
                {
                    pinnedPieces[pinnerSquare] = potentialPinnedPiece;
                }
                potentialPinners &= potentialPinners - 1;
            }
            return pinnedPieces;
        }
        public void ChangeSideToMove(string sideFromJS)
        {
            if (sideFromJS != SideToMove.ToString()) SideToMove++;
        }
    }
}
