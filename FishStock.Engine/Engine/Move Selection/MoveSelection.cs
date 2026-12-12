using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using FishStock.Engine.Engine.Board;
using FishStock.Engine.Engine.SPRT;
using FishStock.Engine.Evaluation;
using FishStock.Engine.Moves;
using System.Diagnostics;

namespace FishStock.Engine.Move_Selection
{
    public class MoveSelection
    {
        public MoveList[] ML { get; set; }
        public LegalMoves Moves { get; set; }
        public Pieces Position { get; set; }
        public Evalutation Eval { get; set; }
        private Stopwatch Timer { get; set; }
        private int TimeLimitMS { get; set; }
        private readonly int NodeLimit = 2048;
        private int Nodes { get; set; }
        private bool StopSearch { get; set; }
        private string[] FenPositions { get; set; }
        public MoveSelection()
        {
            Timer = new Stopwatch();
            ML = new MoveList[128];
            Moves = new LegalMoves();
            Position = new Pieces();
            Eval = new Evalutation();
            FenPositions = new string[50];
            for (int i = 0; i < ML.Length; i++)
            {
                ML[i] = new MoveList();
            }
            for (int i = 0; i < 50; i++)
            {
                FenPositions[i] = Positions.fens[i * 23];
            }
        }

        public int AlphaBeta(int alpha, int beta, int depthleft, int ply) 
        {
            if (StopSearch) return 0;

            Nodes++;

            if ((Nodes & 2047) == 0)
            {
                if ((TimeLimitMS > 0) && (Timer.ElapsedMilliseconds > TimeLimitMS)) StopSearch = true;
            }

            int bestValue = -1000000;

            if (Position.HalfMoveClock >= 4)
            {
                int n = Position.CurrentHistoryIndex;
                for (int i = n - 2; i >= (n - Position.HalfMoveClock) && (i >= 0); i -= 2)
                {
                    if (Position.History[i].OldKey == Position.Key) return 0;
                }
            }

            if (depthleft == 0) return Eval.Evaluate(Position); //Quiesce(alpha, beta); later

            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[ply]);

            if (ML[ply].LegalMovesCount == 0)
            {
                return Moves.GenerateCheckMask(Position.WhiteToMove, Position) == 0xFFFFFFFFFFFFFFFF ? 0 : -(PieceSquareTables.MateScore - ply);
            }
            if (Position.HalfMoveClock >= 100) return 0;
            
            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                Position.MakeMove((byte)ML[ply].AllMoves[i].From, (byte)ML[ply].AllMoves[i].To, (Globals.Flags)ML[ply].AllMoves[i].Flag);
                int score = -AlphaBeta(-beta, -alpha, depthleft - 1, ply + 1);
                Position.UnmakeMove();
                if (StopSearch) return bestValue;

                if (score > bestValue)
                {
                    bestValue = score;
                    if (score > alpha)
                        alpha = score; // alpha acts like max in MiniMax
                }
                if (score >= beta) return bestValue;   //  fail soft beta-cutoff, exiting the loop here is also fine
            }
            return bestValue;
        }
        public (int, Move?) RootMove(int depth)
        {
            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[0]);
            MoveList rootMoves = ML[0];

            if(rootMoves.LegalMovesCount == 0)
            {
                return Moves.GenerateCheckMask(Position.WhiteToMove, Position) == 0xFFFFFFFFFFFFFFFF ? (0, null) : (-PieceSquareTables.MateScore, null);
            }

            int alpha = -1000000;
            int beta = 1000000;
            int bestValue = -1000000;
            Move bestMove = rootMoves.AllMoves[0];

            for (int i = 0; i < rootMoves.LegalMovesCount; i++)
            {
                Position.MakeMove((byte)rootMoves.AllMoves[i].From, (byte)rootMoves.AllMoves[i].To, (Globals.Flags)rootMoves.AllMoves[i].Flag);
                int score = -AlphaBeta(-beta, -alpha, depth - 1, 1);
                Position.UnmakeMove();
                if (StopSearch) return (bestValue, bestMove);

                if (score > bestValue)
                {
                    bestValue = score;
                    bestMove = rootMoves.AllMoves[i];
                    if (score > alpha)
                        alpha = score; // alpha acts like max in MiniMax
                }
                if (score >= beta) return (bestValue, bestMove);   //  fail soft beta-cutoff, exiting the loop here is also fine
            }
            return (bestValue, bestMove);
        }
        public (int, Move?) IterativeDeepening(int maxDepth, int timeLimit)
        {
            Timer = Stopwatch.StartNew();
            TimeLimitMS = timeLimit;
            Nodes = 0;
            StopSearch = false;
            (int, Move?) depthResult = (0, null);
            for (int depth = 1; depth <= maxDepth; depth++)
            {
                if (depth > 1 && timeLimit > 0 && Timer.ElapsedMilliseconds > timeLimit) return depthResult;
                else
                {
                    (int, Move?) newResult = RootMove(depth);
                    if (StopSearch) return depthResult;
                    depthResult = newResult;
                }
            }
            return depthResult;
        }
        public long Bench(int depth)
        {
            long totalNodes = 0;

            foreach (var pos in FenPositions)
            {
                Position.FENLoader(pos);
                IterativeDeepening(depth, 100000000);
                totalNodes += Nodes;
            }
            return totalNodes;
        }

        /*
        int Quiesce(int alpha, int beta)
        {
            int static_eval = Eval.Evaluate(Position);

            // Stand Pat
            int best_value = static_eval;
            if (best_value >= beta)
                return best_value;
            if (best_value > alpha)
                alpha = best_value;

            until(every_capture_has_been_examined)  {
                MakeCapture();
                int score = -Quiesce(-beta, -alpha);
                TakeBackMove();

                if (score >= beta)
                    return score;
                if (score > best_value)
                    best_value = score;
                if (score > alpha)
                    alpha = score;
            }

            return best_value;
        }*/
    }
}
