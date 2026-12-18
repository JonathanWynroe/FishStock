using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using FishStock.Engine.Engine.Board;
using FishStock.Engine.Engine.SPRT;
using FishStock.Engine.Evaluation;
using FishStock.Engine.Moves;
using System.Diagnostics;
using System.Numerics;
using System.Reflection.Metadata.Ecma335;
using System.Timers;

namespace FishStock.Engine.Move_Selection
{
    public class MoveSelection
    {
        public MoveList[] ML { get; set; }
        public MoveList KillerMoves { get; set; }
        public LegalMoves Moves { get; set; }
        public Pieces Position { get; set; }
        public Evalutation Eval { get; set; }
        public TranspositionInfo[] TranspositionTable { get; set; } //Indexed by [key % TranspositionTable.Length]
        public int[] History { get; set; } //Acts as a 3D array indexed by [(side {white = 1, black = 0} * 64 + from) * 64 + to]
        private Stopwatch Timer { get; set; }
        private long SoftTimeLimit { get; set; }
        private long HardTimeLimit { get; set; }
        private readonly int MaxHistory = 16384;
        private int Nodes { get; set; }
        private bool StopSearch { get; set; }
        private string[] FenPositions { get; set; }
        public MoveSelection()
        {
            Timer = new Stopwatch();
            ML = new MoveList[128];
            KillerMoves = new MoveList();
            Moves = new LegalMoves();
            Position = new Pieces();
            Eval = new Evalutation();
            FenPositions = new string[50];
            History = new int[8192];
            TranspositionTable = new TranspositionInfo[524288];
            for (int i = 0; i < ML.Length; i++)
            {
                ML[i] = new MoveList();
            }
            for (int i = 0; i < 50; i++)
            {
                FenPositions[i] = Positions.fens[i * 23];
            }
        }
        private void UpdateMoveScore(int ply, int index, int score, bool additive)
        {
            if (additive) ML[ply].MVVLVA_MoveScores[index] += score;
            else ML[ply].MVVLVA_MoveScores[index] = score;
        }
        private bool SameMove(Move? move1, Move? move2)
        {
            if (move1 == null || move2 == null)
            {
                return false;
            }
            else
            {
                return (move1.Value.From == move2.Value.From && move1.Value.To == move2.Value.To && move1.Value.Flag == move2.Value.Flag);
            }
        }
        private void SetStopFlag()
        {
            if ((Nodes & 2047) == 0)
            {
                if ((HardTimeLimit > 0) && (Timer.ElapsedMilliseconds > HardTimeLimit)) StopSearch = true;
            }
        }
        private bool DrawByRepetition()
        {
            if (Position.HalfMoveClock >= 4)
            {
                int n = Position.CurrentHistoryIndex;
                for (int i = n - 2; i >= (n - Position.HalfMoveClock) && (i >= 0); i -= 2)
                {
                    if (Position.History[i].OldKey == Position.Key) return true;
                }
            }
            return false;
        }
        private TranspositionInfo? FindTTMove(int depth, ref int alpha, ref int beta, int ply, out bool cutoff, out int cutoffScore)
        {
            cutoff = false;
            cutoffScore = 0;

            TranspositionInfo? probed = Probe(Position.Key, ply);
            if (!probed.HasValue) return null;

            TranspositionInfo entry = probed.Value;
            if (entry.Depth >= depth)
            {
                if (entry.Bound == (byte)'E')
                {
                    cutoff = true;
                    cutoffScore = entry.Score;
                }
                else if (entry.Bound == (byte)'L')
                {
                    if (entry.Score >= beta)
                    {
                        cutoff = true;
                        cutoffScore = entry.Score;
                    }
                    else if (entry.Score > alpha)
                    {
                        alpha = entry.Score;
                    }
                }
                else if (entry.Bound == (byte)'U')
                {
                    if (entry.Score <= alpha)
                    {
                        cutoff = true;
                        cutoffScore = entry.Score;
                    }
                    else if (entry.Score < beta)
                    {
                        beta = entry.Score;
                    }
                }
            }

            return entry;
        }
        private void ScoreAndOrder(TranspositionInfo? ttMove, int ply, Move? move, bool rootMove)
        {
            MVVLVAScoring(ML[ply]);

            OrderPreviousMove(rootMove, move);

            if (ttMove.HasValue) OrderTTMoves((TranspositionInfo)ttMove, ply);

            OrderKillerMoves(ply);

            OrderButterflyHistory(ply);
        }
        private void OrderPreviousMove(bool rootMove, Move? currentBestMove)
        {
            if (rootMove && currentBestMove.HasValue)
            {
                for (int i = 0; i < ML[0].LegalMovesCount; i++)
                {
                    Move m = ML[0].AllMoves[i];

                    if (SameMove(currentBestMove, m))
                    {
                        UpdateMoveScore(0, i, 2_000_000, false);
                        break;
                    }
                }
            }
        }
        private void OrderTTMoves(TranspositionInfo ttMove, int ply)
        {
            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                Move currentMove = ML[ply].AllMoves[i];

                if (SameMove(currentMove, ttMove.Move))
                {
                    UpdateMoveScore(ply, i, 1_000_000, false);
                    break;
                }
            }
        }
        private void OrderKillerMoves(int ply)
        {
            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                Move currentMove = ML[ply].AllMoves[i];

                bool quietMove = !currentMove.IsCapture && !currentMove.IsPromotion;
                bool killerMove = KillerCheck(ply, currentMove) != null;
                bool unscoredMove = ML[ply].MVVLVA_MoveScores[i] == 0;

                if (quietMove && killerMove && unscoredMove)
                {
                    UpdateMoveScore(ply, i, score: 20_000, false);
                }
            }
        }
        private void OrderButterflyHistory(int ply)
        {
            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                Move currentMove = ML[ply].AllMoves[i];

                int side = Position.WhiteToMove ? 1 : 0;
                int index = (side * 64 + currentMove.From) * 64 + currentMove.To;

                bool quietMove = !currentMove.IsCapture && !currentMove.IsPromotion;
                bool unscoredMove = ML[ply].MVVLVA_MoveScores[i] == 0;

                if (quietMove && unscoredMove)
                {
                    UpdateMoveScore(ply, i, History[index], true);
                }
            }
        }
        private void BetaCutoff(int ply, Move currentMove, int depthLeft, int i)
        {
            KillerOrdering(ply, currentMove);

            bool quietMove = !currentMove.IsCapture && !currentMove.IsPromotion;
            if (quietMove)
            {
                int bonus = 300 * depthLeft - 250;

                UpdateHistory(Position.WhiteToMove, currentMove.From, currentMove.To, bonus);

                for (int j = 0; j < i; j++)
                {
                    Move earlier = ML[ply].AllMoves[j];

                    quietMove = !earlier.IsCapture && !earlier.IsPromotion;
                    if (quietMove)
                    {
                        UpdateHistory(Position.WhiteToMove, earlier.From, earlier.To, -bonus);
                    }
                }
            }
        }
        private int StaleOrCheckMate(int ply)
        {
            return Moves.GenerateCheckMask(Position.WhiteToMove, Position) == 0xFFFFFFFFFFFFFFFF ? 0 : -(PieceSquareTables.MateScore - ply);
        }
        private (int Score, Move? BestMove) AlphaBeta(int alpha, int beta, int depthLeft, int ply, bool zeroWindow, Move? currentBestMove = null)
        {
            bool rootMove = ply == 0;
            bool alphaRaised = false;
            TranspositionInfo? ttMove = null;

            if (depthLeft > 0)
            {
                if (StopSearch)
                {
                    return (1_000_000, rootMove ? currentBestMove : null);
                }

                Nodes++;
                SetStopFlag();

                if (!rootMove)
                {
                    ttMove = FindTTMove(depthLeft, ref alpha, ref beta, ply, out bool ttCutoff, out int ttScore);
                    if (ttCutoff) return (ttScore, null);
                }
            }
            else
            {
                if (StopSearch)
                {
                    return (1_000_000, null);
                }

                return (Quiesce(alpha, beta, ply), null);
            }

            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[ply]);

            bool noLegalMoves = ML[ply].LegalMovesCount == 0;
            if (noLegalMoves)
            {
                return (StaleOrCheckMate(ply), null);
            }

            bool draw = DrawByRepetition() || Position.HalfMoveClock >= 100;
            if (!rootMove && draw)
            {
                return (0, null);
            }

            ScoreAndOrder(ttMove, ply, currentBestMove, rootMove);

            int bestValue = -1000000;
            Move? bestMove = currentBestMove ?? ML[ply].AllMoves[0];

            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                MVVLVAOrdering(i, ML[ply]);
                Move currentMove = ML[ply].AllMoves[i];
                int score;

                Position.MakeMove((byte)currentMove.From, (byte)currentMove.To, (Globals.Flags)currentMove.Flag);

                if (i == 0 || zeroWindow)
                {
                    score = -AlphaBeta(-beta, -alpha, depthLeft - 1, ply + 1, zeroWindow).Score;
                }
                else
                {
                    score = -AlphaBeta(-alpha - 1, -alpha, depthLeft - 1, ply + 1, true).Score;

                    bool reSearch = score > alpha && score < beta && !StopSearch;
                    if (reSearch)
                    {
                        score = -AlphaBeta(-beta, -alpha, depthLeft - 1, ply + 1, false).Score;
                    }
                }

                Position.UnmakeMove();

                if (StopSearch)
                {
                    return (bestValue, rootMove ? bestMove : null);
                }

                if (score > bestValue)
                {
                    bestValue = score;
                    bestMove = currentMove;
                }

                if (score > alpha)
                {
                    alpha = score;
                    alphaRaised = true;
                }

                if (score >= beta)
                {
                    BetaCutoff(ply, currentMove, depthLeft, i);
                    break;
                }
            }

            byte bound;
            if (bestValue >= beta)
            {
                bound = (byte)'L';
            }
            else if (alphaRaised)
            {
                bound = (byte)'E';
            }
            else
            {
                bound = (byte)'U';
            }

            Store(Position.Key, bestValue, (byte)depthLeft, bound, bound == (byte)'U' ? new Move() : (bestMove ?? new Move()), ply);

            return (bestValue, rootMove ? bestMove : null);
        }
        public (int, Move?) IterativeDeepening(int maxDepth, int timeLimit, int myTime, int movesToGo, int inc)
        {
            Array.Clear(KillerMoves.AllMoves);
            Timer = Stopwatch.StartNew();
            int moveOverhead = 10;
            int safeMovesToGo = movesToGo == 0 ? 40 : movesToGo;
            (int score, Move? bestMove) depthResult = (0, null);
            Nodes = 0;
            StopSearch = false;
            int alpha, beta, baseDelta = 50;
            int moveStability = 0;

            //-------------------------------------------------Time Management-------------------------------------------------
            long usableTime = Math.Max(1, timeLimit - moveOverhead);
            long safeInc = Math.Max(0, inc);
            long averageTime = usableTime / safeMovesToGo + safeInc;
            long maximalTime = (long)(usableTime / Math.Pow(safeMovesToGo, 0.4)) + safeInc;
            averageTime = Math.Clamp(averageTime, 1, Math.Max(1, usableTime - 1));
            HardTimeLimit = Math.Clamp(maximalTime, averageTime, Math.Max(1, usableTime - 1));
            double timeScale = 1; //UpdateTimeScaling(depthResult.bestMove, depthResult.score, moveStability, depthResult.score);
            long optimalTime = (long)Math.Min(HardTimeLimit, averageTime * timeScale);
            //-------------------------------------------------Time Management-------------------------------------------------

            for (int depth = 1; depth <= maxDepth; depth++)
            {
                if (depth > 1 && timeLimit > 0 && Timer.ElapsedMilliseconds > timeLimit) return depthResult;
                else
                {
                    int lowDelta = baseDelta;
                    int highDelta = baseDelta;
                    if (depth <= 3 || depthResult.score > 99_000 || depthResult.score < -99_000)
                    {
                        alpha = -1_000_000;
                        beta = 1_000_000;
                    }
                    else
                    {
                        alpha = depthResult.score - baseDelta;
                        beta = depthResult.score + baseDelta;
                    }
                    while (true)
                    {
                        (int score, Move? bestMove) newResult = AlphaBeta(alpha, beta, depth, ply: 0, zeroWindow: false, depthResult.bestMove);

                        if (StopSearch)
                        {
                            return depthResult;
                        }

                        if(SameMove(newResult.bestMove, depthResult.bestMove))
                        {
                            moveStability++;
                        }
                        else
                        {
                            moveStability = 0;
                        }

                        if (newResult.score <= alpha)
                        {
                            lowDelta *= 2;
                            alpha = Math.Max(-1_000_000, depthResult.score - lowDelta);
                        }
                        else if (newResult.score >= beta)
                        {
                            highDelta *= 2;
                            beta = Math.Min(1_000_000, depthResult.score + highDelta);
                        }
                        else
                        {
                            depthResult = newResult;
                            break;
                        }
                    }
                }
            }
            return depthResult;
        }
        private double UpdateTimeScaling(Move bestMove, int score, int legalMovesCount, int moveStability, int previousScore)
        {
            double scale = 1.0;
            double[] moveStabilityScale = { 2.50, 1.20, 0.90, 0.80, 0.75 };
            if (legalMovesCount == 1) 
            {
                scale *= 0.2;
            }

            if(moveStability >= 4)
            {
                scale *= moveStabilityScale[4];
            }
            else
            {
                scale *= moveStabilityScale[moveStability];
            }
            bool mateScore = previousScore > 99000 && previousScore < -99000;
            if (previousScore != 0 && !mateScore)
            {
                scale *= Math.Pow(2.0, Math.Clamp(-(score - previousScore), -300, 300) / (double)300);
            }
            return scale;
        }
        private void MVVLVAScoring(MoveList moves)
        {
            for (int i = 0; i < moves.LegalMovesCount; i++)
            {
                Move m = moves.AllMoves[i];

                if (m.Flag == (ushort)(Globals.Flags.EnPassant))
                {
                    moves.MVVLVA_MoveScores[i] = 9 + 100_000;
                }
                else if (m.Flag == (ushort)(Globals.Flags.PromoteQueen) || m.Flag == (ushort)(Globals.Flags.PromoteQueenCapture))
                {
                    int victim = 0;
                    int attacker = 0;

                    if (m.IsCapture)
                    {
                        victim = (int)(Position.PieceList[(m.To)] + 1);
                        attacker = (int)(Position.PieceList[(m.From)] + 1);
                    }

                    moves.MVVLVA_MoveScores[i] = ((victim * 10) - attacker) + 100 + 100_000;
                }
                else if (m.IsCapture)
                {
                    int victim = (int)(Position.PieceList[(m.To)] + 1);
                    int attacker = (int)(Position.PieceList[(m.From)] + 1);
                    moves.MVVLVA_MoveScores[i] = ((victim * 10) - attacker) + 100_000;
                }
                else
                {
                    moves.MVVLVA_MoveScores[i] = 0;
                }

            }
        }
        private void MVVLVAOrdering(int i, MoveList moves)
        {
            int highScore = moves.MVVLVA_MoveScores[i];
            int highScoreIndex = i;
            for (int j = i + 1; j < moves.LegalMovesCount; j++)
            {
                if (moves.MVVLVA_MoveScores[j] > highScore)
                {
                    highScore = moves.MVVLVA_MoveScores[j];
                    highScoreIndex = j;
                }
            }
            if (highScoreIndex != i)
            {
                Move tempMove = moves.AllMoves[i];
                int tempScore = moves.MVVLVA_MoveScores[i];
                moves.AllMoves[i] = moves.AllMoves[highScoreIndex];
                moves.MVVLVA_MoveScores[i] = moves.MVVLVA_MoveScores[highScoreIndex];
                moves.AllMoves[highScoreIndex] = tempMove;
                moves.MVVLVA_MoveScores[highScoreIndex] = tempScore;
            }
        }
        public long Bench(int depth)
        {
            long totalNodes = 0;

            foreach (var pos in FenPositions)
            {
                Array.Clear(History);
                Array.Clear(TranspositionTable);
                Position.FENLoader(pos);
                IterativeDeepening(depth, 100_000_000, 100_000_000, 0, 0);
                totalNodes += Nodes;
            }
            return totalNodes;
        }
        //Quiesce is used to avoid the horizon effect, it searches all moves
        //at the current depth until there are no captures left
        //This avoids move chains ending one move before a potential losing capture
        private int Quiesce(int alpha, int beta, int ply)
        {
            if (StopSearch) return 1_000_000;

            Nodes++;

            SetStopFlag();

            int staticEval = Eval.Evaluate(Position);

            // Stand Pat
            int bestValue = staticEval;
            if (bestValue >= beta)
                return bestValue;
            if (bestValue > alpha)
                alpha = bestValue;

            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[ply]);
            MVVLVAScoring(ML[ply]);

            if (ML[ply].LegalMovesCount == 0) return StaleOrCheckMate(ply);

            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                MVVLVAOrdering(i, ML[ply]);

                if (ML[ply].MVVLVA_MoveScores[i] == 0) break;

                Move currentMove = ML[ply].AllMoves[i];

                Position.MakeMove((byte)currentMove.From, (byte)currentMove.To, (Globals.Flags)currentMove.Flag);
                int score = -Quiesce(-beta, -alpha, ply + 1);
                Position.UnmakeMove();

                if (score >= beta) return score;
                if (score > bestValue) bestValue = score;
                if (score > alpha) alpha = score;

            }
            return bestValue;
        }
        private TranspositionInfo? Probe(ulong key, int ply)
        {
            int index = (int)(key % (ulong)TranspositionTable.Length);
            TranspositionInfo entry = TranspositionTable[index];
            if (entry.Key != key) return null;
            //For mate scores, since they are based off of ply, adjust accordingly.
            if (entry.Score >= PieceSquareTables.MateScore - 128) entry.Score -= ply;
            else if (entry.Score <= -(PieceSquareTables.MateScore - 128)) entry.Score += ply;
            return entry;
        }
        private void Store(ulong key, int score, byte remainingDepth, byte boundType, Move bestMove, int ply)
        {
            int index = (int)(key % (ulong)TranspositionTable.Length);
            TranspositionInfo existing = TranspositionTable[index];

            if (score >= PieceSquareTables.MateScore - 128)
            {
                score += ply;
            }
            else if (score <= -(PieceSquareTables.MateScore - 128))
            {
                score -= ply;
            }

            bool sameKey = existing.Key == key;
            bool deeperOrEqual = remainingDepth >= existing.Depth;
            bool betterBoundOnSameDepth = remainingDepth == existing.Depth && boundType == (byte)'E' && existing.Bound != (byte)'E';

            if (sameKey && !deeperOrEqual && !betterBoundOnSameDepth)
            {
                return;
            }

            bool hasMove = !(bestMove.From == 0 && bestMove.To == 0 && bestMove.Flag == 0);
            if (hasMove || !sameKey)
            {
                TranspositionTable[index].Move = bestMove;
            }

            TranspositionTable[index].Key = key;
            TranspositionTable[index].Score = score;
            TranspositionTable[index].Depth = remainingDepth;
            TranspositionTable[index].Bound = boundType;
        }
        private void KillerOrdering(int ply, Move currentMove)
        {
            //Only swap killer Moves if it's a new one
            //Indexed by the ply * 2 (2 killer moves per ply) + MOD count for either an additional 1 or 0 depending on parity
            bool sameMove = (currentMove.From == KillerMoves.AllMoves[2 * ply].From) && (currentMove.To == KillerMoves.AllMoves[2 * ply].To);
            if (!currentMove.IsCapture && !currentMove.IsPromotion && !sameMove)
            {
                Move temp = KillerMoves.AllMoves[2 * ply];
                KillerMoves.AllMoves[2 * ply] = currentMove;
                KillerMoves.AllMoves[(2 * ply) + 1] = temp;
            }
        }
        private Move? KillerCheck(int ply, Move currentMove)
        {
            if ((KillerMoves.AllMoves[2 * ply].From == currentMove.From) && (KillerMoves.AllMoves[2 * ply].To == currentMove.To))
            {
                return KillerMoves.AllMoves[2 * ply];
            }

            if ((KillerMoves.AllMoves[(2 * ply) + 1].From == currentMove.From) && (KillerMoves.AllMoves[(2 * ply) + 1].To == currentMove.To))
            {
                return KillerMoves.AllMoves[(2 * ply) + 1];
            }

            return null;
        }
        private void UpdateHistory(bool whiteToMove, ushort from, ushort to, int bonus)
        {
            int clampedBonus = Math.Clamp(bonus, -MaxHistory, MaxHistory);
            int side = whiteToMove ? 1 : 0;
            int index = (side * 64 + from) * 64 + to;
            History[index] += clampedBonus - History[index] * Math.Abs(clampedBonus) / MaxHistory;
        }
    }
}