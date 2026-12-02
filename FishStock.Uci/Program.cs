using FishStock.Engine;
using FishStock.Engine.Move_Generation;
using System.Text;

while (true)
{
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
        default: TextWriter errorWriter = Console.Error; errorWriter.WriteLine("Invalid UCI input"); break;
    }
}
