using FishStock.Engine.Move_Generation;

namespace FishStock.Engine.Bitboards
{
    public class Attackers
    {
        public UInt64 WhiteAttackers { get; private set; }
        public UInt64 BlackAttackers { get; private set; }
        public void CreateWhite(int row, int col, string type, UInt64 blockers)
        {
            int square = (row * 8) + col;
            switch (type)
            {
                case "rook": WhiteAttackers |= InitialiseMoves.Rook(square, blockers); break;
                case "knight": WhiteAttackers |= InitialiseMoves.Knight(square); break;
                case "bishop": WhiteAttackers |= InitialiseMoves.Bishop(square, blockers); break;
                case "queen": WhiteAttackers |= InitialiseMoves.Queen(square, blockers); break;
                case "pawn": WhiteAttackers |= InitialiseMoves.WhitePawn(square); break;
            }
        }
        public void CreateBlack(int row, int col, string type, UInt64 blockers)
        {
            int square = (row * 8) + col;
            switch (type)
            {
                case "rook": BlackAttackers |= InitialiseMoves.Rook(square, blockers); break;
                case "knight": BlackAttackers |= InitialiseMoves.Knight(square); break;
                case "bishop": BlackAttackers |= InitialiseMoves.Bishop(square, blockers); break;
                case "queen": BlackAttackers |= InitialiseMoves.Queen(square, blockers); break;
                case "pawn": BlackAttackers |= InitialiseMoves.BlackPawn(square); break;
            }
        }

    }
}
