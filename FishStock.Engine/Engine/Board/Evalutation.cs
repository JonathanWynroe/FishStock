using FishStock.Engine.Engine.Board;
using FishStock.Engine.Evaluation;
using System.Numerics;
using PieceType = FishStock.Engine.Board.Globals.PieceType;

namespace FishStock.Engine.Board
{
    public class Evalutation
    {
        private int WhiteEval = 0;
        private int BlackEval = 0;
        public int Evaluate(Pieces position)
        {
            int totalEval;
            //Setup an array for easy enumeration
            ulong[] pieceBitboards =
            [
                position.WhitePawns, position.WhiteKnights, position.WhiteBishops, position.WhiteRooks, position.WhiteQueens, position.WhiteKing,
                position.BlackPawns, position.BlackKnights, position.BlackBishops, position.BlackRooks, position.BlackQueens, position.BlackKing
            ];
            //Add all the evals for each piece bitboard
            for (int i = 0; i < pieceBitboards.Length; i++)
            {
                while (pieceBitboards[i] != 0UL)
                {
                    if(i <= 5) AddEval(true, (PieceType)(i + 1), BitOperations.TrailingZeroCount(pieceBitboards[i]));
                    else AddEval(false, (PieceType)(i - 5), BitOperations.TrailingZeroCount(pieceBitboards[i]));
                    pieceBitboards[i] &= pieceBitboards[i] - 1;
                }
            }

            totalEval = position.WhiteToMove ? (WhiteEval - BlackEval) : (BlackEval - WhiteEval);
            clearEval();

            return totalEval;
        }

        private void AddEval(bool white, PieceType piece, int square)
        {
            if (white) WhiteEval += PieceSquareTables.Material[(int)(piece - 1)] + PieceSquareTables.Tables[(int)(piece - 1)][square];
            else BlackEval += PieceSquareTables.Material[(int)(piece - 1)] + PieceSquareTables.Tables[(int)(piece - 1)][square ^ 56];
        }
        private void clearEval()
        {
            WhiteEval = 0;
            BlackEval = 0;
        } 
    }
}
