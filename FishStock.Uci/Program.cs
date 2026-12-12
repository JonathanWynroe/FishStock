using FishStock.Engine;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using FishStock.Engine.Move_Generation;
using FishStock.Engine.Move_Selection;
using FishStock.Engine.Moves;


MoveSelection moveSelector = new MoveSelection();
while (true)
{
    TextWriter commandErrorWriter = Console.Error;
    Pieces position = new Pieces();
    MoveList listOfMoves = new MoveList();
    LegalMoves legalMoves = new LegalMoves();
    InitialiseMoves.Initialise();
    string? input = Console.ReadLine();
    if(input == null) return;
    input = input.Trim();
    string[] parts = input.Split(' ');
    string command = parts[0];
    switch (command)
    {
        case "uci": Console.WriteLine("id name FishStock\nid author Bob Dover\nuciok"); break;
        case "isready": Console.WriteLine("readyok"); break;
        case "ucinewgame": break;
        case "quit": return;
        case "position":
            if (parts.Length > 1)
            {
                if (parts[1] == "startpos") position.FENLoader("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
                else if (parts[1] == "fen") position.FENLoader($"{input.Substring(13)}");
                else commandErrorWriter.WriteLine("Invalid UCI input");
            }
            if(parts.Length > 2)
            {
                legalMoves.CreateNewMoveList(input.Contains('b') ? false : true, position, listOfMoves);
                if (parts[2] == "moves")
                {
                    for (int i = 3; i < parts.Length; i++)
                    {
                        position.MakeMove((byte)((parts[i][1] - '1') * 8) + (parts[i][0] - 'a'), (byte)(((parts[i][1] - '1') * 8) + (parts[i][0] - 'a')), );
                        //listOfMoves.Add(((parts[i][1] - '1') * 8) + (parts[i][0] - 'a'), 1UL << (((parts[i][1] - '1') * 8) + (parts[i][0] - 'a')), );
                    }
                }
            }
            break;
        default: commandErrorWriter.WriteLine("Invalid UCI input"); break;
    }
}

