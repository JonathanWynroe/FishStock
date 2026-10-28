using FishStock.Engine.Move_Generation;

namespace FishStock.Engine.Bitboards
{
    public class Attackers
    {
        public UInt64 White { get; private set; }
        public UInt64 Black { get; private set; }
        public UInt64 Overlapping { get; private set; }
        public UInt64 WhiteKing { get; private set; }
        public UInt64 BlackKing { get; private set; }
        public UInt64 WhiteRooks { get; private set; }
        public UInt64 WhiteKnights { get; private set; }
        public UInt64 WhiteBishops { get; private set; }
        public UInt64 WhiteQueens { get; private set; }
        public UInt64 WhitePawns { get; private set; }
        public UInt64 BlackRooks { get; private set; }
        public UInt64 BlackKnights { get; private set; }
        public UInt64 BlackBishops { get; private set; }
        public UInt64 BlackQueens { get; private set; }
        public UInt64 BlackPawns { get; private set; }
        public void CreateWhite(int row, int col, string type, UInt64 blockers)
        {
            int square = (row * 8) + col;
            switch (type)
            {
                case "rook": WhiteRooks |= InitialiseMoves.Rook(square, blockers); break;
                case "knight": WhiteKnights |= InitialiseMoves.Knight(square); break;
                case "bishop": WhiteBishops |= InitialiseMoves.Bishop(square, blockers); break;
                case "queen": WhiteQueens |= InitialiseMoves.Queen(square, blockers); break;
                case "pawn": WhitePawns |= InitialiseMoves.WhitePawn(square); break;
                case "king": WhiteKing |= InitialiseMoves.King(square); break;
                default: throw new ArgumentException($"Unknown piece {type}");
            }
            White = WhiteRooks | WhiteKnights | WhiteBishops | WhiteQueens | WhitePawns;
        }
        public void CreateBlack(int row, int col, string type, UInt64 blockers)
        {
            int square = (row * 8) + col;
            switch (type)
            {
                case "rook": BlackRooks |= InitialiseMoves.Rook(square, blockers); break;
                case "knight": BlackKnights |= InitialiseMoves.Knight(square); break;
                case "bishop": BlackBishops |= InitialiseMoves.Bishop(square, blockers); break;
                case "queen": BlackQueens |= InitialiseMoves.Queen(square, blockers); break;
                case "pawn": BlackPawns |= InitialiseMoves.BlackPawn(square); break;
                case "king": BlackKing |= InitialiseMoves.King(square); break;
                default: throw new ArgumentException($"Unknown piece {type}");
            }
            Black = BlackRooks | BlackKnights | BlackBishops | BlackQueens | BlackPawns;
        }
        public void DoubleCheck(int row, int col, string type, UInt64 blockers, UInt64 kingSquare, string pieceColour)
        {
            int square = (row * 8) + col;
            switch (type)
            {
                //Stupid logic - fix please
                case "rook": Overlapping ^= kingSquare & InitialiseMoves.Rook(square, blockers); break;
                case "knight": Overlapping ^= kingSquare & InitialiseMoves.Knight(square); break;
                case "bishop": Overlapping ^= kingSquare & InitialiseMoves.Bishop(square, blockers); break;
                case "queen": Overlapping ^= kingSquare & InitialiseMoves.Queen(square, blockers); break;
                case "pawn": Overlapping ^= kingSquare & (pieceColour == "white" ? InitialiseMoves.WhitePawn(square) : InitialiseMoves.BlackPawn(square)); break;
            }
            
        }

    }
}
