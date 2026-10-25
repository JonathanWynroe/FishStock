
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
        public UInt64 WhitePieces => WhiteRooks | WhiteQueens | WhitePawns | WhiteKnights | WhiteKing | WhiteBishops;
        public UInt64 BlackPieces => BlackRooks | BlackQueens | BlackPawns | BlackKnights | BlackKing | BlackBishops;
        public UInt64 AllPieces => WhitePieces | BlackPieces;
        public Board.Constants.Colours SideToMove { get; private set; }
        public void AddPiece(string colour, string type, int row, int col)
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
        public void ChangeSideToMove(string sideFromJS)
        {
            if (sideFromJS != SideToMove.ToString()) SideToMove++;
        }
    }
}
