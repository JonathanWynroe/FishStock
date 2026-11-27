using Microsoft.AspNetCore.Mvc;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Move_Generation;
using FishStock.Engine.Moves;
using System.Numerics;
using System.Text;
using FishStock.Engine.Board;

namespace FishStock.wwwroot.Controllers
{
    // TEMPORARY test page. Delete this file before publishing the site.
    //   /api/debug?fen=4r1k1/8/8/8/8/8/4R3/4K3 w - -     shows one position and its generated moves
    //   /api/debug/test                                   runs every built-in position and checks the move counts
    //   /api/debug/attacktest                             tests AttackedSquareTest
    // FEN fields: pieces, side to move (w/b), castling (KQkq or -), en passant square (e.g. d6 or -).
    // The old "ep" query parameter still works and overrides the 4th FEN field.
    [Route("api/[controller]")]
    [ApiController]
    public class DebugController : ControllerBase
    {
        private sealed class Setup
        {
            public Pieces Position = null!;
            public LegalMoves Real = null!;
            public bool WhiteToMove;
            public List<(bool white, Globals.PieceType type, int row, int col)> Parsed = new();
            public ulong CheckMask;
            public ulong[] Pins = null!;
            public List<Move> Moves = new();
            public string? GenerationError;
        }

        [HttpGet]
        public IActionResult Get([FromQuery] string fen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -", [FromQuery] string ep = "")
        {
            string? error = Build(fen, ep, out Setup s);
            if (error != null) return BadRequest(error);
            Generate(s);

            var sb = new StringBuilder();
            var pos = s.Position;
            bool white = s.WhiteToMove;
            sb.AppendLine($"Side to move: {(white ? "white" : "black")}");
            sb.AppendLine($"Castling rights value: {pos.CastlingRights} (1 = white short, 2 = white long, 4 = black short, 8 = black long)");
            sb.AppendLine();

            // The board is drawn from position.PieceList, not from the parsed FEN, so a wrong board shows up here
            sb.AppendLine("Position (read back from the Pieces object)");
            for (int r = 7; r >= 0; r--)
            {
                sb.Append(r + 1).Append("  ");
                for (int c = 0; c < 8; c++)
                {
                    int sq = r * 8 + c;
                    Globals.PieceType t = pos.PieceList[sq];
                    char ch = (byte)t == 6 ? '.' : "pnbrqk"[(byte)t];
                    if ((byte)t != 6 && ((pos.White >> sq) & 1UL) != 0UL) ch = char.ToUpper(ch);
                    sb.Append(ch).Append(' ');
                }
                sb.AppendLine();
            }
            sb.AppendLine("   a b c d e f g h");
            sb.AppendLine();

            // A king is in check when the other colour attacks its square (real occupancy)
            bool whiteInCheck = Attacked(s, true, BitOperations.TrailingZeroCount(pos.WhiteKing), false);
            bool blackInCheck = Attacked(s, false, BitOperations.TrailingZeroCount(pos.BlackKing), false);
            sb.AppendLine($"White in check: {whiteInCheck}    Black in check: {blackInCheck}");
            sb.AppendLine();

            Grid(sb, "Check mask (all X = no check, empty = double check)", s.CheckMask);
            bool anyPin = false;
            for (int i = 0; i < 64; i++)
            {
                if (s.Pins[i] == 0UL) continue;
                anyPin = true;
                Grid(sb, $"Pin line: the piece on {SquareName(i)} may only move along", s.Pins[i]);
            }
            if (!anyPin) sb.AppendLine("No pinned pieces\n");

            // ---------- The generated moves ----------
            if (s.GenerationError != null) sb.AppendLine($"GENERATION THREW: {s.GenerationError}\n");
            sb.AppendLine($"Generated moves: {s.Moves.Count}");
            foreach (var m in s.Moves.OrderBy(m => m.From).ThenBy(m => m.To))
                sb.AppendLine($"  {MoveName(m)}   {FlagName(m)}");
            sb.AppendLine();

            // ---------- Sanity checks on the list ----------
            ulong own = white ? pos.White : pos.Black;
            ulong enemy = white ? pos.Black : pos.White;
            sb.AppendLine("Move list checks");
            sb.AppendLine($"No exception while generating: {PassFail(s.GenerationError == null)}");
            sb.AppendLine($"Every move starts on a piece of the side to move: {PassFail(s.Moves.All(m => ((own >> m.From) & 1UL) != 0UL))}");
            sb.AppendLine($"No move lands on a piece of its own side: {PassFail(s.Moves.All(m => ((own >> m.To) & 1UL) == 0UL))}");
            sb.AppendLine($"No duplicate moves: {PassFail(s.Moves.Select(m => (m.From, m.To, m.Flag)).Distinct().Count() == s.Moves.Count)}");
            sb.AppendLine($"Capture flag matches the board (enemy piece on the target, or en passant): {PassFail(s.Moves.All(m => m.IsCapture == ((((enemy >> m.To) & 1UL) != 0UL) || m.Flag == 5)))}");
            sb.AppendLine($"Double pushes move exactly two ranks: {PassFail(s.Moves.Where(m => m.Flag == 1).All(m => Math.Abs(m.To - m.From) == 16))}");
            sb.AppendLine($"Castling moves start on the king and have the right flag: {PassFail(s.Moves.Where(m => m.Flag == 2 || m.Flag == 3).All(m => ((white ? pos.WhiteKing : pos.BlackKing) >> m.From & 1UL) != 0UL && ((m.Flag == 2 && m.To % 8 == 6) || (m.Flag == 3 && m.To % 8 == 2))))}");
            sb.AppendLine($"Pawn moves onto the last rank are all promotions: {PassFail(s.Moves.Where(m => pos.PieceList[m.From] == 0 && (m.To / 8 == 0 || m.To / 8 == 7)).All(m => m.IsPromotion))}");
            sb.AppendLine($"King moves go one square: {PassFail(s.Moves.Where(m => (byte)pos.PieceList[m.From] == 5 && m.Flag != 2 && m.Flag != 3).All(m => Math.Max(Math.Abs(m.From % 8 - m.To % 8), Math.Abs(m.From / 8 - m.To / 8)) == 1))}");
            sb.AppendLine();

            // ---------- Hash and board-state checks (Key = pieces only for now) ----------
            sb.AppendLine("Hash and board checks");
            sb.AppendLine($"Key: 0x{pos.Key:X16}");
            bool boardMatches = s.Parsed.All(p =>
                pos.PieceList[p.row * 8 + p.col] == p.type &&
                ((((p.white ? pos.White : pos.Black) >> (p.row * 8 + p.col)) & 1UL) != 0UL));
            sb.AppendLine($"Pieces object matches the FEN square by square: {PassFail(boardMatches)}");
            sb.AppendLine($"All == White | Black: {PassFail(pos.All == (pos.White | pos.Black))}");

            var other = new Pieces();
            for (int i = s.Parsed.Count - 1; i >= 0; i--)
            {
                var p = s.Parsed[i];
                other.PutPiece(p.white, p.type, 1UL << (p.row * 8 + p.col));
            }
            sb.AppendLine($"Pieces placed in reverse order give same Key: {PassFail(other.Key == pos.Key)}");
            ulong keyBefore = other.Key;
            foreach (var p in s.Parsed)
                other.RemovePiece(p.white, p.type, 1UL << (p.row * 8 + p.col));
            sb.AppendLine($"After removing every piece, Key is 0 and All is 0: {PassFail(other.Key == 0UL && other.All == 0UL)}");
            foreach (var p in s.Parsed)
                other.PutPiece(p.white, p.type, 1UL << (p.row * 8 + p.col));
            sb.AppendLine($"After putting them back, Key restored: {PassFail(other.Key == keyBefore)}");

            sb.AppendLine($"EnPassantKey(none) is 0: {PassFail(ZobristRandoms.EnPassantKey(0UL) == 0UL)}");
            sb.AppendLine($"EnPassantKey(a3) != EnPassantKey(none): {PassFail(ZobristRandoms.EnPassantKey(1UL << 16) != ZobristRandoms.EnPassantKey(0UL))}");
            sb.AppendLine($"EnPassantKey(e3) == EnPassantKey(e6): {PassFail(ZobristRandoms.EnPassantKey(1UL << 44) == ZobristRandoms.EnPassantKey(1UL << 20))}");
            sb.AppendLine();

            // ---------- Attacked squares, built by asking AttackedSquareTest about all 64 squares ----------
            Grid(sb, "Squares attacked by white", AttackGrid(s, true, false));
            Grid(sb, "Squares attacked by black", AttackGrid(s, false, false));
            Grid(sb, "Squares attacked by black with the white king removed from the board (white king danger squares)", AttackGrid(s, false, true));
            Grid(sb, "Squares attacked by white with the black king removed from the board (black king danger squares)", AttackGrid(s, true, true));
            Grid(sb, "EnPassant target", pos.EnPassant);

            return Content(sb.ToString(), "text/plain");
        }

        // Runs every built-in position and compares the number of generated moves with the expected number.
        // Expected values: Chess Programming Wiki perft results (depth 1, from memory) and hand counts for the small positions.
        // If one fails, set the position up on a real board and count by hand before blaming the code.
        [HttpGet("test")]
        public IActionResult Test()
        {
            var cases = new (string name, string fen, int expected)[]
            {
                ("Start position, white", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -", 20),
                ("Start position, black", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR b KQkq -", 20),
                ("Kiwipete (castling, pins, captures)", "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq -", 48),
                ("CPW position 3 (en passant pin, checks)", "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - -", 14),
                ("CPW position 4, white", "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq -", 6),
                ("CPW position 4, black (mirrored)", "r2q1rk1/pP1p2pp/Q4n2/bbp1p3/Np6/1B3NBn/pPPP1PPP/R3K2R b KQ -", 6),
                ("CPW position 6", "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - -", 46),
                ("Bare kings (hand count: 5)", "4k3/8/8/8/8/8/8/4K3 w - -", 5),
                ("Both castles plus rook moves (hand count: 10 + 9 + 5 king + 2 castles)", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq -", 26),
                ("In check, castling must be refused (hand count: 4 king moves)", "4r2k/8/8/8/8/8/8/R3K2R w KQ -", 4),
                ("Pinned rook moves only along the pin (hand count: 6 rook + 4 king)", "4r1k1/8/8/8/8/8/4R3/4K3 w - -", 10),
                ("En passant available (hand count: push + ep + 5 king)", "4k3/8/8/3pP3/8/8/8/4K3 w - d6", 7),
                ("En passant exposes king along the rank, so it is illegal (hand count: b6 + 3 king)", "8/8/8/KPp4r/8/8/8/7k w - c6", 4),
                ("CPW position 5 (promotion capture)", "rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8", 44),
            };

            var sb = new StringBuilder();
            int passed = 0;
            foreach (var (name, fen, expected) in cases)
            {
                string? error = Build(fen, "", out Setup s);
                if (error != null) { sb.AppendLine($"ERROR  {name}: {error}\n"); continue; }
                Generate(s);
                ulong own = s.WhiteToMove ? s.Position.White : s.Position.Black;
                bool listOk =
                    s.Moves.All(m => ((own >> m.From) & 1UL) != 0UL && ((own >> m.To) & 1UL) == 0UL)
                    && s.Moves.Select(m => (m.From, m.To, m.Flag)).Distinct().Count() == s.Moves.Count
                    && s.Moves.Where(m => (byte)s.Position.PieceList[m.From] == 5 && m.Flag != 2 && m.Flag != 3)
                              .All(m => Math.Max(Math.Abs(m.From % 8 - m.To % 8), Math.Abs(m.From / 8 - m.To / 8)) == 1);
                bool ok = s.GenerationError == null && s.Moves.Count == expected && listOk;
                if (ok) passed++;
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: expected {expected}, got {s.Moves.Count}");
                if (!ok)
                {
                    sb.AppendLine($"      {fen}");
                    if (s.GenerationError != null) sb.AppendLine($"      THREW: {s.GenerationError}");
                    if (!listOk) sb.AppendLine("      the move list failed the own-piece, duplicate or king-distance check");
                    sb.AppendLine("      " + string.Join(" ", s.Moves.OrderBy(m => m.From).ThenBy(m => m.To).Select(m => MoveName(m) + (m.Flag == 0 ? "" : "/" + m.Flag))));
                }
            }
            sb.Insert(0, $"{passed} of {cases.Length} positions passed (move shown as e2e4/flag number when not a quiet move)\n\n");
            return Content(sb.ToString(), "text/plain");
        }

        // ---------- Shared setup and generation ----------

        // Parses the FEN and builds the same objects the engine will use. Returns an error message, or null if it worked.
        private static string? Build(string fen, string ep, out Setup setup)
        {
            setup = new Setup();
            InitialiseMoves.Initialise(); // safe to call again, it only runs once

            var parts = fen.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "Empty position";
            bool whiteToMove = parts.Length < 2 || parts[1] != "b";
            var ranks = parts[0].Split('/');
            if (ranks.Length != 8) return "The position needs 8 ranks separated by '/'";

            for (int i = 0; i < 8; i++)
            {
                int row = 7 - i; // the text starts at rank 8, your row 0 is rank 1
                int col = 0;
                foreach (char ch in ranks[i])
                {
                    if (char.IsDigit(ch)) { col += ch - '0'; continue; }
                    Globals.PieceType type = char.ToLower(ch) switch
                    {
                        'p' => Globals.PieceType.Pawn,
                        'r' => Globals.PieceType.Rook,
                        'n' => Globals.PieceType.Knight,
                        'b' => Globals.PieceType.Bishop,
                        'q' => Globals.PieceType.Queen,
                        'k' => Globals.PieceType.King,
                        _ => (Globals.PieceType)7
                    };
                    if (type == (Globals.PieceType)7 || col > 7) return $"Problem with '{ch}' in rank {8 - i}";
                    setup.Parsed.Add((char.IsUpper(ch), type, row, col));
                    col++;
                }
            }
            if (setup.Parsed.Count(p => p.white && p.type == Globals.PieceType.King) != 1 ||
                setup.Parsed.Count(p => !p.white && p.type == Globals.PieceType.King) != 1)
                return "Each side needs exactly one king";

            var position = new Pieces();
            var real = new LegalMoves();
            foreach (var p in setup.Parsed) position.PutPiece(p.white, p.type, 1UL << (p.row * 8 + p.col));

            // Castling rights from the third FEN field ("KQkq", "Kq", "-"). Missing field = no rights.
            byte rights = 0;
            if (parts.Length >= 3)
            {
                if (parts[2].Contains('K')) rights |= 1;   // white short
                if (parts[2].Contains('Q')) rights |= 2;   // white long
                if (parts[2].Contains('k')) rights |= 4;   // black short
                if (parts[2].Contains('q')) rights |= 8;   // black long
            }
            position.CastlingRights = rights;

            // En passant square: the "ep" query parameter wins, otherwise the 4th FEN field
            if (ep.Length == 0 && parts.Length >= 4 && parts[3] != "-") ep = parts[3];
            if (ep.Length != 0)
            {
                // The target is on rank 6 when white is to move (black just double pushed), rank 3 when black is to move
                if (ep.Length != 2 || ep[0] < 'a' || ep[0] > 'h' || ep[1] != (whiteToMove ? '6' : '3'))
                    return $"En passant square '{ep}' is not valid with {(whiteToMove ? "white" : "black")} to move";
                int epSq = (ep[1] - '1') * 8 + (ep[0] - 'a');
                if (whiteToMove) position.CreateEnPassant(1UL << (epSq - 8), false);
                else position.CreateEnPassant(1UL << (epSq + 8), true);
            }

            setup.Position = position;
            setup.Real = real;
            setup.WhiteToMove = whiteToMove;
            return null;
        }

        // Runs every generator exactly as the future generate-all method will, into one shared list.
        private static void Generate(Setup s)
        {
            var pos = s.Position;
            bool white = s.WhiteToMove;
            var list = new MoveList();
            try
            {
                s.CheckMask = s.Real.GenerateCheckMask(white, pos);
                s.Pins = s.Real.Pinned(white, pos);
                s.Real.Knight(white, pos, s.CheckMask, s.Pins, list);
                s.Real.Rook(white, pos, s.CheckMask, s.Pins, list);
                s.Real.Bishop(white, pos, s.CheckMask, s.Pins, list);
                s.Real.Queen(white, pos, s.CheckMask, s.Pins, list);
                s.Real.Pawn(white, pos, s.CheckMask, s.Pins, list);
                s.Real.Castle(white, pos, list);
                s.Real.King(white, pos, list);
            }
            catch (Exception ex)
            {
                s.GenerationError = $"{ex.GetType().Name}: {ex.Message}";
            }
            s.Pins ??= new ulong[64];

            for (int i = 0; i < list.LegalMovesCount; i++) s.Moves.Add(list.AllMoves[i]);
        }

        // ---------- Output helpers ----------

        private static string PassFail(bool ok) => ok ? "PASS" : "FAIL";

        private static string MoveName(Move m) => $"{SquareName(m.From)}{SquareName(m.To)}";

        private static string FlagName(Move m) => ((Globals.Flags)m.Flag).ToString();

        // Draws a bitboard as an 8x8 board with rank 8 at the top. X = bit is on.
        private static void Grid(StringBuilder sb, string title, UInt64 bitboard)
        {
            sb.AppendLine($"{title}   (0x{bitboard:X16})");
            for (int r = 7; r >= 0; r--)
            {
                sb.Append(r + 1).Append("  ");
                for (int c = 0; c < 8; c++)
                    sb.Append(((bitboard >> (r * 8 + c)) & 1UL) != 0UL ? "X " : ". ");
                sb.AppendLine();
            }
            sb.AppendLine("   a b c d e f g h");
            sb.AppendLine();
        }

        private static string SquareName(int square) => $"{(char)('a' + square % 8)}{square / 8 + 1}";

        // Calls the method under test.
        // whiteToMove = the colour of the king that would stand on the square, so the attackers are the other colour.
        // The method returns true when the square is attacked.
        // minusKing = true passes the occupancy with that king removed.
        private static bool Attacked(Setup s, bool whiteToMove, int square, bool minusKing)
        {
            ulong occupancy = s.Position.All;
            if (minusKing) occupancy &= ~(whiteToMove ? s.Position.WhiteKing : s.Position.BlackKing);
            return s.Real.IsSquareAttacked(whiteToMove, s.Position, square, occupancy);
        }

        // Every square the given colour attacks, built by asking AttackedSquareTest about all 64 squares.
        private static ulong AttackGrid(Setup s, bool attackerIsWhite, bool minusKing)
        {
            ulong result = 0UL;
            for (int sq = 0; sq < 64; sq++)
                if (Attacked(s, !attackerIsWhite, sq, minusKing)) result |= 1UL << sq;
            return result;
        }

        // An independent reference: every square the given colour attacks, worked out with the slow
        // step-by-step generators in CreateAllMoves. It uses none of the magic tables or AttackedSquareTest.
        private static ulong SlowAttacks(Setup s, bool attackerIsWhite, ulong occupancy)
        {
            ulong result = 0UL;
            foreach (var p in s.Parsed)
            {
                if (p.white != attackerIsWhite) continue;
                int sq = p.row * 8 + p.col;
                result |= p.type switch
                {
                    Globals.PieceType.Pawn => attackerIsWhite ? CreateAllMoves.WhitePawn(sq) : CreateAllMoves.BlackPawn(sq),
                    Globals.PieceType.Knight => CreateAllMoves.Knight(sq),
                    Globals.PieceType.Bishop => CreateAllMoves.Bishop(sq, occupancy),
                    Globals.PieceType.Rook => CreateAllMoves.Rook(sq, occupancy),
                    Globals.PieceType.Queen => CreateAllMoves.Rook(sq, occupancy) | CreateAllMoves.Bishop(sq, occupancy),
                    _ => CreateAllMoves.King(sq)
                };
            }
            return result;
        }

        // Visit /api/debug/attacktest
        // whiteToMove = the side whose king would stand on the square, so the attacker is the other colour.
        [HttpGet("attacktest")]
        public IActionResult AttackTest()
        {
            var sb = new StringBuilder();

            // ---------- Part 1: hand-checked cases ----------
            const string start = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq -";
            var cases = new (string name, string fen, bool whiteToMove, string square, bool minusKing, bool expected)[]
            {
                ("Start: black pawns attack e6", start, true, "e6", false, true),
                ("Start: black attacks nothing on e4", start, true, "e4", false, false),
                ("Start: white pawns attack e3", start, false, "e3", false, true),
                ("Start: white attacks nothing on e5", start, false, "e5", false, false),
                ("Start: e7 is attacked although black's own pieces stand around it", start, true, "e7", false, true),

                ("Knight d4 attacks e2", "4k3/8/8/8/3n4/8/8/4K3 w - -", true, "e2", false, true),
                ("Knight d4 does not attack e3", "4k3/8/8/8/3n4/8/8/4K3 w - -", true, "e3", false, false),

                ("White pawn e4 attacks d5", "4k3/8/8/8/4P3/8/8/4K3 w - -", false, "d5", false, true),
                ("White pawn e4 attacks f5", "4k3/8/8/8/4P3/8/8/4K3 w - -", false, "f5", false, true),
                ("White pawn e4 does not attack e5 (a push is not an attack)", "4k3/8/8/8/4P3/8/8/4K3 w - -", false, "e5", false, false),
                ("White pawn e4 does not attack backwards on d3", "4k3/8/8/8/4P3/8/8/4K3 w - -", false, "d3", false, false),

                ("Black pawn e5 attacks d4", "4k3/8/8/4p3/8/8/8/4K3 w - -", true, "d4", false, true),
                ("Black pawn e5 attacks f4", "4k3/8/8/4p3/8/8/8/4K3 w - -", true, "f4", false, true),
                ("Black pawn e5 does not attack e4", "4k3/8/8/4p3/8/8/8/4K3 w - -", true, "e4", false, false),
                ("Black pawn e5 does not attack backwards on d6", "4k3/8/8/4p3/8/8/8/4K3 w - -", true, "d6", false, false),

                ("Rook e8 attacks e4 down an open file", "4r1k1/8/8/8/8/4P3/8/4K3 w - -", true, "e4", false, true),
                ("Rook e8 attacks the pawn on e3 (first blocker)", "4r1k1/8/8/8/8/4P3/8/4K3 w - -", true, "e3", false, true),
                ("Rook e8 is blocked by the pawn, so e2 is safe", "4r1k1/8/8/8/8/4P3/8/4K3 w - -", true, "e2", false, false),

                ("Bishop d4 attacks f2", "4k3/8/8/8/3b4/8/8/4K3 w - -", true, "f2", false, true),
                ("Bishop d4 attacks e3", "4k3/8/8/8/3b4/8/8/4K3 w - -", true, "e3", false, true),
                ("Bishop d4 does not attack d3", "4k3/8/8/8/3b4/8/8/4K3 w - -", true, "d3", false, false),

                ("Black king e8 attacks e7", "4k3/8/8/8/8/8/8/4K3 w - -", true, "e7", false, true),
                ("Black king e8 does not attack e6", "4k3/8/8/8/8/8/8/4K3 w - -", true, "e6", false, false),
                ("White king e1 attacks e2", "4k3/8/8/8/8/8/8/4K3 w - -", false, "e2", false, true),
                ("White king e1 does not attack e3", "4k3/8/8/8/8/8/8/4K3 w - -", false, "e3", false, false),

                ("King on e2 shields e1 from the e8 rook (real occupancy)", "4r1k1/8/8/8/8/8/4K3/8 w - -", true, "e1", false, false),
                ("King on e2 no longer shields e1 once it is removed", "4r1k1/8/8/8/8/8/4K3/8 w - -", true, "e1", true, true),
                ("Black king e7 shields e8 from the e1 rook (real occupancy)", "8/4k3/8/8/8/8/8/4RK2 b - -", false, "e8", false, false),
                ("Black king e7 no longer shields e8 once it is removed", "8/4k3/8/8/8/8/8/4RK2 b - -", false, "e8", true, true),

                ("Only the moving side's king is removed: black king still blocks the a8 rook on h8", "r3k3/8/8/8/8/8/8/4K3 w - -", true, "h8", true, false),
                ("Sanity check for the case above: the a8 rook does attack d8", "r3k3/8/8/8/8/8/8/4K3 w - -", true, "d8", true, true),
            };

            int passed = 0;
            sb.AppendLine("Part 1: hand-checked cases");
            foreach (var c in cases)
            {
                string? error = Build(c.fen, "", out Setup s);
                if (error != null) { sb.AppendLine($"ERROR  {c.name}: {error}"); continue; }
                int sq = (c.square[1] - '1') * 8 + (c.square[0] - 'a');
                try
                {
                    bool got = Attacked(s, c.whiteToMove, sq, c.minusKing);
                    bool ok = got == c.expected;
                    if (ok) passed++;
                    sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {c.name}: expected {c.expected}, got {got}");
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"THREW  {c.name}: {ex.GetType().Name}: {ex.Message}");
                }
            }
            sb.Insert(0, $"Part 1: {passed} of {cases.Length} hand-checked cases passed\n");
            sb.AppendLine();

            // ---------- Part 2: every square, both colours, against the slow reference ----------
            var fens = new[]
            {
                start,
                "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq -",
                "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - -",
                "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq -",
                "rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8",
                "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - -",
                "4r1k1/8/8/8/8/8/4R3/4K3 w - -",
                "4r2k/8/8/8/8/8/8/R3K2R w KQ -",
                "r3k2r/8/8/8/8/8/8/R3K2R w KQkq -",
                "4k3/8/8/3pP3/8/8/8/4K3 w - d6",
            };
            int comparisons = 0, mismatches = 0;
            var mismatchLines = new List<string>();
            foreach (var fen in fens)
            {
                string? error = Build(fen, "", out Setup s);
                if (error != null) { sb.AppendLine($"ERROR  {fen}: {error}"); continue; }
                foreach (bool movingWhite in new[] { true, false })
                {
                    foreach (bool minusKing in new[] { false, true })
                    {
                        ulong occupancy = s.Position.All;
                        if (minusKing) occupancy &= ~(movingWhite ? s.Position.WhiteKing : s.Position.BlackKing);
                        ulong reference = SlowAttacks(s, !movingWhite, occupancy);
                        for (int sq = 0; sq < 64; sq++)
                        {
                            bool expected = ((reference >> sq) & 1UL) != 0UL;
                            bool got = Attacked(s, movingWhite, sq, minusKing);
                            comparisons++;
                            if (got != expected)
                            {
                                mismatches++;
                                if (mismatchLines.Count < 15)
                                    mismatchLines.Add($"  {fen} | {(movingWhite ? "black" : "white")} attacks {SquareName(sq)} | {(minusKing ? "moving king removed" : "real occupancy")}: got {got}, slow reference says {expected}");
                            }
                        }
                    }
                }
            }
            sb.AppendLine($"Part 2: {comparisons - mismatches} of {comparisons} comparisons with the slow reference agree ({fens.Length} positions x 64 squares x 2 colours x 2 occupancies)");
            foreach (var line in mismatchLines) sb.AppendLine(line);
            if (mismatches > mismatchLines.Count) sb.AppendLine($"  ... and {mismatches - mismatchLines.Count} more");

            return Content(sb.ToString(), "text/plain");
        }
        // ---------- FEN loader tests: visit /api/debug/fentest ----------

        private static Pieces? TryLoad(string fen, out string? error, Pieces? into = null)
        {
            var p = into ?? new Pieces();
            try { p.FENLoader(fen); error = null; return p; }
            catch (Exception ex) { error = $"{ex.GetType().Name}: {ex.Message}"; return null; }
        }

        // Differences in the piece placement only
        private static List<string> PieceDifferences(Pieces a, Pieces b)
        {
            var d = new List<string>();
            void Cmp(string name, ulong x, ulong y) { if (x != y) d.Add($"{name}: 0x{x:X16} vs 0x{y:X16}"); }
            Cmp("WhitePawns", a.WhitePawns, b.WhitePawns);
            Cmp("WhiteKnights", a.WhiteKnights, b.WhiteKnights);
            Cmp("WhiteBishops", a.WhiteBishops, b.WhiteBishops);
            Cmp("WhiteRooks", a.WhiteRooks, b.WhiteRooks);
            Cmp("WhiteQueens", a.WhiteQueens, b.WhiteQueens);
            Cmp("WhiteKing", a.WhiteKing, b.WhiteKing);
            Cmp("BlackPawns", a.BlackPawns, b.BlackPawns);
            Cmp("BlackKnights", a.BlackKnights, b.BlackKnights);
            Cmp("BlackBishops", a.BlackBishops, b.BlackBishops);
            Cmp("BlackRooks", a.BlackRooks, b.BlackRooks);
            Cmp("BlackQueens", a.BlackQueens, b.BlackQueens);
            Cmp("BlackKing", a.BlackKing, b.BlackKing);
            Cmp("White", a.White, b.White);
            Cmp("Black", a.Black, b.Black);
            Cmp("All", a.All, b.All);
            for (int sq = 0; sq < 64; sq++)
                if (a.PieceList[sq] != b.PieceList[sq]) d.Add($"PieceList[{SquareName(sq)}]: {a.PieceList[sq]} vs {b.PieceList[sq]}");
            return d;
        }

        // Differences in everything the loader sets
        private static List<string> StateDifferences(Pieces a, Pieces b)
        {
            var d = PieceDifferences(a, b);
            if (a.WhiteToMove != b.WhiteToMove) d.Add($"WhiteToMove: {a.WhiteToMove} vs {b.WhiteToMove}");
            if (a.CastlingRights != b.CastlingRights) d.Add($"CastlingRights: {a.CastlingRights} vs {b.CastlingRights}");
            if (a.EnPassant != b.EnPassant) d.Add($"EnPassant: 0x{a.EnPassant:X16} vs 0x{b.EnPassant:X16}");
            if (a.HalfMoveClock != b.HalfMoveClock) d.Add($"HalfMoveClock: {a.HalfMoveClock} vs {b.HalfMoveClock}");
            if (a.Key != b.Key) d.Add($"Key: 0x{a.Key:X16} vs 0x{b.Key:X16}");
            return d;
        }

        [HttpGet("fentest")]
        public IActionResult FenTest()
        {
            var sb = new StringBuilder();
            int total = 0, passed = 0;
            void Report(bool ok, string text, IEnumerable<string>? details = null)
            {
                total++;
                if (ok) passed++;
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {text}");
                if (!ok && details != null)
                    foreach (var line in details.Take(5)) sb.AppendLine($"      {line}");
            }

            // ---------- Part 1: piece placement, compared with the debug page's own parser ----------
            // Needs: pieces placed on the correct squares, with White, Black, All and PieceList kept in step.
            sb.AppendLine("Part 1: piece placement matches the debug parser");
            var placementFens = new[]
            {
        ("Start position", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1"),
        ("Kings in the a8 and h8 corners (catches a mirrored board)", "k6K/8/8/8/8/8/8/8 w - -"),
        ("Kings in the a1 and h1 corners (catches a mirrored board)", "8/8/8/8/8/8/8/K6k w - -"),
        ("Kiwipete", "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1"),
        ("CPW position 3", "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1"),
        ("CPW position 4", "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1"),
        ("CPW position 5", "rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8"),
        ("CPW position 6", "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - - 0 10"),
        ("Digits at the start and end of ranks", "4k2r/8/8/8/8/8/8/R3K3 w Qk -"),
    };
            foreach (var (name, fen) in placementFens)
            {
                var got = TryLoad(fen, out string? err);
                if (got == null) { Report(false, name, new[] { $"loader threw {err}" }); continue; }
                Build(fen, "", out Setup reference);
                var diffs = PieceDifferences(got, reference.Position);
                Report(diffs.Count == 0, name, diffs);
            }
            sb.AppendLine();

            // ---------- Part 2: the other FEN fields ----------
            // Needs: side to move, castling rights, en passant square and halfmove clock.
            // The fullmove number is not checked because I don't know the name of your field.
            sb.AppendLine("Part 2: side to move, castling, en passant, halfmove clock");
            var fieldCases = new (string name, string fen, bool white, byte rights, ulong ep, ushort half)[]
            {
        ("Start, white to move, all rights", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", true, 15, 0UL, 0),
        ("Start, black to move", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR b KQkq - 0 1", false, 15, 0UL, 0),
        ("Rights K and q only (bits 1 and 8), halfmove 5", "r3k2r/8/8/8/8/8/8/R3K2R w Kq - 5 20", true, 1 | 8, 0UL, 5),
        ("Rights Q and k only (bits 2 and 4)", "r3k2r/8/8/8/8/8/8/R3K2R w Qk - 0 1", true, 2 | 4, 0UL, 0),
        ("No rights", "r3k2r/8/8/8/8/8/8/R3K2R w - - 0 1", true, 0, 0UL, 0),
        ("En passant d6, white to move", "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 3", true, 0, 1UL << 43, 0),
        ("En passant e3, black to move", "rnbqkbnr/ppp1pppp/8/8/3pP3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 3", false, 15, 1UL << 20, 0),
        ("Black to move, halfmove 12", "4k3/8/8/8/8/8/8/4K3 b - - 12 40", false, 0, 0UL, 12),
        ("Last two fields missing", "4k3/8/8/8/8/8/8/4K3 w - -", true, 0, 0UL, 0),
        ("Only the piece field, no other fields", "4k3/8/8/8/8/8/8/4K3", true, 0, 0UL, 0),
            };
            foreach (var (fen, expected) in new[] { ("4k3/8/8/8/8/8/8/4K3 w - - 0 1", 1), ("4k3/8/8/8/8/8/8/4K3 b - - 12 40", 40), ("4k3/8/8/8/8/8/8/4K3 w - -", 1) })
            {
                var got = TryLoad(fen, out string? err);
                Report(got != null && got.FullMoves == expected, $"Fullmove number {expected} from \"{fen}\"",
                    new[] { got == null ? $"loader threw {err}" : $"FullMoves is {got.FullMoves}" });
            }
            foreach (var c in fieldCases)
            {
                var got = TryLoad(c.fen, out string? err);
                if (got == null) { Report(false, c.name, new[] { $"loader threw {err}" }); continue; }
                var diffs = new List<string>();
                if (got.WhiteToMove != c.white) diffs.Add($"WhiteToMove: expected {c.white}, got {got.WhiteToMove}");
                if (got.CastlingRights != c.rights) diffs.Add($"CastlingRights: expected {c.rights}, got {got.CastlingRights}");
                if (got.EnPassant != c.ep) diffs.Add($"EnPassant: expected 0x{c.ep:X16}, got 0x{got.EnPassant:X16}");
                if (got.HalfMoveClock != c.half) diffs.Add($"HalfMoveClock: expected {c.half}, got {got.HalfMoveClock}");
                Report(diffs.Count == 0, c.name, diffs);
            }
            sb.AppendLine();

            // ---------- Part 3: the key ----------
            // Needs: Key set at the end of loading to the full hash.
            sb.AppendLine("Part 3: key");
            string kings = "r3k2r/8/8/8/8/8/8/R3K2R";
            void KeyCheck(string text, string fenA, string fenB, bool shouldMatch)
            {
                var a = TryLoad(fenA, out string? ea);
                var b = TryLoad(fenB, out string? eb);
                if (a == null || b == null) { Report(false, text, new[] { $"loader threw {ea ?? eb}" }); return; }
                bool same = a.Key == b.Key;
                Report(same == shouldMatch, text, new[] { $"keys 0x{a.Key:X16} and 0x{b.Key:X16} {(same ? "are equal" : "differ")}" });
            }
            KeyCheck("Same FEN twice gives the same key", $"{kings} w KQkq - 0 1", $"{kings} w KQkq - 0 1", true);
            KeyCheck("White to move and black to move give different keys", $"{kings} w KQkq - 0 1", $"{kings} b KQkq - 0 1", false);
            KeyCheck("Different castling rights give different keys", $"{kings} w KQkq - 0 1", $"{kings} w - - 0 1", false);
            KeyCheck("Rights K and Q differ from rights k and q", $"{kings} w KQ - 0 1", $"{kings} w kq - 0 1", false);
            KeyCheck("An en passant square changes the key", "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1", "4k3/8/8/3pP3/8/8/8/4K3 w - - 0 1", false);
            KeyCheck("Halfmove and fullmove counters do not change the key", $"{kings} w KQkq - 0 1", $"{kings} w KQkq - 37 90", true);
            KeyCheck("A different piece placement changes the key", "4k3/8/8/8/8/8/8/4K3 w - -", "4k3/8/8/8/8/8/8/3K4 w - -", false);
            sb.AppendLine();

            // ---------- Part 4: bad FENs must be rejected ----------
            // Needs: validation. Each of these must throw. (Any exception type counts.)
            sb.AppendLine("Part 4: invalid FENs are rejected");
            var badFens = new (string name, string fen)[]
            {
        ("Empty string", ""),
        ("Only 7 ranks", "8/8/8/8/8/8/4K3 w - -"),
        ("9 ranks", "4k3/8/8/8/8/8/8/8/4K3 w - -"),
        ("Rank adds up to 9 squares (digit)", "4k3/8/8/8/8/8/8/4K4 w - -"),
        ("Rank adds up to 9 squares (pieces)", "4k3/8/8/8/8/8/8/RNBQKBNRR w - -"),
        ("Rank adds up to 7 squares", "4k3/8/8/8/8/8/8/4K2 w - -"),
        ("Unknown piece letter", "4k3/8/8/8/8/8/8/4X3 w - -"),
        ("No kings", "8/8/8/8/8/8/8/8 w - -"),
        ("No white king", "4k3/8/8/8/8/8/8/8 w - -"),
        ("Two white kings", "4k3/8/8/8/8/8/8/K3K3 w - -"),
        ("Only 7 ranks, both kings present", "4k3/8/8/8/8/8/4K3 w - -"),
        ("Side to move is not w or b", "4k3/8/8/8/8/8/8/4K3 x - -"),
            };
            foreach (var (name, fen) in badFens)
            {
                var got = TryLoad(fen, out string? err);
                Report(got == null, name, new[] { "no exception was thrown, the loader accepted it" });
            }
            sb.AppendLine();

            // ---------- Part 5: reusing one object ----------
            // Needs: ResetBoardState clears everything. Load a busy position, then a bare one, into the same object.
            sb.AppendLine("Part 5: loading into an object that was used before");
            string busy = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 7 30";
            string bare = "4k3/8/8/8/8/8/8/4K3 b - - 2 5";
            var reused = TryLoad(busy, out string? e1);
            if (reused == null) Report(false, "Load the busy position first", new[] { $"loader threw {e1}" });
            else
            {
                var again = TryLoad(bare, out string? e2, reused);
                var fresh = TryLoad(bare, out string? e3);
                if (again == null || fresh == null) Report(false, "Load the bare position into the used object", new[] { $"loader threw {e2 ?? e3}" });
                else
                {
                    var diffs = StateDifferences(again, fresh);
                    Report(diffs.Count == 0, "Busy position then bare position equals a fresh load of the bare position", diffs);
                }
            }
            var reusedEp = TryLoad("4k3/8/8/3pP3/8/8/8/4K3 w KQ d6 0 1", out string? e4);
            if (reusedEp != null)
            {
                var afterEp = TryLoad("4k3/8/8/8/8/8/8/4K3 w - - 0 1", out string? e5, reusedEp);
                Report(afterEp != null && afterEp.EnPassant == 0UL && afterEp.CastlingRights == 0,
                    "En passant square and castling rights from the previous FEN are cleared",
                    new[] { afterEp == null ? $"loader threw {e5}" : $"EnPassant 0x{afterEp.EnPassant:X16}, CastlingRights {afterEp.CastlingRights}" });
            }
            sb.AppendLine();

            sb.Insert(0, $"{passed} of {total} FEN loader checks passed\n\n");
            return Content(sb.ToString(), "text/plain");
        }
        // ---------- MakeMove / UnmakeMove tests: visit /api/debug/maketest ----------
        // Castling, en passant and promotion moves are skipped until those steps are written (see IsPlain).

        private static List<Move> GenerateMoves(Pieces pos)
        {
            var real = new LegalMoves();
            var list = new MoveList();
            bool white = pos.WhiteToMove;
            ulong checkMask = real.GenerateCheckMask(white, pos);
            ulong[] pins = real.Pinned(white, pos);
            real.Knight(white, pos, checkMask, pins, list);
            real.Rook(white, pos, checkMask, pins, list);
            real.Bishop(white, pos, checkMask, pins, list);
            real.Queen(white, pos, checkMask, pins, list);
            real.Pawn(white, pos, checkMask, pins, list);
            real.Castle(white, pos, list);
            real.King(white, pos, list);
            var moves = new List<Move>();
            for (int i = 0; i < list.LegalMovesCount; i++) moves.Add(list.AllMoves[i]);
            return moves;
        }


        private static List<string> FullDifferences(Pieces a, Pieces b)
        {
            var d = StateDifferences(a, b);
            if (a.FullMoves != b.FullMoves) d.Add($"fullMoves: {a.FullMoves} vs {b.FullMoves}");
            return d;
        }

        // Returns a description of the first inconsistency in the board, or null if it is consistent.
        private static string? BoardProblem(Pieces p)
        {
            if (p.All != (p.White | p.Black)) return "All != White | Black";
            if ((p.White & p.Black) != 0UL) return "a square is marked both white and black";
            ulong[] white = { p.WhitePawns, p.WhiteKnights, p.WhiteBishops, p.WhiteRooks, p.WhiteQueens, p.WhiteKing };
            ulong[] black = { p.BlackPawns, p.BlackKnights, p.BlackBishops, p.BlackRooks, p.BlackQueens, p.BlackKing };
            ulong whiteUnion = 0UL, blackUnion = 0UL;
            for (int t = 0; t < 6; t++) { whiteUnion |= white[t]; blackUnion |= black[t]; }
            if (whiteUnion != p.White) return "White does not match the white piece bitboards";
            if (blackUnion != p.Black) return "Black does not match the black piece bitboards";
            for (int sq = 0; sq < 64; sq++)
            {
                int found = 6, count = 0;
                for (int t = 0; t < 6; t++)
                {
                    if (((white[t] >> sq) & 1UL) != 0UL) { found = t; count++; }
                    if (((black[t] >> sq) & 1UL) != 0UL) { found = t; count++; }
                }
                if (count > 1) return $"{SquareName(sq)} holds more than one piece";
                if ((byte)p.PieceList[sq] != found) return $"PieceList[{SquareName(sq)}] is {p.PieceList[sq]} but the bitboards say {found}";
            }
            ulong computed = p.ComputeKey();
            if (p.Key != computed) return $"incremental Key 0x{p.Key:X16} differs from ComputeKey 0x{computed:X16}";
            return null;
        }

        // Castling rights after a move, worked out independently of MakeMove's own method.
        private static byte ExpectedRights(byte rights, int from, int to)
        {
            foreach (int sq in new[] { from, to })
            {
                if (sq == 4) rights &= 12;        // e1: both white rights
                else if (sq == 0) rights &= 13;   // a1: white long
                else if (sq == 7) rights &= 14;   // h1: white short
                else if (sq == 60) rights &= 3;   // e8: both black rights
                else if (sq == 56) rights &= 7;   // a8: black long
                else if (sq == 63) rights &= 11;  // h8: black short
            }
            return rights;
        }

        // Makes the move on pos, checks the result, unmakes it, and checks pos is back to how reference looks.
        // Returns a list of problems, empty if everything is right.
        private static List<string> RoundTrip(Pieces pos, Pieces reference, Move m)
        {
            var problems = new List<string>();
            bool moverWhite = pos.WhiteToMove;
            int from = m.From, to = m.To, flag = m.Flag;
            Globals.PieceType movingType = pos.PieceList[from];
            bool isCapture = pos.PieceList[to] != Globals.PieceType.Empty;
            byte rightsBefore = pos.CastlingRights;
            int halfBefore = pos.HalfMoveClock;
            int fullBefore = pos.FullMoves;
            int ownPawnsBefore = BitOperations.PopCount(moverWhite ? pos.WhitePawns : pos.BlackPawns);
            int oppPawnsBefore = BitOperations.PopCount(moverWhite ? pos.BlackPawns : pos.WhitePawns);
            int oppPiecesBefore = BitOperations.PopCount(moverWhite ? pos.Black : pos.White);

            pos.MakeMove((byte)from, (byte)to, (Globals.Flags)flag);

            string? board = BoardProblem(pos);
            if (board != null) problems.Add("after make: " + board);
            if (pos.WhiteToMove == moverWhite) problems.Add("after make: side to move did not change");
            if (pos.PieceList[from] != Globals.PieceType.Empty) problems.Add("after make: the from square is not empty");

            // A promotion turns the pawn into the promoted piece: flags 8/12 queen, 9/13 rook, 10/14 bishop, 11/15 knight
            Globals.PieceType expectedType = movingType;
            if (flag >= 8) expectedType = (Globals.PieceType)(4 - (flag & 3));
            if (pos.PieceList[to] != expectedType) problems.Add($"after make: PieceList[to] is {pos.PieceList[to]}, expected {expectedType}");

            ulong own = moverWhite ? pos.White : pos.Black;
            ulong opp = moverWhite ? pos.Black : pos.White;
            if (((own >> to) & 1UL) == 0UL) problems.Add("after make: the mover's colour is not on the to square");
            if (((opp >> to) & 1UL) != 0UL) problems.Add("after make: the opponent's colour is still on the to square");

            int expectedOppPieces = oppPiecesBefore - ((isCapture || flag == 5) ? 1 : 0);
            int oppPiecesAfter = BitOperations.PopCount(opp);
            if (oppPiecesAfter != expectedOppPieces) problems.Add($"after make: the opponent has {oppPiecesAfter} pieces, expected {expectedOppPieces}");

            ulong expectedEp = flag == 1 ? 1UL << ((from + to) / 2) : 0UL;
            if (pos.EnPassant != expectedEp) problems.Add($"after make: EnPassant is 0x{pos.EnPassant:X16}, expected 0x{expectedEp:X16}");
            byte expectedRights = ExpectedRights(rightsBefore, from, to);
            if (pos.CastlingRights != expectedRights) problems.Add($"after make: CastlingRights is {pos.CastlingRights}, expected {expectedRights}");
            int expectedHalf = (movingType == 0 || isCapture) ? 0 : halfBefore + 1;
            if (pos.HalfMoveClock != expectedHalf) problems.Add($"after make: HalfMoveClock is {pos.HalfMoveClock}, expected {expectedHalf}");
            int expectedFull = fullBefore + (moverWhite ? 0 : 1);
            if (pos.FullMoves != expectedFull) problems.Add($"after make: FullMoves is {pos.FullMoves}, expected {expectedFull}");

            // Castling: the rook must jump to the other side of the king
            if (flag == 2 || flag == 3)
            {
                int rookFrom = flag == 2 ? to + 1 : to - 2;
                int rookTo = flag == 2 ? to - 1 : to + 1;
                if (pos.PieceList[rookFrom] != Globals.PieceType.Empty) problems.Add($"after make: the rook is still on {SquareName(rookFrom)}");
                if (pos.PieceList[rookTo] != Globals.PieceType.Rook) problems.Add($"after make: there is no rook on {SquareName(rookTo)}");
                else if (((own >> rookTo) & 1UL) == 0UL) problems.Add($"after make: the rook on {SquareName(rookTo)} is the wrong colour");
            }

            // En passant: the captured pawn is behind the target square, not on it
            if (flag == 5)
            {
                int capturedSquare = moverWhite ? to - 8 : to + 8;
                if (pos.PieceList[capturedSquare] != Globals.PieceType.Empty) problems.Add($"after make: the captured pawn is still on {SquareName(capturedSquare)}");
                int oppPawnsAfter = BitOperations.PopCount(moverWhite ? pos.BlackPawns : pos.WhitePawns);
                if (oppPawnsAfter != oppPawnsBefore - 1) problems.Add($"after make: the opponent has {oppPawnsAfter} pawns, expected {oppPawnsBefore - 1}");
            }

            // Promotion: the pawn must be gone
            if (flag >= 8)
            {
                int ownPawnsAfter = BitOperations.PopCount(moverWhite ? pos.WhitePawns : pos.BlackPawns);
                if (ownPawnsAfter != ownPawnsBefore - 1) problems.Add($"after make: the mover has {ownPawnsAfter} pawns, expected {ownPawnsBefore - 1}");
            }

            pos.UnmakeMove();   // note the argument order: to, then from

            foreach (var d in FullDifferences(pos, reference)) problems.Add("after unmake: " + d);
            return problems;
        }

        [HttpGet("maketest")]
        public IActionResult MakeTest()
        {
            InitialiseMoves.Initialise();
            var sb = new StringBuilder();
            int total = 0, passed = 0;
            void Report(bool ok, string text, IEnumerable<string>? details = null)
            {
                total++;
                if (ok) passed++;
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")}  {text}");
                if (!ok && details != null)
                {
                    var list = details.ToList();
                    foreach (var line in list.Take(8)) sb.AppendLine($"      {line}");
                    if (list.Count > 8) sb.AppendLine($"      ... and {list.Count - 8} more. Fix the first one and rerun, the rest are often knock-on failures.");
                }
            }

            var fens = new[]
            {
        "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1",
        "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1",
        "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1",
        "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1",
        "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1",
        "r2q1rk1/pP1p2pp/Q4n2/bbp1p3/Np6/1B3NBn/pPPP1PPP/R3K2R b KQ - 0 1",
        "rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8",
        "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - - 0 10",
        "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1",
        "r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1",
        "4r2k/8/8/8/8/8/8/R3K2R w KQ - 0 1",
        "4r1k1/8/8/8/8/8/4R3/4K3 w - - 0 1",
        "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1",
        "8/8/8/KPp4r/8/8/8/7k w - c6 0 1",
    };

            // ---------- Part 1: every plain move in each position, made and unmade ----------
            // Checks the board, key, castling rights, en passant, clocks and side after making, then that unmake restores everything.
            int roundTrips = 0, skipped = 0;
            var failures1 = new List<string>();
            foreach (var fen in fens)
            {
                try
                {
                    var pos = TryLoad(fen, out string? e1);
                    var reference = TryLoad(fen, out string? e2);
                    if (pos == null || reference == null) { failures1.Add($"{fen}: loader threw {e1 ?? e2}"); continue; }
                    foreach (var m in GenerateMoves(pos))
                    {
                        roundTrips++;
                        foreach (var p in RoundTrip(pos, reference, m)) failures1.Add($"{fen} | {MoveName(m)}: {p}");
                    }
                }
                catch (Exception ex) { failures1.Add($"{fen}: THREW {ex.GetType().Name}: {ex.Message}"); }
            }
            Report(failures1.Count == 0, $"Part 1: {roundTrips} single-move round trips in {fens.Length} positions ({skipped} castling, en passant and promotion moves skipped)", failures1);

            // ---------- Part 2: two moves deep, unmaking in reverse order ----------
            // Catches an undo stack that only works for one level, and state that unmake fails to restore from the right record.
            int pairs = 0;
            var failures2 = new List<string>();
            foreach (var fen in fens)
            {
                try
                {
                    var pos = TryLoad(fen, out string? e1);
                    var rootRef = TryLoad(fen, out string? e2);
                    if (pos == null || rootRef == null) { failures2.Add($"{fen}: loader threw {e1 ?? e2}"); continue; }
                    foreach (var m1 in GenerateMoves(pos).ToList())
                    {
                        var midRef = TryLoad(fen, out _)!;
                        midRef.MakeMove((byte)m1.From, (byte)m1.To, (Globals.Flags)m1.Flag);
                        pos.MakeMove((byte)m1.From, (byte)m1.To, (Globals.Flags)m1.Flag);
                        foreach (var m2 in GenerateMoves(pos).ToList())
                        {
                            pairs++;
                            foreach (var p in RoundTrip(pos, midRef, m2)) failures2.Add($"{fen} | {MoveName(m1)} then {MoveName(m2)}: {p}");
                        }
                        pos.UnmakeMove();
                        foreach (var d in FullDifferences(pos, rootRef)) failures2.Add($"{fen} | after {MoveName(m1)} and unmaking it: {d}");
                    }
                }
                catch (Exception ex) { failures2.Add($"{fen}: THREW {ex.GetType().Name}: {ex.Message}"); }
            }
            Report(failures2.Count == 0, $"Part 2: {pairs} two-move sequences made and unmade in reverse order", failures2);
            sb.AppendLine();

            // ---------- Part 3: hand-checked moves, compared with a position loaded from the FEN after the move ----------
            // The made position must equal the loaded one in every field, including the key, which tests incremental hashing.
            sb.AppendLine("Part 3: hand-checked moves");
            var handCases = new (string name, string fen, int from, int to, int flag, string after)[]
            {
        ("White double push sets en passant e3", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", 12, 28, 1, "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1"),
        ("Black double push sets e6 and raises fullmove", "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1", 52, 36, 1, "rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKBNR w KQkq e6 0 2"),
        ("A knight move clears en passant", "rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKBNR w KQkq e6 0 2", 6, 21, 0, "rnbqkbnr/pppp1ppp/8/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R b KQkq - 1 2"),
        ("White pawn capture resets the halfmove clock", "4k3/8/8/3p4/4P3/8/8/4K3 w - - 5 10", 28, 35, 4, "4k3/8/8/3P4/8/8/8/4K3 b - - 0 10"),
        ("Black pawn capture raises fullmove", "4k3/8/8/3p4/4P3/8/8/4K3 b - - 5 10", 35, 28, 4, "4k3/8/8/8/4p3/8/8/4K3 w - - 0 11"),
        ("A pawn push resets the halfmove clock", "4k3/8/8/8/8/8/4P3/4K3 w - - 9 20", 12, 20, 0, "4k3/8/8/8/8/4P3/8/4K3 b - - 0 20"),
        ("A rook move adds to the halfmove clock", "4k3/8/8/8/8/8/8/R3K3 w - - 3 7", 0, 8, 0, "4k3/8/8/8/8/8/R7/4K3 b - - 4 7"),
        ("A bishop capturing the h1 rook removes white's short right", "4k3/8/8/8/8/8/6b1/4K2R b K - 0 1", 14, 7, 4, "4k3/8/8/8/8/8/8/4K2b w - - 0 2"),
        ("The white king moving removes both white rights", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 4, 12, 0, "r3k2r/8/8/8/8/8/4K3/R6R b kq - 1 1"),
        ("The black king moving removes both black rights", "r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", 60, 52, 0, "r6r/4k3/8/8/8/8/8/R3K2R w KQ - 1 2"),
        ("The a1 rook moving removes white's long right", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 0, 8, 0, "r3k2r/8/8/8/8/8/R7/4K2R b Kkq - 1 1"),
        ("The h1 rook moving removes white's short right", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 7, 15, 0, "r3k2r/8/8/8/8/8/7R/R3K3 b Qkq - 1 1"),
        ("Rook takes rook on a8 removes white long and black long", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 0, 56, 4, "R3k2r/8/8/8/8/8/8/4K2R b Kk - 0 1"),
        ("A king move clears en passant", "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1", 4, 12, 0, "4k3/8/8/3pP3/8/8/4K3/8 b - - 1 1"),
        ("White short castle moves the rook", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 4, 6, 2, "r3k2r/8/8/8/8/8/8/R4RK1 b kq - 1 1"),
("White long castle moves the rook", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", 4, 2, 3, "r3k2r/8/8/8/8/8/8/2KR3R b kq - 1 1"),
("Black short castle moves the rook", "r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", 60, 62, 2, "r4rk1/8/8/8/8/8/8/R3K2R w KQ - 1 2"),
("Black long castle moves the rook", "r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", 60, 58, 3, "2kr3r/8/8/8/8/8/8/R3K2R w KQ - 1 2"),
("White en passant removes the pawn behind d6", "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1", 36, 43, 5, "4k3/8/3P4/8/8/8/8/4K3 b - - 0 1"),
("Black en passant removes the pawn behind e3", "4k3/8/8/8/3pP3/8/8/4K3 b - e3 0 1", 27, 20, 5, "4k3/8/8/8/8/4p3/8/4K3 w - - 0 2"),
("White promotes to a queen", "4k3/P7/8/8/8/8/8/4K3 w - - 0 1", 48, 56, 8, "Q3k3/8/8/8/8/8/8/4K3 b - - 0 1"),
("White underpromotes to a knight", "4k3/P7/8/8/8/8/8/4K3 w - - 0 1", 48, 56, 11, "N3k3/8/8/8/8/8/8/4K3 b - - 0 1"),
("White promotes with a capture on a8", "r3k3/1P6/8/8/8/8/8/4K3 w - - 0 1", 49, 56, 12, "Q3k3/8/8/8/8/8/8/4K3 b - - 0 1"),
("Black promotes to a rook", "4k3/8/8/8/8/8/7p/4K3 b - - 0 1", 15, 7, 9, "4k3/8/8/8/8/8/8/4K2r w - - 0 2"),
("Promotion capture on h8 removes black's short right", "r3k2r/6P1/8/8/8/8/8/4K3 w kq - 0 1", 54, 63, 12, "r3k2Q/8/8/8/8/8/8/4K3 b q - 0 1"),
            };
            foreach (var c in handCases)
            {
                try
                {
                    var pos = TryLoad(c.fen, out string? e1);
                    var expected = TryLoad(c.after, out string? e2);
                    var reference = TryLoad(c.fen, out string? e3);
                    if (pos == null || expected == null || reference == null) { Report(false, c.name, new[] { $"loader threw {e1 ?? e2 ?? e3}" }); continue; }
                    pos.MakeMove((byte)c.from, (byte)c.to, (Globals.Flags)c.flag);
                    var diffs = FullDifferences(pos, expected).Select(d => "made position vs loaded: " + d).ToList();
                    string? board = BoardProblem(pos);
                    if (board != null) diffs.Add(board);
                    pos.UnmakeMove();
                    diffs.AddRange(FullDifferences(pos, reference).Select(d => "after unmake: " + d));
                    Report(diffs.Count == 0, c.name, diffs);
                }
                catch (Exception ex) { Report(false, c.name, new[] { $"THREW {ex.GetType().Name}: {ex.Message}" }); }
            }
            sb.AppendLine();

            // ---------- Part 4: six moves made, then unmade one at a time ----------
            sb.AppendLine("Part 4: a six-move line (1.e4 e5 2.Nf3 Nc6 3.Bc4 Nf6)");
            try
            {
                var line = new (int from, int to, int flag)[] { (12, 28, 1), (52, 36, 1), (6, 21, 0), (57, 42, 0), (5, 26, 0), (62, 45, 0) };
                string startFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
                string endFen = "r1bqkb1r/pppp1ppp/2n2n2/4p3/2B1P3/5N2/PPPP1PPP/RNBQK2R w KQkq - 4 4";
                var pos = TryLoad(startFen, out string? e1)!;
                var expectedEnd = TryLoad(endFen, out string? e2)!;
                var fresh = TryLoad(startFen, out string? e3)!;
                var keys = new List<ulong>();
                var problems = new List<string>();
                foreach (var mv in line)
                {
                    keys.Add(pos.Key);
                    pos.MakeMove((byte)mv.from, (byte)mv.to, (Globals.Flags)mv.flag);
                    string? board = BoardProblem(pos);
                    if (board != null) problems.Add($"after {SquareName(mv.from)}{SquareName(mv.to)}: {board}");
                }
                problems.AddRange(FullDifferences(pos, expectedEnd).Select(d => "end position vs loaded: " + d));
                for (int i = line.Length - 1; i >= 0; i--)
                {
                    pos.UnmakeMove();
                    if (pos.Key != keys[i]) problems.Add($"after unmaking move {i + 1} the key is 0x{pos.Key:X16}, expected 0x{keys[i]:X16}");
                }
                problems.AddRange(FullDifferences(pos, fresh).Select(d => "back at the start: " + d));
                Report(problems.Count == 0, "Six moves made, key matches the loaded end position, unmade back to the start", problems);
            }
            catch (Exception ex) { Report(false, "Six-move line", new[] { $"THREW {ex.GetType().Name}: {ex.Message}" }); }

            // ---------- Part 5: the history counter returns to where it started ----------
            // 5,000 make/unmake pairs. If unmake fails to step the counter back, the 2,048-entry history overflows.
            try
            {
                var pos = TryLoad("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", out _)!;
                var fresh = TryLoad("rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", out _)!;
                for (int i = 0; i < 5000; i++)
                {
                    pos.MakeMove(12, 28, (Globals.Flags)1);
                    pos.UnmakeMove();
                }
                var diffs = FullDifferences(pos, fresh);
                Report(diffs.Count == 0, "5,000 make/unmake pairs of e2e4 leave the position unchanged", diffs);
            }
            catch (Exception ex) { Report(false, "5,000 make/unmake pairs", new[] { $"THREW {ex.GetType().Name}: {ex.Message}" }); }

            sb.Insert(0, $"{passed} of {total} make/unmake checks passed\n\n");
            return Content(sb.ToString(), "text/plain");
        }
    }
}