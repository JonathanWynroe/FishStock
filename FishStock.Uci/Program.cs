using FishStock.Engine;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using FishStock.Engine.Move_Generation;
using FishStock.Engine.Move_Selection;
using FishStock.Engine.Moves;
using System.ComponentModel.Design;
using static FishStock.Engine.Board.Globals;

MoveSelection moveSelector = new();
while (true)
{
    TextWriter commandErrorWriter = Console.Error;
    MoveList listOfMoves = new();
    LegalMoves legalMoves = new();
    InitialiseMoves.Initialise();
    string? input = Console.ReadLine();
    if(input == null) return;
    input = input.Trim();
    string[] parts = input.Split(' ');
    string command = parts[0];
    int wtime = 10000, btime = 10000, winc = 100, binc = 100, movesToGo, moveTime = 0, depth = 64, nodes, mate;

    switch (command)
    {
        case "uci": Console.WriteLine("id name FishStock\nid author Bob Dover\nuciok"); break;
        case "isready": Console.WriteLine("readyok"); break;
        case "ucinewgame": moveSelector.Position.FENLoader("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1"); break;
        case "quit": return;
        case "position":
            if (parts.Length > 1)
            {
                if (parts[1] == "startpos") moveSelector.Position.FENLoader("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
                else if (parts[1] == "fen") moveSelector.Position.FENLoader($"{string.Join(' ',parts[2..7])}");
                else commandErrorWriter.WriteLine("Invalid position input");
            }
            if (parts.Length > 8)
            {
                if (parts[8] == "moves")
                {
                    for (int i = 9; i < parts.Length; i++) //Loop through all the moves from input
                    {
                        legalMoves.CreateNewMoveList(moveSelector.Position.WhiteToMove, moveSelector.Position, listOfMoves);
                        bool whiteToMove = moveSelector.Position.WhiteToMove;
                        byte fromSquare = (byte)(((parts[i][1] - '1') * 8) + (parts[i][0] - 'a'));
                        byte toSquare = (byte)(((parts[i][3] - '1') * 8) + (parts[i][2] - 'a'));
                        bool promotion = parts[i].Length > 4;
                        bool foundMove = false;
                        Globals.Flags specificPromotionFlag = Globals.Flags.Quiet;

                        if (promotion)
                        {
                            switch (parts[i][4])
                            {
                                case 'q': specificPromotionFlag = Globals.Flags.PromoteQueen; break;
                                case 'r': specificPromotionFlag = Globals.Flags.PromoteRook; break;
                                case 'b': specificPromotionFlag = Globals.Flags.PromoteBishop; break;
                                case 'n': specificPromotionFlag = Globals.Flags.PromoteKnight; break;
                            }
                        }

                        for (int j = 0; j < listOfMoves.LegalMovesCount; j++) //Loop through all legal moves in the position
                        {
                            //Compare if move description matches legalMoves[j] and is the correct turn to make the move and add the correct flag
                            if (listOfMoves.AllMoves[j].From == fromSquare && listOfMoves.AllMoves[j].To == toSquare && ((1UL << fromSquare) & (whiteToMove ? moveSelector.Position.White: moveSelector.Position.Black)) != 0UL)
                            {
                                moveSelector.Position.MakeMove(fromSquare, toSquare, promotion ? specificPromotionFlag : (Globals.Flags)listOfMoves.AllMoves[j].Flag);
                                foundMove = true;
                            }
                        }
                        if (!foundMove) commandErrorWriter.WriteLine("No legal moves found for the given input");
                        whiteToMove = !whiteToMove;
                    }
                }
            }
            break;
        case "go":
            if (moveSelector.Position.All == 0UL)
            {
                commandErrorWriter.WriteLine("No position loaded");
                break;
            }
            
            for (int i = 1; i < parts.Length; i += 2) 
            {
                try { int.Parse(parts[i + 1]); }
                catch { commandErrorWriter.WriteLine("Invalid command format"); break; }
                switch (parts[i])
                {
                    case "wtime": wtime = int.Parse(parts[i + 1]); break;
                    case "btime": btime = int.Parse(parts[i + 1]); break;
                    case "winc": winc = int.Parse(parts[i + 1]); break;
                    case "binc": binc = int.Parse(parts[i + 1]); break;
                    case "movetime": moveTime = int.Parse(parts[i + 1]); break;
                    case "depth": depth = int.Parse(parts[i + 1]); break;
                    default: commandErrorWriter.WriteLine("Invalid 'go' command");break;
                }
            }
            if (depth != 64) moveTime = 10000000;
            Move? bestMove = moveSelector.IterativeDeepening(depth, moveTime <= 0 ? (moveSelector.Position.WhiteToMove ? (wtime/30) + winc : (btime/30) + binc) : moveTime).Item2;
            if (bestMove == null) Console.WriteLine("bestmove 0000");
            else {
                string promotionLetter = "";
                if((Flags)bestMove.Value.Flag >= Flags.PromoteQueen)
                {
                    switch ((Flags)bestMove.Value.Flag)
                    {
                        case Flags.PromoteBishop: promotionLetter = "b";break;
                        case Flags.PromoteBishopCapture: promotionLetter = "b"; break;
                        case Flags.PromoteRook: promotionLetter = "r"; break;
                        case Flags.PromoteRookCapture: promotionLetter = "r"; break;
                        case Flags.PromoteQueen: promotionLetter = "q"; break;
                        case Flags.PromoteQueenCapture: promotionLetter = "q"; break;
                        case Flags.PromoteKnight: promotionLetter = "n"; break;
                        case Flags.PromoteKnightCapture: promotionLetter = "n"; break;
                    }
                }
                Console.WriteLine($"{(char)('a' + (bestMove.Value.From % 8))}{(bestMove.Value.From / 8) + 1}{(char)('a' + (bestMove.Value.To % 8))}{(bestMove.Value.To / 8) + 1}{promotionLetter}");
            }
            break;
        default: commandErrorWriter.WriteLine("Invalid UCI input"); break;
    }
}
