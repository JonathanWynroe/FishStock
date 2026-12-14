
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
        public MoveList KillerMoves { get; set; }
        public LegalMoves Moves { get; set; }
        public Pieces Position { get; set; }
        public Evalutation Eval { get; set; }
        public TranspositionInfo[] TranspositionTable { get; set; } //Indexed by [key % TranspositionTable.Length]
        public int[] History { get; set; } //Acts as a 3D array indexed by [(side {white = 1, black = 0} * 64 + from) * 64 + to]
        private Stopwatch Timer { get; set; }
        private int TimeLimitMS { get; set; }
        private readonly int NodeLimit = 2048;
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

        public int AlphaBeta(int alpha, int beta, int depthleft, int ply, bool zeroWindow)
        {
            int originalAlpha = alpha;
            TranspositionInfo? probedMove = null;
            if (depthleft > 0)
            {

                if (StopSearch) return 0;

                Nodes++;
                //After 2048 nodes searched, check if we have exceeded the time limit
                if ((Nodes & 2047) == 0)
                {
                    if ((TimeLimitMS > 0) && (Timer.ElapsedMilliseconds > TimeLimitMS)) StopSearch = true;
                }
                //Every 4 half moves (2 whites moves and 2 black moves, check if 3-fold repetition has occured
                if (Position.HalfMoveClock >= 4)
                {
                    int n = Position.CurrentHistoryIndex;
                    for (int i = n - 2; i >= (n - Position.HalfMoveClock) && (i >= 0); i -= 2)
                    {
                        if (Position.History[i].OldKey == Position.Key) return 0;
                    }
                }
                //See if we have evaluated this position in a previous search, if so, then how well?
                probedMove = Probe(Position.Key, ply);
                if (probedMove != null)
                {
                    if (probedMove.Value.Depth >= depthleft)
                    {
                        //E = we have already exactly evulated this position to the required depth or greater.
                        //L = Beta-cutoff occured so current score may be greater than already searched
                        //U = No score exceeded alpha so position is either worse or the same as current eval
                        if (probedMove.Value.Bound == 'E') return probedMove.Value.Score;
                        else if (probedMove.Value.Bound == 'L' && probedMove.Value.Score >= alpha) alpha = Math.Max(alpha, probedMove.Value.Score);
                        else if (probedMove.Value.Bound == 'U' && probedMove.Value.Score <= beta) beta = Math.Min(beta, probedMove.Value.Score);
                        //If it's already a winning move, return the score
                        if (alpha >= beta) return probedMove.Value.Score;
                    }
                }
            }
            //Set arbitrarily to -oo
            int bestValue = -1000000;
            
            if (depthleft == 0) return Quiesce(alpha, beta, ply); //Eval.Evaluate(Position);

            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[ply]);

            //-----------------------------------------Move Ordering------------------------------------------
            MVVLVAScoring(ML[ply]);
            //Begin ordering values, transposition table values first
            //as they most likely have been searched with higher accuracy and more depth
            if (probedMove.HasValue)
            {
                for (int i = 0; i < ML[ply].LegalMovesCount; i++)
                {
                    Move currentMove = ML[ply].AllMoves[i];
                    if (currentMove.From == probedMove.Value.Move.From && currentMove.To == probedMove.Value.Move.To && currentMove.Flag == probedMove.Value.Move.Flag)
                    {
                        ML[ply].MVVLVA_MoveScores[i] = 1000000;
                        break;
                    }
                }
            }
            //Then 'killer moves', silent moves that caused a beta-cutoff so may be better than other silent moves
            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                Move currentMove = ML[ply].AllMoves[i];
                if (!currentMove.IsCapture && !currentMove.IsPromotion)
                {
                    if (KillerCheck(ply, currentMove) != null && ML[ply].MVVLVA_MoveScores[i] == 0)
                    {
                        ML[ply].MVVLVA_MoveScores[i] = 20000;
                    }
                }
            }
            //Then history heuristic, order quiet moves based on if they were a cutoff
            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                Move currentMove = ML[ply].AllMoves[i];
                int side = Position.WhiteToMove ? 1 : 0;
                int index = (side * 64 + currentMove.From) * 64 + currentMove.To;
                if (!currentMove.IsCapture && !currentMove.IsPromotion && ML[ply].MVVLVA_MoveScores[i] == 0)
                {
                    ML[ply].MVVLVA_MoveScores[i] += History[index];
                }
            }
            //-----------------------------------------Move Ordering------------------------------------------

            //If no legal moves, confirm that we're in check (stalemate or checkmate)
            if (ML[ply].LegalMovesCount == 0)
            {
                return Moves.GenerateCheckMask(Position.WhiteToMove, Position) == 0xFFFFFFFFFFFFFFFF ? 0 : -(PieceSquareTables.MateScore - ply);
            }
            //If the half-move clock hasn't been reset, then no captures or pawn moves have occured so it's a draw by the 50-move rule
            if (Position.HalfMoveClock >= 100) return 0;

            Move bestMove = ML[ply].AllMoves[0];

            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                MVVLVAOrdering(i, ML[ply]);
                Move currentMove = ML[ply].AllMoves[i];
                int score;

                Position.MakeMove((byte)currentMove.From, (byte)currentMove.To, (Globals.Flags)currentMove.Flag);
                //PVS-ZWS pruning method: if it's the first move searched, due to move ordering, it's likely to exceed alpha
                //If zeroWindow, then we're searching a 1 wide "window" of moves as these moves close to alpha are most likely to exceed alpha
                if (i == 0 || zeroWindow)
                {
                    score = -AlphaBeta(-beta, -alpha, depthleft - 1, ply + 1, zeroWindow);
                }
                else
                {
                    score = -AlphaBeta(-alpha - 1, -alpha, depthleft - 1, ply + 1, true);
                    //If beats alpha & not beta, the narrow search only proved it scores at least alpha + 1,
                    //not what it scores. So search again with the full window to get its true score, which lets alpha rise correctly.
                    if (score > alpha && score < beta && !StopSearch) score = -AlphaBeta(-beta, -alpha, depthleft - 1, ply + 1, false);
                }
                Position.UnmakeMove();
                if (StopSearch) return bestValue;
                //If the current move's score is greater than our previous best score, update all highest values
                if (score > bestValue)
                {
                    bestValue = score;
                    if (score > alpha) alpha = score;
                    bestMove = currentMove;
                }
                //If current move causes a beta-cutoff (this move is worse than the best minimising move,
                //order the move into Killer -> History and give all other history-heuristic moves a negative bonus
                if (score >= beta)
                {
                    KillerOrdering(ply, currentMove);
                    if (!currentMove.IsCapture && !currentMove.IsPromotion)
                    {
                        int bonus = 300 * depthleft - 250;
                        UpdateHistory(Position.WhiteToMove, currentMove.From, currentMove.To, bonus);

                        // Malus: quiet moves searched before the cutoff move did not cut off
                        for (int j = 0; j < i; j++)
                        {
                            Move earlier = ML[ply].AllMoves[j];
                            if (!earlier.IsCapture && !earlier.IsPromotion)
                                UpdateHistory(Position.WhiteToMove, earlier.From, earlier.To, -bonus);
                        }
                    }
                    break;
                }
            }
            //Set bounds for transposition tables moves when we probe and store the move
            byte bound = 0;
            if (bestValue >= beta) bound = (byte)'L';
            else if (bestValue <= originalAlpha) bound = (byte)'U';
            else bound = (byte)'E';

            Store(Position.Key, bestValue, (byte)depthleft, bound, bound == 'U' ? new Move() : bestMove, ply);

            return bestValue;
        }
        public (int, Move?) RootMove(int depth, int alpha, int beta, Move? currentBestMove, int currentBestMoveScore)
        {
            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[0]);
            MoveList rootMoves = ML[0];
            int originalAlpha = alpha;
            TranspositionInfo? probedMove = null;

            //-----------------------------------------Move Ordering------------------------------------------
            MVVLVAScoring(rootMoves);

            //See if we have evaluated this position in a previous search, if so, then how well?
            probedMove = Probe(Position.Key, 0);
            if (probedMove.HasValue)
            {
                for (int i = 0; i < ML[0].LegalMovesCount; i++)
                {
                    Move currentMove = ML[0].AllMoves[i];
                    if (currentMove.From == probedMove.Value.Move.From && currentMove.To == probedMove.Value.Move.To && currentMove.Flag == probedMove.Value.Move.Flag)
                    {
                        ML[0].MVVLVA_MoveScores[i] = 1000000;
                        break;
                    }
                }
            }
            //Then 'killer moves', silent moves that caused a beta-cutoff so may be better than other silent moves
            for (int i = 0; i < ML[0].LegalMovesCount; i++)
            {
                Move currentMove = ML[0].AllMoves[i];
                if (!currentMove.IsCapture && !currentMove.IsPromotion)
                {
                    if (KillerCheck(0, currentMove) != null && ML[0].MVVLVA_MoveScores[i] == 0)
                    {
                        ML[0].MVVLVA_MoveScores[i] = 20000;
                    }
                }
            }
            //Then history heuristic, order quiet moves based on if they were a cutoff
            for (int i = 0; i < ML[0].LegalMovesCount; i++)
            {
                Move currentMove = ML[0].AllMoves[i];
                int side = Position.WhiteToMove ? 1 : 0;
                int index = (side * 64 + currentMove.From) * 64 + currentMove.To;
                if (!currentMove.IsCapture && !currentMove.IsPromotion && ML[0].MVVLVA_MoveScores[i] == 0)
                {
                    ML[0].MVVLVA_MoveScores[i] += History[index];
                }
            }
            //-----------------------------------------Move Ordering------------------------------------------
            if (rootMoves.LegalMovesCount == 0)
            {
                return Moves.GenerateCheckMask(Position.WhiteToMove, Position) == 0xFFFFFFFFFFFFFFFF ? (0, null) : (-PieceSquareTables.MateScore, null);
            }
            if (currentBestMove.HasValue)
            {
                for (int i = 0; i < ML[0].LegalMovesCount; i++)
                {
                    Move m = ML[0].AllMoves[i];
                    if (m.From == currentBestMove.Value.From && m.To == currentBestMove.Value.To && m.Flag == currentBestMove.Value.Flag)
                    {
                        ML[0].MVVLVA_MoveScores[i] = currentBestMoveScore;
                        break;
                    }
                }
            }
            int bestValue = -1000000;
            Move bestMove = rootMoves.AllMoves[0];

            for (int i = 0; i < rootMoves.LegalMovesCount; i++)
            {
                MVVLVAOrdering(i, ML[0]);

                Move currentMove = rootMoves.AllMoves[i];
                int score;

                Position.MakeMove((byte)currentMove.From, (byte)currentMove.To, (Globals.Flags)currentMove.Flag);

                if (i == 0)
                {
                    score = -AlphaBeta(-beta, -alpha, depth - 1, 1, false);
                }
                else
                {
                    score = -AlphaBeta(-alpha - 1, -alpha, depth - 1, 1, true);

                    if (score > alpha && score < beta)
                    {
                        // Re-search with the full window
                        score = -AlphaBeta(-beta, -alpha, depth - 1, 1, false);
                    }
                }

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
            Array.Clear(KillerMoves.AllMoves);
            Timer = Stopwatch.StartNew();
            TimeLimitMS = timeLimit;
            Nodes = 0;
            StopSearch = false;
            int alpha, beta, delta = 162, lowDelta = delta, highDelta = delta;
            (int score, Move? bestMove) depthResult = (0, null);
            for (int depth = 1; depth <= maxDepth; depth++)
            {
                if (depth > 1 && timeLimit > 0 && Timer.ElapsedMilliseconds > timeLimit) return depthResult;
                else
                {
                    if (depth <= 3 || depthResult.score > 99000 || depthResult.score < -99000)
                    {
                        alpha = -1000000;
                        beta = 1000000;
                        lowDelta = delta;
                        highDelta = delta;
                    }
                    else
                    {
                        alpha = depthResult.score - delta;
                        beta = depthResult.score + delta;
                        lowDelta = delta;
                        highDelta = delta;
                    }
                    while (true)
                    {
                        (int score, Move? bestMove) newResult = RootMove(depth, alpha, beta, depthResult.bestMove, 1000000);
                        if (StopSearch) return depthResult;
                        if (newResult.score <= alpha)
                        {
                            lowDelta *= 2;
                            alpha = Math.Max(-1000000, depthResult.score - lowDelta);
                        }
                        else if (newResult.score >= beta)
                        {
                            highDelta *= 2;
                            beta = Math.Min(1000000, depthResult.score + highDelta);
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
        private void MVVLVAScoring(MoveList moves)
        {
            for (int i = 0; i < moves.LegalMovesCount; i++)
            {

                if (moves.AllMoves[i].Flag == (ushort)(Globals.Flags.EnPassant)) moves.MVVLVA_MoveScores[i] = 9 + 100000;
                else if (moves.AllMoves[i].Flag == (ushort)(Globals.Flags.PromoteQueen) || moves.AllMoves[i].Flag == (ushort)(Globals.Flags.PromoteQueenCapture))
                {
                    int victim = 0;
                    int attacker = 0;
                    if (moves.AllMoves[i].IsCapture)
                    {
                        victim = (int)(Position.PieceList[(moves.AllMoves[i].To)] + 1);
                        attacker = (int)(Position.PieceList[(moves.AllMoves[i].From)] + 1);
                    }
                    moves.MVVLVA_MoveScores[i] = ((victim * 10) - attacker) + 100 + 100000;
                }
                else if (moves.AllMoves[i].IsCapture)
                {
                    int victim = (int)(Position.PieceList[(moves.AllMoves[i].To)] + 1);
                    int attacker = (int)(Position.PieceList[(moves.AllMoves[i].From)] + 1);
                    moves.MVVLVA_MoveScores[i] = ((victim * 10) - attacker) + 100000;
                }
                else moves.MVVLVA_MoveScores[i] = 0;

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
                IterativeDeepening(depth, 100000000);
                totalNodes += Nodes;
            }
            return totalNodes;
        }
        //Quiesce is used to avoid the horizon effect, it searches all moves
        //at the current depth until there are no captures left
        //This avoids move chains ending one move before a potential losing capture
        int Quiesce(int alpha, int beta, int ply)
        {
            if (StopSearch) return 0;

            Nodes++;

            if ((Nodes & 2047) == 0)
            {
                if ((TimeLimitMS > 0) && (Timer.ElapsedMilliseconds > TimeLimitMS)) StopSearch = true;
            }

            int staticEval = Eval.Evaluate(Position);

            // Stand Pat
            int bestValue = staticEval;
            if (bestValue >= beta)
                return bestValue;
            if (bestValue > alpha)
                alpha = bestValue;

            Moves.CreateNewMoveList(Position.WhiteToMove, Position, ML[ply]);
            MVVLVAScoring(ML[ply]);

            if (ML[ply].LegalMovesCount == 0)
            {
                return Moves.GenerateCheckMask(Position.WhiteToMove, Position) == 0xFFFFFFFFFFFFFFFF ? 0 : -(PieceSquareTables.MateScore - ply);
            }

            for (int i = 0; i < ML[ply].LegalMovesCount; i++)
            {
                MVVLVAOrdering(i, ML[ply]);

                if (ML[ply].MVVLVA_MoveScores[i] == 0) break;

                Position.MakeMove((byte)ML[ply].AllMoves[i].From, (byte)ML[ply].AllMoves[i].To, (Globals.Flags)ML[ply].AllMoves[i].Flag);
                int score = -Quiesce(-beta, -alpha, ply + 1);
                Position.UnmakeMove();

                if (score >= beta) return score;
                if (score > bestValue) bestValue = score;
                if (score > alpha) alpha = score;

            }
            return bestValue;
        }
        public TranspositionInfo? Probe(ulong key, int ply)
        {
            int index = (int)(key % (ulong)TranspositionTable.Length);
            TranspositionInfo entry = TranspositionTable[index];
            if (entry.Key != key) return null;
            //For mate scores, since they are based off of ply, adjust accordingly.
            if (entry.Score >= PieceSquareTables.MateScore - 128) entry.Score -= ply;
            else if (entry.Score <= -(PieceSquareTables.MateScore - 128)) entry.Score += ply;
            return entry;
        }
        public void Store(ulong key, int score, byte remainingDepth, byte boundType, Move bestMove, int ply)
        {
            int index = (int)(key % (ulong)TranspositionTable.Length);
            TranspositionInfo? existingEntry = TranspositionTable[index];
            if (score >= PieceSquareTables.MateScore - 128) score += ply;
            else if (score <= -(PieceSquareTables.MateScore - 128)) score -= ply;
            bool emptyMove = bestMove.From == 0 && bestMove.To == 0;
            bool sameKey = existingEntry.HasValue && existingEntry.Value.Key == key;
            if (!(emptyMove && sameKey)) TranspositionTable[index].Move = bestMove;
            TranspositionTable[index].Bound = boundType;
            TranspositionTable[index].Depth = remainingDepth;
            TranspositionTable[index].Key = key;
            TranspositionTable[index].Score = score;
        }
        public void KillerOrdering(int ply, Move currentMove)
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
        public Move? KillerCheck(int ply, Move currentMove)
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
        public void UpdateHistory(bool whiteToMove, ushort from, ushort to, int bonus)
        {
            int clampedBonus = Math.Clamp(bonus, -MaxHistory, MaxHistory);
            int side = whiteToMove ? 1 : 0;
            int index = (side * 64 + from) * 64 + to;
            History[index] += clampedBonus - History[index] * Math.Abs(clampedBonus) / MaxHistory;
        }
    }
}