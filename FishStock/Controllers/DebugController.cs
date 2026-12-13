using System.Net;
using System.Numerics;
using System.Diagnostics;
using System.Text;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using FishStock.Engine.Move_Generation;
using FishStock.Engine.Moves;
using FishStock.Engine.PerftTesting;
using Microsoft.AspNetCore.Mvc;
using PieceType = FishStock.Engine.Board.Globals.PieceType;
using Flags = FishStock.Engine.Board.Globals.Flags;
using FishStock.Engine.Evaluation;
using FishStock.Engine.Move_Selection;
using FishStock.Engine.Engine.Board;

namespace FishStock.wwwroot.Controllers
{
    // TEMPORARY test page. Delete this file before publishing the site.
    // One route: /api/debug
    //   The FEN box feeds every section. Empty = standard starting position.
    //   Buttons switch section: position, movecount, attack, fen, make, perft, speed.
    //   Query form: /api/debug?fen=<FEN>&section=<position|movecount|attack|fen|make|perft|speed>
    // Expected results marked "independent generator" were checked with a separate reference move generator
    // (not this engine). Expected results marked with a source were taken from that source and also re-checked that way.
    [Route("api/[controller]")]
    [ApiController]
    public class DebugController : ControllerBase
    {
        // ---------- Shared positions ----------
        private const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
        private const string Kiwipete = "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1";            // CPW Perft Results, position 2
        private const string Pos3 = "8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1";                                         // CPW position 3
        private const string Pos4 = "r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1";                  // CPW position 4
        private const string Pos4Mirrored = "r2q1rk1/pP1p2pp/Q4n2/bbp1p3/Np6/1B3NBn/pPPP1PPP/R3K2R b KQ - 0 1";            // CPW position 4, colours swapped
        private const string Pos5 = "rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8";                         // CPW position 5
        private const string CastleBoth = "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1";
        private const string CastleBothBlack = "r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1";
        private const string EnPassantWhite = "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 1";
        private const string EnPassantBlack = "4k3/8/8/8/3pP3/8/8/4K3 b - e3 0 1";

        // Castling right bits, same layout as Pieces.CastlingRights
        private const byte WhiteShort = 1, WhiteLong = 2, BlackShort = 4, BlackLong = 8;
        private const byte AllRights = WhiteShort | WhiteLong | BlackShort | BlackLong;

        private static readonly int E1 = Sq("e1"), A1 = Sq("a1"), H1 = Sq("h1"), E8 = Sq("e8"), A8 = Sq("a8"), H8 = Sq("h8");
        private static readonly LegalMoves Legal = new();
        private static readonly (string Id, string Label)[] Sections =
        {
            ("position", "Position & moves"),
            ("movecount", "Move counts"),
            ("attack", "Attacked squares"),
            ("fen", "FEN loader"),
            ("make", "Make / unmake"),
            ("perft", "Perft"),
            ("speed", "Speed"),
                ("eval", "Eval"),
                ("search", "Search"),
        };

        // ---------- The only route ----------
        [HttpGet]
        public IActionResult Get([FromQuery] string? fen = null, [FromQuery] string section = "position")
        {
            //InitialiseMoves.Initialise(); // safe to call again, it only runs once
            string entered = (fen ?? "").Trim();
            Pieces? custom = null;
            string? fenError = null;
            if (entered.Length > 0) custom = TryLoad(entered, out fenError);

            var r = new Report();
            try
            {
                switch (section)
                {
                    case "movecount": MoveCountSection(r, custom, entered); break;
                    case "attack": AttackSection(r, custom, entered); break;
                    case "fen": FenSection(r, custom, entered); break;
                    case "make": MakeSection(r, custom, entered); break;
                    case "perft": PerftSection(r, custom, entered); break;
                    case "speed": SpeedSection(r); break;
                    case "eval": EvalSection(r, custom); break;
                    case "search": SearchSection(r, custom, entered); break;
                    default:
                        section = "position";
                        if (entered.Length > 0 && custom == null) r.Line("Fix the FEN above, or clear the box to use the starting position.");
                        else PositionSection(r, custom ?? Load(StartFen), entered.Length > 0 ? entered : StartFen);
                        break;
                }
            }
            catch (Exception ex)
            {
                r.Line($"THREW {ex.GetType().Name}: {ex.Message}");
                r.Line(ex.StackTrace ?? "");
            }
            return Page(entered, section, fenError, r);
        }

        // =====================================================================
        // Section: position and generated moves (uses the FEN box)
        // =====================================================================
        private static void PositionSection(Report r, Pieces pos, string fen)
        {
            bool white = pos.WhiteToMove;
            r.Line($"Side to move: {(white ? "white" : "black")}");
            r.Line($"Castling rights value: {pos.CastlingRights} (1 = white short, 2 = white long, 4 = black short, 8 = black long)");
            r.Line($"Halfmove clock {pos.HalfMoveClock}, fullmove {pos.FullMoves}, key 0x{pos.Key:X16}");
            r.Line();

            // The board is drawn from PieceList, not from the FEN text, so a wrong board shows up here
            r.Line("Position (read back from the Pieces object)");
            for (int rank = 7; rank >= 0; rank--)
            {
                var row = new StringBuilder().Append(rank + 1).Append("  ");
                for (int file = 0; file < 8; file++)
                {
                    int sq = rank * 8 + file;
                    var t = TypeAt(pos, sq);
                    row.Append(t == PieceType.Empty ? '.' : PieceChar(t, IsWhiteAt(pos, sq))).Append(' ');
                }
                r.Line(row.ToString());
            }
            r.Line("   a b c d e f g h");
            r.Line();
            r.Line($"White in check: {Attacked(pos, true, KingSquare(pos, true), false)}    Black in check: {Attacked(pos, false, KingSquare(pos, false), false)}");
            r.Line();

            var gen = Generate(pos);
            Grid(r, "Check mask (all X = no check, empty = double check)", gen.CheckMask);
            if (gen.Pins == 0UL) r.Line("No pinned pieces\n");
            for (ulong pinned = gen.Pins; pinned != 0UL; pinned &= pinned - 1)
            {
                int sq = BitOperations.TrailingZeroCount(pinned);
                Grid(r, $"Pin line: the piece on {SquareName(sq)} may only move along (whole line through the king)", InitialiseMoves.Line(gen.KingSquare, sq));
            }

            r.Line($"Generated moves: {gen.Moves.Count}");
            foreach (var m in gen.Moves.OrderBy(m => m.From).ThenBy(m => m.To)) r.Line($"  {MoveName(m)}   {FlagOf(m)}");
            r.Line();

            r.Test("Move list is consistent (own pieces, flags, duplicates, castling, promotions)", () => ListProblems(pos, gen.Moves));
            r.Test("Bitboards, PieceList and incremental key agree", () => ProblemList(BoardProblem(pos)));
            r.Test("Every generated move can be made and unmade, restoring everything", () => RoundTripProblems(fen));
            r.Line();

            Grid(r, "Squares attacked by white", AttackGrid(pos, true, false));
            Grid(r, "Squares attacked by black", AttackGrid(pos, false, false));
            Grid(r, "Squares attacked by black with the white king removed from the board (white king danger squares)", AttackGrid(pos, false, true));
            Grid(r, "Squares attacked by white with the black king removed from the board (black king danger squares)", AttackGrid(pos, true, true));
            Grid(r, "En passant target", pos.EnPassant);
        }

        // =====================================================================
        // Section: legal move counts
        // =====================================================================
        private static readonly (string Note, string Fen, int Expected)[] MoveCountCases =
        {
            // Researched (source named). Counts re-checked with an independent generator.
            ("CPW Perft Results, initial position", StartFen, 20),
            ("CPW position 2 (Kiwipete): castling both sides, pins, many captures", Kiwipete, 48),
            ("CPW position 3: rook pins, en passant, checks", Pos3, 14),
            ("CPW position 4: white in check, promotions", Pos4, 6),
            ("CPW position 4 mirrored: same position for black, catches colour-specific bugs", Pos4Mirrored, 6),
            ("CPW position 5: promotion with capture", Pos5, 44),
            ("TalkChess 'A few positions to test movegen': both castles available (perft 1 = 26)", CastleBoth, 26),
            ("TalkChess same thread, position only: en passant would expose the king along rank 5, so it is illegal", "3k4/8/8/K1Pp3r/8/8/8/8 w - d6 0 1", 6),
            ("TalkChess same thread, position only: en passant by a pinned pawn would expose the king on the diagonal", "2b1k3/8/8/5Pp1/8/7K/8/8 w - g6 0 1", 4),
            ("Peter Ellis Jones perft gist (depth 1 = 9): pawn pinned on the c-file may only push along it", "2r5/3pk3/8/2P5/8/2K5/8/8 w - - 5 4", 9),
            ("Hand-traced, confirmed with the independent generator: rook pinned on the a-file may slide to a2, a3, a5, a6, a7 and capture a8 (6) plus 3 king moves", "r6k/8/8/8/R7/8/8/K7 w - - 0 1", 9),
            // Hand-traced, then confirmed with the independent generator.
            ("Hand-traced: castling out of check is refused, only the 4 king moves remain", "4r2k/8/8/8/8/8/8/R3K2R w KQ - 0 1", 4),
            ("Hand-traced: black rook on f8 forbids short castling but not long (10 + 9 + 3 king + 1 castle)", "5rk1/8/8/8/8/8/8/R3K2R w KQ - 0 1", 23),
            ("Hand-traced: en passant captures the checking pawn (8 king moves + 1 en passant)", "4k3/8/8/2Pp4/4K3/8/8/8 w - d6 0 1", 9),
            ("Hand-traced: double check, only king moves (d1, f1, f2)", "4r1k1/8/8/8/1b6/8/8/R3K3 w - - 0 1", 3),
            ("Hand-traced: checkmate, no legal moves", "R5k1/5ppp/8/8/8/8/8/4K3 b - - 0 1", 0),
        };

        private static void MoveCountSection(Report r, Pieces? custom, string entered)
        {
            if (custom != null)
            {
                var gen = Generate(custom);
                r.Heading("Your FEN");
                r.Line($"{gen.Moves.Count} legal moves: {string.Join(" ", gen.Moves.OrderBy(m => m.From).ThenBy(m => m.To).Select(MoveLabel))}");
                r.Test("Your FEN: move list is consistent", () => ListProblems(custom, gen.Moves));
            }
            r.Heading("Hand-picked positions");
            foreach (var (note, fen, expected) in MoveCountCases)
            {
                r.Test($"{note}: expected {expected}", () =>
                {
                    var pos = Load(fen);
                    var gen = Generate(pos);
                    var problems = ListProblems(pos, gen.Moves);
                    if (gen.Moves.Count != expected)
                        problems.Insert(0, $"generated {gen.Moves.Count}: {string.Join(" ", gen.Moves.OrderBy(m => m.From).ThenBy(m => m.To).Select(MoveLabel))}");
                    return problems;
                });
            }
        }

        // =====================================================================
        // Section: perft (Perft.Generate)
        // Counts every position reachable in exactly N moves. Expected counts marked CPW are from the Chess Programming
        // Wiki Perft Results page. Every count (CPW or not) was also reproduced with an independent reference generator.
        // =====================================================================
        private const string Pos6 = "r4rk1/1pp1qppp/p1np1n2/2b1p1B1/2B1P1b1/P1NP1N2/1PP1QPPP/R4RK1 w - - 0 10";            // CPW position 6

        // Expected[0] is the count at depth 1, Expected[1] at depth 2, and so on.
        private static readonly (string Note, string Fen, ulong[] Expected)[] PerftCases =
                {
            ("CPW initial position", StartFen, new ulong[] { 20, 400, 8902, 197281 }),
            ("CPW position 2 (Kiwipete): castling, pins, many captures", Kiwipete, new ulong[] { 48, 2039, 97862 }),
            ("CPW position 3: rook pins, en passant, checks", Pos3, new ulong[] { 14, 191, 2812, 43238 }),
            ("CPW position 4: white in check, promotions", Pos4, new ulong[] { 6, 264, 9467 }),
            ("CPW position 4 mirrored: catches colour-specific bugs", Pos4Mirrored, new ulong[] { 6, 264, 9467 }),
            ("CPW position 5: promotion with capture", Pos5, new ulong[] { 44, 1486, 62379 }),
            ("CPW position 6: quiet middlegame, many pieces attacked", Pos6, new ulong[] { 46, 2079, 89890 }),
            ("Both sides can castle both ways, white to move (depth 1 = 26 from TalkChess)", CastleBoth, new ulong[] { 26, 568, 13744 }),
            ("Both sides can castle both ways, black to move", CastleBothBlack, new ulong[] { 26, 568, 13744 }),
            ("En passant for white", EnPassantWhite, new ulong[] { 7, 38, 276 }),
            ("En passant for black", EnPassantBlack, new ulong[] { 7, 38, 276 }),
            ("TalkChess: en passant would expose the king along rank 5", "3k4/8/8/K1Pp3r/8/8/8/8 w - d6 0 1", new ulong[] { 6, 94, 578 }),
            ("TalkChess: en passant by a pinned pawn on the diagonal", "2b1k3/8/8/5Pp1/8/7K/8/8 w - g6 0 1", new ulong[] { 4, 43, 280 }),
            ("Peter Ellis Jones gist (depth 1 = 9): pawn pinned on the c-file", "2r5/3pk3/8/2P5/8/2K5/8/8 w - - 5 4", new ulong[] { 9, 163, 1349 }),
            ("Rook pinned on the a-file: moves along the whole pin line, including capturing the pinner", "r6k/8/8/8/R7/8/8/K7 w - - 0 1", new ulong[] { 9, 101, 1304 }),
            ("Extra perft case 1", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1", new ulong[] { 20, 400, 8902, 197281, 4865609, 119060324 }),
            ("Extra perft case 2", "r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1", new ulong[] { 48, 2039, 97862, 4085603, 193690690 }),
            ("Extra perft case 3", "4k3/8/8/8/8/8/8/4K2R w K - 0 1", new ulong[] { 15, 66, 1197, 7059, 133987, 764643 }),
            ("Extra perft case 4", "4k3/8/8/8/8/8/8/R3K3 w Q - 0 1", new ulong[] { 16, 71, 1287, 7626, 145232, 846648 }),
            ("Extra perft case 5", "4k2r/8/8/8/8/8/8/4K3 w k - 0 1", new ulong[] { 5, 75, 459, 8290, 47635, 899442 }),
            ("Extra perft case 6", "r3k3/8/8/8/8/8/8/4K3 w q - 0 1", new ulong[] { 5, 80, 493, 8897, 52710, 1001523 }),
            ("Extra perft case 7", "4k3/8/8/8/8/8/8/R3K2R w KQ - 0 1", new ulong[] { 26, 112, 3189, 17945, 532933, 2788982 }),
            ("Extra perft case 8", "r3k2r/8/8/8/8/8/8/4K3 w kq - 0 1", new ulong[] { 5, 130, 782, 22180, 118882, 3517770 }),
            ("Extra perft case 9", "8/8/8/8/8/8/6k1/4K2R w K - 0 1", new ulong[] { 12, 38, 564, 2219, 37735, 185867 }),
            ("Extra perft case 10", "8/8/8/8/8/8/1k6/R3K3 w Q - 0 1", new ulong[] { 15, 65, 1018, 4573, 80619, 413018 }),
            ("Extra perft case 11", "4k2r/6K1/8/8/8/8/8/8 w k - 0 1", new ulong[] { 3, 32, 134, 2073, 10485, 179869 }),
            ("Extra perft case 12", "r3k3/1K6/8/8/8/8/8/8 w q - 0 1", new ulong[] { 4, 49, 243, 3991, 20780, 367724 }),
            ("Extra perft case 13", "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 0 1", new ulong[] { 26, 568, 13744, 314346, 7594526, 179862938 }),
            ("Extra perft case 14", "r3k2r/8/8/8/8/8/8/1R2K2R w Kkq - 0 1", new ulong[] { 25, 567, 14095, 328965, 8153719, 195629489 }),
            ("Extra perft case 15", "r3k2r/8/8/8/8/8/8/2R1K2R w Kkq - 0 1", new ulong[] { 25, 548, 13502, 312835, 7736373, 184411439 }),
            ("Extra perft case 16", "r3k2r/8/8/8/8/8/8/R3K1R1 w Qkq - 0 1", new ulong[] { 25, 547, 13579, 316214, 7878456, 189224276 }),
            ("Extra perft case 17", "1r2k2r/8/8/8/8/8/8/R3K2R w KQk - 0 1", new ulong[] { 26, 583, 14252, 334705, 8198901, 198328929 }),
            ("Extra perft case 18", "2r1k2r/8/8/8/8/8/8/R3K2R w KQk - 0 1", new ulong[] { 25, 560, 13592, 317324, 7710115, 185959088 }),
            ("Extra perft case 19", "r3k1r1/8/8/8/8/8/8/R3K2R w KQq - 0 1", new ulong[] { 25, 560, 13607, 320792, 7848606, 190755813 }),
            ("Extra perft case 20", "4k3/8/8/8/8/8/8/4K2R b K - 0 1", new ulong[] { 5, 75, 459, 8290, 47635, 899442 }),
            ("Extra perft case 21", "4k3/8/8/8/8/8/8/R3K3 b Q - 0 1", new ulong[] { 5, 80, 493, 8897, 52710, 1001523 }),
            ("Extra perft case 22", "4k2r/8/8/8/8/8/8/4K3 b k - 0 1", new ulong[] { 15, 66, 1197, 7059, 133987, 764643 }),
            ("Extra perft case 23", "r3k3/8/8/8/8/8/8/4K3 b q - 0 1", new ulong[] { 16, 71, 1287, 7626, 145232, 846648 }),
            ("Extra perft case 24", "4k3/8/8/8/8/8/8/R3K2R b KQ - 0 1", new ulong[] { 5, 130, 782, 22180, 118882, 3517770 }),
            ("Extra perft case 25", "r3k2r/8/8/8/8/8/8/4K3 b kq - 0 1", new ulong[] { 26, 112, 3189, 17945, 532933, 2788982 }),
            ("Extra perft case 26", "8/8/8/8/8/8/6k1/4K2R b K - 0 1", new ulong[] { 3, 32, 134, 2073, 10485, 179869 }),
            ("Extra perft case 27", "8/8/8/8/8/8/1k6/R3K3 b Q - 0 1", new ulong[] { 4, 49, 243, 3991, 20780, 367724 }),
            ("Extra perft case 28", "4k2r/6K1/8/8/8/8/8/8 b k - 0 1", new ulong[] { 12, 38, 564, 2219, 37735, 185867 }),
            ("Extra perft case 29", "r3k3/1K6/8/8/8/8/8/8 b q - 0 1", new ulong[] { 15, 65, 1018, 4573, 80619, 413018 }),
            ("Extra perft case 30", "r3k2r/8/8/8/8/8/8/R3K2R b KQkq - 0 1", new ulong[] { 26, 568, 13744, 314346, 7594526, 179862938 }),
            ("Extra perft case 31", "r3k2r/8/8/8/8/8/8/1R2K2R b Kkq - 0 1", new ulong[] { 26, 583, 14252, 334705, 8198901, 198328929 }),
            ("Extra perft case 32", "r3k2r/8/8/8/8/8/8/2R1K2R b Kkq - 0 1", new ulong[] { 25, 560, 13592, 317324, 7710115, 185959088 }),
            ("Extra perft case 33", "r3k2r/8/8/8/8/8/8/R3K1R1 b Qkq - 0 1", new ulong[] { 25, 560, 13607, 320792, 7848606, 190755813 }),
            ("Extra perft case 34", "1r2k2r/8/8/8/8/8/8/R3K2R b KQk - 0 1", new ulong[] { 25, 567, 14095, 328965, 8153719, 195629489 }),
            ("Extra perft case 35", "2r1k2r/8/8/8/8/8/8/R3K2R b KQk - 0 1", new ulong[] { 25, 548, 13502, 312835, 7736373, 184411439 }),
            ("Extra perft case 36", "r3k1r1/8/8/8/8/8/8/R3K2R b KQq - 0 1", new ulong[] { 25, 547, 13579, 316214, 7878456, 189224276 }),
            ("Extra perft case 37", "8/1n4N1/2k5/8/8/5K2/1N4n1/8 w - - 0 1", new ulong[] { 14, 195, 2760, 38675, 570726, 8107539 }),
            ("Extra perft case 38", "8/1k6/8/5N2/8/4n3/8/2K5 w - - 0 1", new ulong[] { 11, 156, 1636, 20534, 223507, 2594412 }),
            ("Extra perft case 39", "8/8/4k3/3Nn3/3nN3/4K3/8/8 w - - 0 1", new ulong[] { 19, 289, 4442, 73584, 1198299, 19870403 }),
            ("Extra perft case 40", "K7/8/2n5/1n6/8/8/8/k6N w - - 0 1", new ulong[] { 3, 51, 345, 5301, 38348, 588695 }),
            ("Extra perft case 41", "k7/8/2N5/1N6/8/8/8/K6n w - - 0 1", new ulong[] { 17, 54, 835, 5910, 92250, 688780 }),
            ("Extra perft case 42", "8/1n4N1/2k5/8/8/5K2/1N4n1/8 b - - 0 1", new ulong[] { 15, 193, 2816, 40039, 582642, 8503277 }),
            ("Extra perft case 43", "8/1k6/8/5N2/8/4n3/8/2K5 b - - 0 1", new ulong[] { 16, 180, 2290, 24640, 288141, 3147566 }),
            ("Extra perft case 44", "8/8/3K4/3Nn3/3nN3/4k3/8/8 b - - 0 1", new ulong[] { 4, 68, 1118, 16199, 281190, 4405103 }),
            ("Extra perft case 45", "K7/8/2n5/1n6/8/8/8/k6N b - - 0 1", new ulong[] { 17, 54, 835, 5910, 92250, 688780 }),
            ("Extra perft case 46", "k7/8/2N5/1N6/8/8/8/K6n b - - 0 1", new ulong[] { 3, 51, 345, 5301, 38348, 588695 }),
            ("Extra perft case 47", "B6b/8/8/8/2K5/4k3/8/b6B w - - 0 1", new ulong[] { 17, 278, 4607, 76778, 1320507, 22823890 }),
            ("Extra perft case 48", "8/8/1B6/7b/7k/8/2B1b3/7K w - - 0 1", new ulong[] { 21, 316, 5744, 93338, 1713368, 28861171 }),
            ("Extra perft case 49", "k7/B7/1B6/1B6/8/8/8/K6b w - - 0 1", new ulong[] { 21, 144, 3242, 32955, 787524, 7881673 }),
            ("Extra perft case 50", "K7/b7/1b6/1b6/8/8/8/k6B w - - 0 1", new ulong[] { 7, 143, 1416, 31787, 310862, 7382896 }),
            ("Extra perft case 51", "B6b/8/8/8/2K5/5k2/8/b6B b - - 0 1", new ulong[] { 6, 106, 1829, 31151, 530585, 9250746 }),
            ("Extra perft case 52", "8/8/1B6/7b/7k/8/2B1b3/7K b - - 0 1", new ulong[] { 17, 309, 5133, 93603, 1591064, 29027891 }),
            ("Extra perft case 53", "k7/B7/1B6/1B6/8/8/8/K6b b - - 0 1", new ulong[] { 7, 143, 1416, 31787, 310862, 7382896 }),
            ("Extra perft case 54", "K7/b7/1b6/1b6/8/8/8/k6B b - - 0 1", new ulong[] { 21, 144, 3242, 32955, 787524, 7881673 }),
            ("Extra perft case 55", "7k/RR6/8/8/8/8/rr6/7K w - - 0 1", new ulong[] { 19, 275, 5300, 104342, 2161211, 44956585 }),
            ("Extra perft case 56", "R6r/8/8/2K5/5k2/8/8/r6R w - - 0 1", new ulong[] { 36, 1027, 29215, 771461, 20506480, 525169084 }),
            ("Extra perft case 57", "7k/RR6/8/8/8/8/rr6/7K b - - 0 1", new ulong[] { 19, 275, 5300, 104342, 2161211, 44956585 }),
            ("Extra perft case 58", "R6r/8/8/2K5/5k2/8/8/r6R b - - 0 1", new ulong[] { 36, 1027, 29227, 771368, 20521342, 524966748 }),
            ("Extra perft case 59", "6kq/8/8/8/8/8/8/7K w - - 0 1", new ulong[] { 2, 36, 143, 3637, 14893, 391507 }),
            ("Extra perft case 60", "6KQ/8/8/8/8/8/8/7k b - - 0 1", new ulong[] { 2, 36, 143, 3637, 14893, 391507 }),
            ("Extra perft case 61", "K7/8/8/3Q4/4q3/8/8/7k w - - 0 1", new ulong[] { 6, 35, 495, 8349, 166741, 3370175 }),
            ("Extra perft case 62", "6qk/8/8/8/8/8/8/7K b - - 0 1", new ulong[] { 22, 43, 1015, 4167, 105749, 419369 }),
            ("Extra perft case 63", "6KQ/8/8/8/8/8/8/7k b - - 0 1", new ulong[] { 2, 36, 143, 3637, 14893, 391507 }),
            ("Extra perft case 64", "K7/8/8/3Q4/4q3/8/8/7k b - - 0 1", new ulong[] { 6, 35, 495, 8349, 166741, 3370175 }),
            ("Extra perft case 65", "8/8/8/8/8/K7/P7/k7 w - - 0 1", new ulong[] { 3, 7, 43, 199, 1347, 6249 }),
            ("Extra perft case 66", "8/8/8/8/8/7K/7P/7k w - - 0 1", new ulong[] { 3, 7, 43, 199, 1347, 6249 }),
            ("Extra perft case 67", "K7/p7/k7/8/8/8/8/8 w - - 0 1", new ulong[] { 1, 3, 12, 80, 342, 2343 }),
            ("Extra perft case 68", "7K/7p/7k/8/8/8/8/8 w - - 0 1", new ulong[] { 1, 3, 12, 80, 342, 2343 }),
            ("Extra perft case 69", "8/2k1p3/3pP3/3P2K1/8/8/8/8 w - - 0 1", new ulong[] { 7, 35, 210, 1091, 7028, 34834 }),
            ("Extra perft case 70", "8/8/8/8/8/K7/P7/k7 b - - 0 1", new ulong[] { 1, 3, 12, 80, 342, 2343 }),
            ("Extra perft case 71", "8/8/8/8/8/7K/7P/7k b - - 0 1", new ulong[] { 1, 3, 12, 80, 342, 2343 }),
            ("Extra perft case 72", "K7/p7/k7/8/8/8/8/8 b - - 0 1", new ulong[] { 3, 7, 43, 199, 1347, 6249 }),
            ("Extra perft case 73", "7K/7p/7k/8/8/8/8/8 b - - 0 1", new ulong[] { 3, 7, 43, 199, 1347, 6249 }),
            ("Extra perft case 74", "8/2k1p3/3pP3/3P2K1/8/8/8/8 b - - 0 1", new ulong[] { 5, 35, 182, 1091, 5408, 34822 }),
            ("Extra perft case 75", "8/8/8/8/8/4k3/4P3/4K3 w - - 0 1", new ulong[] { 2, 8, 44, 282, 1814, 11848 }),
            ("Extra perft case 76", "4k3/4p3/4K3/8/8/8/8/8 b - - 0 1", new ulong[] { 2, 8, 44, 282, 1814, 11848 }),
            ("Extra perft case 77", "8/8/7k/7p/7P/7K/8/8 w - - 0 1", new ulong[] { 3, 9, 57, 360, 1969, 10724 }),
            ("Extra perft case 78", "8/8/k7/p7/P7/K7/8/8 w - - 0 1", new ulong[] { 3, 9, 57, 360, 1969, 10724 }),
            ("Extra perft case 79", "8/8/3k4/3p4/3P4/3K4/8/8 w - - 0 1", new ulong[] { 5, 25, 180, 1294, 8296, 53138 }),
            ("Extra perft case 80", "8/3k4/3p4/8/3P4/3K4/8/8 w - - 0 1", new ulong[] { 8, 61, 483, 3213, 23599, 157093 }),
            ("Extra perft case 81", "8/8/3k4/3p4/8/3P4/3K4/8 w - - 0 1", new ulong[] { 8, 61, 411, 3213, 21637, 158065 }),
            ("Extra perft case 82", "k7/8/3p4/8/3P4/8/8/7K w - - 0 1", new ulong[] { 4, 15, 90, 534, 3450, 20960 }),
            ("Extra perft case 83", "8/8/7k/7p/7P/7K/8/8 b - - 0 1", new ulong[] { 3, 9, 57, 360, 1969, 10724 }),
            ("Extra perft case 84", "8/8/k7/p7/P7/K7/8/8 b - - 0 1", new ulong[] { 3, 9, 57, 360, 1969, 10724 }),
            ("Extra perft case 85", "8/8/3k4/3p4/3P4/3K4/8/8 b - - 0 1", new ulong[] { 5, 25, 180, 1294, 8296, 53138 }),
            ("Extra perft case 86", "8/3k4/3p4/8/3P4/3K4/8/8 b - - 0 1", new ulong[] { 8, 61, 411, 3213, 21637, 158065 }),
            ("Extra perft case 87", "8/8/3k4/3p4/8/3P4/3K4/8 b - - 0 1", new ulong[] { 8, 61, 483, 3213, 23599, 157093 }),
            ("Extra perft case 88", "k7/8/3p4/8/3P4/8/8/7K b - - 0 1", new ulong[] { 4, 15, 89, 537, 3309, 21104 }),
            ("Extra perft case 89", "7k/3p4/8/8/3P4/8/8/K7 w - - 0 1", new ulong[] { 4, 19, 117, 720, 4661, 32191 }),
            ("Extra perft case 90", "7k/8/8/3p4/8/8/3P4/K7 w - - 0 1", new ulong[] { 5, 19, 116, 716, 4786, 30980 }),
            ("Extra perft case 91", "k7/8/8/7p/6P1/8/8/K7 w - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 92", "k7/8/7p/8/8/6P1/8/K7 w - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 93", "k7/8/8/6p1/7P/8/8/K7 w - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 94", "k7/8/6p1/8/8/7P/8/K7 w - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 95", "k7/8/8/3p4/4p3/8/8/7K w - - 0 1", new ulong[] { 3, 15, 84, 573, 3013, 22886 }),
            ("Extra perft case 96", "k7/8/3p4/8/8/4P3/8/7K w - - 0 1", new ulong[] { 4, 16, 101, 637, 4271, 28662 }),
            ("Extra perft case 97", "7k/3p4/8/8/3P4/8/8/K7 b - - 0 1", new ulong[] { 5, 19, 117, 720, 5014, 32167 }),
            ("Extra perft case 98", "7k/8/8/3p4/8/8/3P4/K7 b - - 0 1", new ulong[] { 4, 19, 117, 712, 4658, 30749 }),
            ("Extra perft case 99", "k7/8/8/7p/6P1/8/8/K7 b - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 100", "k7/8/7p/8/8/6P1/8/K7 b - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 101", "k7/8/8/6p1/7P/8/8/K7 b - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 102", "k7/8/6p1/8/8/7P/8/K7 b - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 103", "k7/8/8/3p4/4p3/8/8/7K b - - 0 1", new ulong[] { 5, 15, 102, 569, 4337, 22579 }),
            ("Extra perft case 104", "k7/8/3p4/8/8/4P3/8/7K b - - 0 1", new ulong[] { 4, 16, 101, 637, 4271, 28662 }),
            ("Extra perft case 105", "7k/8/8/p7/1P6/8/8/7K w - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 106", "7k/8/p7/8/8/1P6/8/7K w - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 107", "7k/8/8/1p6/P7/8/8/7K w - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 108", "7k/8/1p6/8/8/P7/8/7K w - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 109", "k7/7p/8/8/8/8/6P1/K7 w - - 0 1", new ulong[] { 5, 25, 161, 1035, 7574, 55338 }),
            ("Extra perft case 110", "k7/6p1/8/8/8/8/7P/K7 w - - 0 1", new ulong[] { 5, 25, 161, 1035, 7574, 55338 }),
            ("Extra perft case 111", "3k4/3pp3/8/8/8/8/3PP3/3K4 w - - 0 1", new ulong[] { 7, 49, 378, 2902, 24122, 199002 }),
            ("Extra perft case 112", "7k/8/8/p7/1P6/8/8/7K b - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 113", "7k/8/p7/8/8/1P6/8/7K b - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 114", "7k/8/8/1p6/P7/8/8/7K b - - 0 1", new ulong[] { 5, 22, 139, 877, 6112, 41874 }),
            ("Extra perft case 115", "7k/8/1p6/8/8/P7/8/7K b - - 0 1", new ulong[] { 4, 16, 101, 637, 4354, 29679 }),
            ("Extra perft case 116", "k7/7p/8/8/8/8/6P1/K7 b - - 0 1", new ulong[] { 5, 25, 161, 1035, 7574, 55338 }),
            ("Extra perft case 117", "k7/6p1/8/8/8/8/7P/K7 b - - 0 1", new ulong[] { 5, 25, 161, 1035, 7574, 55338 }),
            ("Extra perft case 118", "3k4/3pp3/8/8/8/8/3PP3/3K4 b - - 0 1", new ulong[] { 7, 49, 378, 2902, 24122, 199002 }),
            ("Extra perft case 119", "8/Pk6/8/8/8/8/6Kp/8 w - - 0 1", new ulong[] { 11, 97, 887, 8048, 90606, 1030499 }),
            ("Extra perft case 120", "n1n5/1Pk5/8/8/8/8/5Kp1/5N1N w - - 0 1", new ulong[] { 24, 421, 7421, 124608, 2193768, 37665329 }),
            ("Extra perft case 121", "8/PPPk4/8/8/8/8/4Kppp/8 w - - 0 1", new ulong[] { 18, 270, 4699, 79355, 1533145, 28859283 }),
            ("Extra perft case 122", "n1n5/PPPk4/8/8/8/8/4Kppp/5N1N w - - 0 1", new ulong[] { 24, 496, 9483, 182838, 3605103, 71179139 }),
            ("Extra perft case 123", "8/Pk6/8/8/8/8/6Kp/8 b - - 0 1", new ulong[] { 11, 97, 887, 8048, 90606, 1030499 }),
            ("Extra perft case 124", "n1n5/1Pk5/8/8/8/8/5Kp1/5N1N b - - 0 1", new ulong[] { 24, 421, 7421, 124608, 2193768, 37665329 }),
            ("Extra perft case 125", "8/PPPk4/8/8/8/8/4Kppp/8 b - - 0 1", new ulong[] { 18, 270, 4699, 79355, 1533145, 28859283 }),
            ("Extra perft case 126", "n1n5/PPPk4/8/8/8/8/4Kppp/5N1N b - - 0 1", new ulong[] { 24, 496, 9483, 182838, 3605103, 71179139 }),
        };

        private static void PerftSection(Report r, Pieces? custom, string entered)
        {
            if (custom != null)
            {
                r.Heading("Your FEN");
                var perft = new Perft { Position = Load(entered) };
                for (int d = 1; d <= 3; d++) r.Line($"depth {d}: {perft.Generate(d, 0)}");
            }
            r.Heading("Hand-picked positions");
            foreach (var (note, fen, expected) in PerftCases)
            {
                r.Test($"{note}: depths 1 to {expected.Length}", () =>
                {
                    var problems = new List<string>();
                    var pos = Load(fen);
                    var perft = new Perft { Position = pos };
                    for (int d = 1; d <= expected.Length; d++)
                    {
                        ulong got = perft.Generate(d, 0);
                        if (got != expected[d - 1])
                        {
                            problems.Add($"depth {d}: expected {expected[d - 1]}, got {got}");
                            break; // deeper counts are meaningless once one depth is wrong
                        }
                    }
                    problems.AddRange(Differences(pos, Load(fen))); // make/unmake must leave the position as loaded
                    var board = BoardProblem(pos);
                    if (board != null) problems.Add(board);
                    return problems;
                });
            }
            r.Heading("Reuse");
            r.Test("The same Perft object gives the same answer twice (move lists are cleared and refilled)", () =>
            {
                var problems = new List<string>();
                var perft = new Perft { Position = Load(StartFen) };
                ulong first = perft.Generate(3, 0), second = perft.Generate(3, 0);
                if (first != 8902) problems.Add($"first run: expected 8902, got {first}");
                if (second != first) problems.Add($"second run gave {second}, first gave {first}");
                return problems;
            });
        }

        // =====================================================================
        // Section: speed (timed Perft.Generate). Run in Release without the debugger (Ctrl+F5).
        // Counts verified with an independent generator (and match the CPW Perft Results page).
        // =====================================================================
        private static readonly (string Note, string Fen, int Depth, ulong Expected)[] SpeedCases =
        {
            ("CPW initial position, depth 6", StartFen, 6, 119060324),
            ("CPW position 2 (Kiwipete), depth 5", Kiwipete, 5, 193690690),
        };

        private static void SpeedSection(Report r)
        {
            r.Line("One warm-up run, then 3 timed runs per position. Only the top-level Generate call is timed.");
            foreach (var (note, fen, depth, expected) in SpeedCases)
            {
                r.Heading(note);
                var perft = new Perft { Position = Load(fen) };
                perft.Generate(depth - 1, 0); // warm-up so JIT compilation is not timed
                for (int run = 1; run <= 3; run++)
                {
                    long bytesBefore = GC.GetAllocatedBytesForCurrentThread();
                    int gcBefore = GC.CollectionCount(0);
                    var stopwatch = Stopwatch.StartNew();
                    ulong nodes = perft.Generate(depth, 0);
                    stopwatch.Stop();
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - bytesBefore;
                    int collections = GC.CollectionCount(0) - gcBefore;
                    double seconds = stopwatch.Elapsed.TotalSeconds;
                    string check = nodes == expected ? "" : $" WRONG COUNT, expected {expected}";
                    r.Line($"run {run}: {nodes} nodes{check}, {stopwatch.ElapsedMilliseconds} ms, {nodes / seconds / 1e6:F2} M nodes/s, {bytes / 1048576.0:F1} MB allocated ({bytes / (double)nodes:F1} bytes per node), {collections} gen-0 GCs");
                }
            }
        }

        // =====================================================================
        // Section: attacked squares (IsSquareAttacked)
        // KingIsWhite = colour of the king that would stand on the square, so the attackers are the other colour.
        // =====================================================================
        private static readonly (string Note, string Fen, bool KingIsWhite, string Square, bool MinusKing, bool Expected)[] AttackCases =
        {
            ("White pawn attacks diagonally forward", "4k3/8/8/8/4P3/8/8/4K3 w - - 0 1", false, "d5", false, true),
            ("White pawn does not attack straight ahead (a push is not an attack)", "4k3/8/8/8/4P3/8/8/4K3 w - - 0 1", false, "e5", false, false),
            ("Black pawn attacks diagonally downward", "4k3/8/8/4p3/8/8/8/4K3 w - - 0 1", true, "d4", false, true),
            ("Black pawn does not attack backwards", "4k3/8/8/4p3/8/8/8/4K3 w - - 0 1", true, "d6", false, false),
            ("Rook attacks the first blocker on its file", "4r1k1/8/8/8/8/4P3/8/4K3 w - - 0 1", true, "e3", false, true),
            ("Rook does not see through the blocker", "4r1k1/8/8/8/8/4P3/8/4K3 w - - 0 1", true, "e2", false, false),
            ("King on e2 shields e1 from the e8 rook (real occupancy)", "4r1k1/8/8/8/8/8/4K3/8 w - - 0 1", true, "e1", false, false),
            ("Same square with the moving king removed: the rook now reaches e1", "4r1k1/8/8/8/8/8/4K3/8 w - - 0 1", true, "e1", true, true),
            ("Bishop attacks along its diagonal", "4k3/8/8/8/3b4/8/8/4K3 w - - 0 1", true, "f2", false, true),
            ("Bishop does not attack straight down", "4k3/8/8/8/3b4/8/8/4K3 w - - 0 1", true, "d3", false, false),
            ("Knight attacks an L-shaped square", "4k3/8/8/8/3n4/8/8/4K3 w - - 0 1", true, "e2", false, true),
            ("Knight does not attack the adjacent square", "4k3/8/8/8/3n4/8/8/4K3 w - - 0 1", true, "e3", false, false),
            ("Only the moving side's king is removed: the black king still blocks the a8 rook", "r3k3/8/8/8/8/8/8/4K3 w - - 0 1", true, "h8", true, false),
            ("Control for the case above: the a8 rook does attack d8", "r3k3/8/8/8/8/8/8/4K3 w - - 0 1", true, "d8", true, true),
        };
        // =====================================================================
        // Section: eval (Evalutation.Evaluate), score from the side to move's view in the network's raw units.
        // Expected values worked out by hand from PieceSquareTables and confirmed with an independent script.
        // =====================================================================
        private static readonly (string Note, string Fen, int Expected)[] EvalCases =
        {
            ("Kings only on e1 and e8: the two king terms cancel", "4k3/8/8/8/8/8/8/4K3 w - - 0 1", 0),
            ("White pawn on a7: 324 + 506, kings cancel", "4k3/P7/8/8/8/8/8/4K3 w - - 0 1", 830),
            ("Same board, black to move: the sign flips", "4k3/P7/8/8/8/8/8/4K3 b - - 0 1", -830),
            ("Black pawn on a2, black to move: tests the square XOR 56 mirror", "4k3/8/8/8/8/8/p7/4K3 b - - 0 1", 830),
            ("White queen on d1: 1845 - 201", "4k3/8/8/8/8/8/8/3QK3 w - - 0 1", 1644),
            ("White king g1 (+109) against black king e8 (+50): king table orientation", "4k3/8/8/8/8/8/8/6K1 w - - 0 1", 59),
            ("Start position, white to move: symmetric, so 0", StartFen, 0),
            ("Start position, black to move", "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR b KQkq - 0 1", 0),
            ("CPW position 4, white to move", Pos4, 67),
            ("CPW position 4 colour-swapped, black to move: same score as the original", Pos4Mirrored, 67),
        };

        private static void EvalSection(Report r, Pieces? custom)
        {
            var evaluator = new Evalutation();
            if (custom != null)
            {
                r.Heading("Your FEN");
                r.Line($"Score for the side to move: {evaluator.Evaluate(custom)}");
            }
            r.Heading("Hand-computed positions");
            foreach (var (note, fen, expected) in EvalCases)
            {
                r.Test($"{note}: expected {expected}", () =>
                {
                    int got = evaluator.Evaluate(Load(fen));
                    return got == expected ? new List<string>() : new List<string> { $"returned {got}" };
                });
            }
            r.Heading("Reuse");
            r.Test("One object evaluating Kiwipete first, then a kings-only position, gives 0 (no totals left over)", () =>
            {
                var reused = new Evalutation();
                reused.Evaluate(Load(Kiwipete));
                int got = reused.Evaluate(Load("4k3/8/8/8/8/8/8/4K3 w - - 0 1"));
                return got == 0 ? new List<string>() : new List<string> { $"returned {got}, expected 0" };
            });
        }
        // =====================================================================
        // Section: search (MoveSelection.RootMove / AlphaBeta), fixed depth, no quiescence.
        // Expected scores and best moves came from an independent plain-minimax script (no pruning, no engine code)
        // that uses the same piece-square tables and the same mate/stalemate rules. Moves are from-to only.
        // =====================================================================
        private static readonly (string Note, string Fen, int Depth, int Expected, string[] Moves)[] SearchCases =
        {
            ("Back-rank mate in 1: a1a8 is the only mating move", "6k1/5ppp/8/8/8/8/8/R3K3 w - - 0 1", 2, 99999, new[] { "a1a8" }),
            ("Same position one ply deeper: the mate score does not change", "6k1/5ppp/8/8/8/8/8/R3K3 w - - 0 1", 3, 99999, new[] { "a1a8" }),
            ("Scholar's mate: h5f7 is the only mating move", "r1bqkb1r/pppp1ppp/2n2n2/4p2Q/2B1P3/8/PPPP1PPP/RNB1K1NR w KQkq - 4 4", 2, 99999, new[] { "h5f7" }),
            ("Scholar's mate, depth 3", "r1bqkb1r/pppp1ppp/2n2n2/4p2Q/2B1P3/8/PPPP1PPP/RNB1K1NR w KQkq - 4 4", 3, 99999, new[] { "h5f7" }),
            ("Stalemate: no moves and score 0 (not a win, not a loss)", "7k/5Q2/6K1/8/8/8/8/8 b - - 0 1", 2, 0, Array.Empty<string>()),
            ("Start position depth 1", StartFen, 1, 257, new[] { "b1c3" }),
            ("Start position depth 2", StartFen, 2, 0, new[] { "b1c3" }),
            ("Start position depth 3 (b1c3 and g1f3 tie)", StartFen, 3, 253, new[] { "b1c3", "g1f3" }),
            ("Start position depth 4 (b1c3 and g1f3 tie)", StartFen, 4, 0, new[] { "b1c3", "g1f3" }),
            ("Kiwipete depth 1: the queen takes on f6", Kiwipete, 1, 1444, new[] { "f3f6" }),
            ("Kiwipete depth 2", Kiwipete, 2, -157, new[] { "e2a6" }),
            ("Kiwipete depth 3", Kiwipete, 3, 1278, new[] { "e2a6" }),
            ("CPW position 3 depth 3", Pos3, 3, 395, new[] { "b4f4" }),
            ("CPW position 4 depth 3", Pos4, 3, -287, new[] { "c4c5" }),
            ("CPW position 4 mirrored, black to move: same score as the original", Pos4Mirrored, 3, -287, new[] { "c5c4" }),
            ("CPW position 5 depth 3: promotes on c8 (queen and rook tie)", Pos5, 3, 1642, new[] { "d7c8" }),
            ("CPW position 6 depth 3", Pos6, 3, 555, new[] { "c3d5" }),
                 ("50-move rule: a rook move makes the clock 100 (a draw, 0), so a pawn move is best", "4k3/8/8/8/8/8/P7/4K2R w - - 99 80", 2, 1628, new[] { "a2a4" }),
            ("50-move rule, depth 3", "4k3/8/8/8/8/8/P7/4K2R w - - 99 80", 3, 2072, new[] { "a2a4" }),
            ("Checkmate on the 100th half-move still counts as mate, not a draw", "6k1/5ppp/8/8/8/8/8/R3K3 w - - 99 80", 2, 99999, new[] { "a1a8" }),
        };

        // Plain negamax with no pruning, using the page's own generator. Alpha-beta must return exactly the same score.
        private static int PlainNegamax(Pieces pos, Evalutation evaluator, int depth, int ply)
        {
            if (depth == 0) return evaluator.Evaluate(pos);
            var moves = Generate(pos).Moves;
            if (moves.Count == 0)
                return Legal.GenerateCheckMask(pos.WhiteToMove, pos) == ulong.MaxValue ? 0 : ply - PieceSquareTables.MateScore;
            int best = -1000000;
            foreach (var m in moves)
            {
                Make(pos, m);
                best = Math.Max(best, -PlainNegamax(pos, evaluator, depth - 1, ply + 1));
                pos.UnmakeMove();
            }
            return best;
        }

        private static readonly (string Note, string Fen, int MaxDepth)[] PruningCases =
        {
            ("Start position", StartFen, 4),
            ("Kiwipete", Kiwipete, 3),
            ("CPW position 3", Pos3, 3),
            ("En passant for white", EnPassantWhite, 3),
            ("CPW position 4", Pos4, 3),
            ("CPW position 4 mirrored", Pos4Mirrored, 3),
            ("CPW position 5", Pos5, 3),
            ("CPW position 6", Pos6, 3),
            ("Both sides can castle", CastleBoth, 3),
        };

        private static void SearchSection(Report r, Pieces? custom, string entered)
        {
            if (custom != null)
            {
                r.Heading("Your FEN");
                for (int d = 1; d <= 4; d++)
                {
                    var search = new MoveSelection { Position = Load(entered) };
                    var (score, move) = search.RootMove(d);
                    r.Line($"depth {d}: score {score}, best move {(move.HasValue ? MoveLabel(move.Value) : "none")}");
                }
            }
            r.Heading("Hand-picked positions (scores from the independent script)");
            foreach (var (note, fen, depth, expected, moves) in SearchCases)
            {
                r.Test($"{note}: depth {depth}, expected {expected}", () =>
                {
                    var problems = new List<string>();
                    var pos = Load(fen);
                    var search = new MoveSelection { Position = pos };
                    var (score, move) = search.RootMove(depth);
                    if (score != expected) problems.Add($"score {score}, expected {expected}");
                    if (moves.Length == 0)
                    {
                        if (move.HasValue) problems.Add($"expected no move, got {MoveName(move.Value)}");
                    }
                    else if (!move.HasValue) problems.Add("no move returned");
                    else if (!moves.Contains(MoveName(move.Value))) problems.Add($"best move {MoveName(move.Value)}, expected one of {string.Join(" ", moves)}");
                    problems.AddRange(Differences(pos, Load(fen)).Select(d => "after search: " + d));
                    return problems;
                });
            }
            r.Heading("Iterative deepening gives the same answer as a fixed-depth search (no time limit)");
            foreach (var (note, fen, depth, expected, moves) in SearchCases)
            {
                r.Test($"{note}: iterative deepening to depth {depth}", () =>
                {
                    var problems = new List<string>();
                    var pos = Load(fen);
                    var (score, move) = new MoveSelection { Position = pos }.IterativeDeepening(depth, 0);
                    if (score != expected) problems.Add($"score {score}, expected {expected}");
                    if (moves.Length == 0)
                    {
                        if (move.HasValue) problems.Add($"expected no move, got {MoveName(move.Value)}");
                    }
                    else if (!move.HasValue) problems.Add("no move returned");
                    else if (!moves.Contains(MoveName(move.Value))) problems.Add($"best move {MoveName(move.Value)}, expected one of {string.Join(" ", moves)}");
                    problems.AddRange(Differences(pos, Load(fen)).Select(d => "after search: " + d));
                    return problems;
                });
            }
            r.Test("Time limit: Kiwipete to depth 8 with 200 ms stops in time, returns a legal move and restores the position", () =>
            {
                var problems = new List<string>();
                var pos = Load(Kiwipete);
                var timer = Stopwatch.StartNew();
                var (score, move) = new MoveSelection { Position = pos }.IterativeDeepening(8, 200);
                timer.Stop();
                if (timer.ElapsedMilliseconds > 1000) problems.Add($"took {timer.ElapsedMilliseconds} ms for a 200 ms limit");
                if (!move.HasValue) problems.Add("no move returned");
                else if (!Generate(Load(Kiwipete)).Moves.Any(m => m.From == move.Value.From && m.To == move.Value.To && m.Flag == move.Value.Flag))
                    problems.Add($"{MoveName(move.Value)} is not a legal move in this position");
                problems.AddRange(Differences(pos, Load(Kiwipete)).Select(d => "after the abort: " + d));
                return problems;
            });
            r.Test("Repetition: after 1.Nf3 Nf6 2.Ng1, Ng8 repeats the start position and scores 0", () =>
            {
                var problems = new List<string>();
                var pos = Load("rnb1kbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1");
                Make(pos, Sq("g1"), Sq("f3"), Flags.Quiet);
                Make(pos, Sq("g8"), Sq("f6"), Flags.Quiet);
                Make(pos, Sq("f3"), Sq("g1"), Flags.Quiet);
                foreach (int depth in new[] { 2, 3 })
                {
                    var (score, move) = new MoveSelection { Position = pos }.RootMove(depth);
                    if (score != 0) problems.Add($"depth {depth}: score {score}, expected 0");
                    if (!move.HasValue || MoveName(move.Value) != "f6g8")
                        problems.Add($"depth {depth}: best move {(move.HasValue ? MoveName(move.Value) : "none")}, expected f6g8");
                }
                return problems;
            });
            r.Heading("Alpha-beta against plain negamax (same score at every depth, and the position is restored)");
            foreach (var (note, fen, maxDepth) in PruningCases)
            {
                r.Test($"{note}: depths 1 to {maxDepth}", () =>
                {
                    var problems = new List<string>();
                    var evaluator = new Evalutation();
                    for (int d = 1; d <= maxDepth; d++)
                    {
                        int plain = PlainNegamax(Load(fen), evaluator, d, 0);
                        var pos = Load(fen);
                        var search = new MoveSelection { Position = pos };
                        int rootScore = search.RootMove(d).Item1;
                        int fullWindow = search.AlphaBeta(-1000000, 1000000, d, 0, false);
                        if (rootScore != plain) problems.Add($"depth {d}: RootMove {rootScore}, plain negamax {plain}");
                        if (fullWindow != plain) problems.Add($"depth {d}: AlphaBeta {fullWindow}, plain negamax {plain}");
                        problems.AddRange(Differences(pos, Load(fen)).Select(x => $"depth {d} after search: " + x));
                    }
                    return problems;
                });
            }
        }
        private static readonly string[] AttackReferenceFens = { Kiwipete, Pos3, Pos5 };

        private static void AttackSection(Report r, Pieces? custom, string entered)
        {
            if (custom != null)
            {
                r.Heading("Your FEN against the slow reference");
                r.Test("Your FEN: every square, both colours, with and without the moving king", () => SlowAttackMismatches(custom));
            }
            r.Heading("Hand-picked squares");
            foreach (var (note, fen, kingIsWhite, square, minusKing, expected) in AttackCases)
            {
                r.Test($"{note}: {square} {(expected ? "attacked" : "not attacked")}", () =>
                {
                    bool got = Attacked(Load(fen), kingIsWhite, Sq(square), minusKing);
                    return got == expected ? new List<string>() : new List<string> { $"returned {got}, expected {expected}" };
                });
            }
            r.Heading("Every square against the slow reference (CreateAllMoves, no magic tables)");
            foreach (var fen in AttackReferenceFens)
                r.Test(fen, () => SlowAttackMismatches(Load(fen)));
        }

        // =====================================================================
        // Section: FEN loader
        // =====================================================================
        private static readonly (string Note, string Fen)[] PlacementCases =
        {
            ("Start position", StartFen),
            ("Kings in the a8 and h8 corners: catches a mirrored board", "k6K/8/8/8/8/8/8/8 w - - 0 1"),
            ("Kings in the a1 and h1 corners: catches a mirrored board", "8/8/8/8/8/8/8/K6k w - - 0 1"),
            ("Digits at the start and end of ranks", "4k2r/8/8/8/8/8/8/R3K3 w Qk - 0 1"),
            ("Kiwipete: dense middlegame position", Kiwipete),
        };

        private static readonly (string Note, string Fen, bool White, byte Rights, ulong Ep, int Half, int Full)[] FieldCases =
        {
            ("Start: all four rights, white to move, counters 0 and 1", StartFen, true, AllRights, 0UL, 0, 1),
            ("Black to move, only K and q rights, counters 5 and 20", "r3k2r/8/8/8/8/8/8/R3K2R b Kq - 5 20", false, (byte)(WhiteShort | BlackLong), 0UL, 5, 20),
            ("En passant d6 is stored as the d6 bit", "4k3/8/8/3pP3/8/8/8/4K3 w - d6 0 3", true, 0, 1UL << Sq("d6"), 0, 3),
            ("En passant e3 with black to move", "4k3/8/8/8/3pP3/8/8/4K3 b - e3 0 3", false, 0, 1UL << Sq("e3"), 0, 3),
            ("Last two fields missing: counters default to 0 and 1", "4k3/8/8/8/8/8/8/4K3 w - -", true, 0, 0UL, 0, 1),
        };

        private static readonly (string Note, string FenA, string FenB, bool SameKey)[] KeyCases =
        {
            ("Loading the same FEN twice gives the same key", CastleBoth, CastleBoth, true),
            ("Side to move is part of the key", CastleBoth, CastleBothBlack, false),
            ("Castling rights are part of the key", CastleBoth, "r3k2r/8/8/8/8/8/8/R3K2R w - - 0 1", false),
            ("The en passant square is part of the key", EnPassantWhite, "4k3/8/8/3pP3/8/8/8/4K3 w - - 0 1", false),
            ("Halfmove and fullmove counters are not part of the key", CastleBoth, "r3k2r/8/8/8/8/8/8/R3K2R w KQkq - 37 90", true),
        };

        private static readonly (string Note, string Fen)[] BadFens =
        {
            ("Empty string", ""),
            ("Only 7 ranks, both kings present: rank count must be checked, not just the king count", "4k3/8/8/8/8/8/4K3 w - -"),
            ("A rank adds up to 9 squares", "4k3/8/8/8/8/8/8/4K4 w - -"),
            ("Unknown piece letter", "4k3/8/8/8/8/8/8/4X3 w - -"),
            ("Two white kings", "4k3/8/8/8/8/8/8/K3K3 w - -"),
            ("Side to move is not w or b", "4k3/8/8/8/8/8/8/4K3 x - -"),
        };

        private static void FenSection(Report r, Pieces? custom, string entered)
        {
            if (custom != null)
            {
                r.Heading("Your FEN");
                r.Line($"Side {(custom.WhiteToMove ? "white" : "black")}, rights {custom.CastlingRights}, en passant 0x{custom.EnPassant:X}, halfmove {custom.HalfMoveClock}, fullmove {custom.FullMoves}, key 0x{custom.Key:X16}");
                r.Test("Your FEN: the board written back equals the FEN's first field", () => PlacementProblems(custom, entered));
                r.Test("Your FEN: bitboards, PieceList and key are consistent", () => ProblemList(BoardProblem(custom)));
            }

            r.Heading("Piece placement written back equals the FEN text");
            foreach (var (note, fen) in PlacementCases)
                r.Test(note, () => { var pos = Load(fen); var p = PlacementProblems(pos, fen); p.AddRange(ProblemList(BoardProblem(pos))); return p; });

            r.Heading("Other fields");
            foreach (var (note, fen, white, rights, ep, half, full) in FieldCases)
            {
                r.Test(note, () =>
                {
                    var pos = Load(fen);
                    var p = new List<string>();
                    if (pos.WhiteToMove != white) p.Add($"WhiteToMove is {pos.WhiteToMove}, expected {white}");
                    if (pos.CastlingRights != rights) p.Add($"CastlingRights is {pos.CastlingRights}, expected {rights}");
                    if (pos.EnPassant != ep) p.Add($"EnPassant is 0x{pos.EnPassant:X}, expected 0x{ep:X}");
                    if (pos.HalfMoveClock != half) p.Add($"HalfMoveClock is {pos.HalfMoveClock}, expected {half}");
                    if (pos.FullMoves != full) p.Add($"FullMoves is {pos.FullMoves}, expected {full}");
                    return p;
                });
            }

            r.Heading("Key");
            foreach (var (note, fenA, fenB, same) in KeyCases)
            {
                r.Test(note, () =>
                {
                    bool equal = Load(fenA).Key == Load(fenB).Key;
                    return equal == same ? new List<string>() : new List<string> { equal ? "keys are equal, should differ" : "keys differ, should be equal" };
                });
            }
            r.Test("En passant key: none adds nothing, and the key depends on the file only (e3 equals e6)", () =>
            {
                var p = new List<string>();
                if (ZobristRandoms.EnPassantKey(0UL) != 0UL) p.Add("no en passant square should hash to 0");
                if (ZobristRandoms.EnPassantKey(1UL << Sq("e3")) != ZobristRandoms.EnPassantKey(1UL << Sq("e6"))) p.Add("e3 and e6 should give the same key");
                if (ZobristRandoms.EnPassantKey(1UL << Sq("a3")) == 0UL) p.Add("a real en passant square hashed to 0");
                return p;
            });

            r.Heading("Invalid FENs must be rejected");
            foreach (var (note, fen) in BadFens)
            {
                r.Test(note, () =>
                {
                    try { Load(fen); }
                    catch (Exception) { return new List<string>(); }
                    return new List<string> { "no exception was thrown, the loader accepted it" };
                });
            }

            r.Heading("Reusing one Pieces object");
            r.Test("Busy position then bare position equals a fresh load of the bare position", () =>
            {
                var reused = Load(Kiwipete);
                reused.FENLoader("4k3/8/8/8/8/8/8/4K3 b - - 2 5");
                return Differences(reused, Load("4k3/8/8/8/8/8/8/4K3 b - - 2 5"));
            });
            r.Test("En passant square and castling rights from the previous FEN are cleared", () =>
            {
                var reused = Load("4k3/8/8/3pP3/8/8/8/4K3 w KQ d6 0 1");
                reused.FENLoader("4k3/8/8/8/8/8/8/4K3 w - - 0 1");
                var p = new List<string>();
                if (reused.EnPassant != 0UL) p.Add($"EnPassant is still 0x{reused.EnPassant:X}");
                if (reused.CastlingRights != 0) p.Add($"CastlingRights is still {reused.CastlingRights}");
                return p;
            });
        }

        // =====================================================================
        // Section: make / unmake
        // =====================================================================
        private static readonly (string Note, string Fen)[] RoundTripCases =
        {
            ("Start position: pushes, double pushes, knight moves", StartFen),
            ("Kiwipete: castling, captures, rook and king moves clearing rights", Kiwipete),
            ("CPW position 3: rook moves and an en passant pin", Pos3),
            ("CPW position 4 mirrored: black to move, promotions", Pos4Mirrored),
            ("CPW position 5: promotions and promotion captures", Pos5),
            ("White castles both sides", CastleBoth),
            ("Black castles both sides", CastleBothBlack),
            ("White en passant capture", EnPassantWhite),
            ("Black en passant capture", EnPassantBlack),
        };

        private static readonly string[] TwoDeepFens = { Kiwipete, Pos5 };

        // Each case: the position after the move is written out as a FEN and loaded, so the made position
        // must equal it in every field, including the key. The expected FENs were produced by the independent generator.
        private static readonly (string Note, string Fen, string From, string To, Flags Flag, string After)[] HandCases =
        {
            ("Double push sets the en passant square and flips the side", StartFen, "e2", "e4", Flags.DoublePush, "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1"),
            ("Black double push sets e6 and raises the fullmove number", "rnbqkbnr/pppppppp/8/8/4P3/8/PPPP1PPP/RNBQKBNR b KQkq e3 0 1", "e7", "e5", Flags.DoublePush, "rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKBNR w KQkq e6 0 2"),
            ("A capture resets the halfmove clock", "4k3/8/8/3p4/4P3/8/8/4K3 w - - 5 10", "e4", "d5", Flags.Capture, "4k3/8/8/3P4/8/8/8/4K3 b - - 0 10"),
            ("A quiet knight move clears en passant and adds to the clock", "rnbqkbnr/pppp1ppp/8/4p3/4P3/8/PPPP1PPP/RNBQKBNR w KQkq e6 0 2", "g1", "f3", Flags.Quiet, "rnbqkbnr/pppp1ppp/8/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R b KQkq - 1 2"),
            ("Rook takes rook on a8: the from-square and capture-square rights both go", CastleBoth, "a1", "a8", Flags.Capture, "R3k2r/8/8/8/8/8/8/4K2R b Kk - 0 1"),
            ("A king move removes both of that side's rights", CastleBoth, "e1", "e2", Flags.Quiet, "r3k2r/8/8/8/8/8/4K3/R6R b kq - 1 1"),
            ("White long castle: the rook jumps a1 to d1", CastleBoth, "e1", "c1", Flags.LongCastle, "r3k2r/8/8/8/8/8/8/2KR3R b kq - 1 1"),
            ("Black short castle: the rook jumps h8 to f8 and the fullmove number rises", CastleBothBlack, "e8", "g8", Flags.ShortCastle, "r4rk1/8/8/8/8/8/8/R3K2R w KQ - 1 2"),
            ("White en passant removes the pawn behind d6", EnPassantWhite, "e5", "d6", Flags.EnPassant, "4k3/8/3P4/8/8/8/8/4K3 b - - 0 1"),
            ("Black en passant removes the pawn behind e3", EnPassantBlack, "d4", "e3", Flags.EnPassant, "4k3/8/8/8/8/4p3/8/4K3 w - - 0 2"),
            ("Promotion to a queen", "4k3/P7/8/8/8/8/8/4K3 w - - 0 1", "a7", "a8", Flags.PromoteQueen, "Q3k3/8/8/8/8/8/8/4K3 b - - 0 1"),
            ("Underpromotion to a knight", "4k3/P7/8/8/8/8/8/4K3 w - - 0 1", "a7", "a8", Flags.PromoteKnight, "N3k3/8/8/8/8/8/8/4K3 b - - 0 1"),
            ("Black promotes to a rook and the fullmove number rises", "4k3/8/8/8/8/8/7p/4K3 b - - 0 1", "h2", "h1", Flags.PromoteRook, "4k3/8/8/8/8/8/8/4K2r w - - 0 2"),
            ("Promotion capture on h8 removes black's short right", "r3k2r/6P1/8/8/8/8/8/4K3 w kq - 0 1", "g7", "h8", Flags.PromoteQueenCapture, "r3k2Q/8/8/8/8/8/8/4K3 b q - 0 1"),
        };

        private static void MakeSection(Report r, Pieces? custom, string entered)
        {
            if (custom != null)
            {
                r.Heading("Your FEN");
                r.Test("Your FEN: every legal move made and unmade", () => RoundTripProblems(entered));
                r.Test("Your FEN: every two-move sequence made and unmade in reverse order", () => TwoDeepProblems(entered));
            }

            r.Heading("Every legal move made and unmade (board, key, rights, clocks, then full restore)");
            foreach (var (note, fen) in RoundTripCases) r.Test(note, () => RoundTripProblems(fen));

            r.Heading("Two moves deep, unmade in reverse order (catches an undo stack that only works one level)");
            foreach (var fen in TwoDeepFens) r.Test(fen, () => TwoDeepProblems(fen));

            r.Heading("Hand-checked moves against a loaded position");
            foreach (var (note, fen, from, to, flag, after) in HandCases)
            {
                r.Test(note, () =>
                {
                    var pos = Load(fen);
                    var reference = Load(fen);
                    var expected = Load(after);
                    Make(pos, Sq(from), Sq(to), flag);
                    var problems = Differences(pos, expected).Select(d => "made position vs loaded: " + d).ToList();
                    problems.AddRange(ProblemList(BoardProblem(pos)));
                    pos.UnmakeMove();
                    problems.AddRange(Differences(pos, reference).Select(d => "after unmake: " + d));
                    return problems;
                });
            }

            r.Heading("Longer sequences");
            r.Test("1.e4 e5 2.Nf3 Nc6 3.Bc4 Nf6: end position equals the loaded FEN, key restored at every unmake", () =>
            {
                var line = new (string From, string To, Flags Flag)[]
                {
                    ("e2", "e4", Flags.DoublePush), ("e7", "e5", Flags.DoublePush), ("g1", "f3", Flags.Quiet),
                    ("b8", "c6", Flags.Quiet), ("f1", "c4", Flags.Quiet), ("g8", "f6", Flags.Quiet),
                };
                var pos = Load(StartFen);
                var problems = new List<string>();
                var keys = new List<ulong>();
                foreach (var (from, to, flag) in line)
                {
                    keys.Add(pos.Key);
                    Make(pos, Sq(from), Sq(to), flag);
                    string? board = BoardProblem(pos);
                    if (board != null) problems.Add($"after {from}{to}: {board}");
                }
                problems.AddRange(Differences(pos, Load("r1bqkb1r/pppp1ppp/2n2n2/4p3/2B1P3/5N2/PPPP1PPP/RNBQK2R w KQkq - 4 4")).Select(d => "end position vs loaded: " + d));
                for (int i = line.Length - 1; i >= 0; i--)
                {
                    pos.UnmakeMove();
                    if (pos.Key != keys[i]) problems.Add($"after unmaking move {i + 1} the key is 0x{pos.Key:X16}, expected 0x{keys[i]:X16}");
                }
                problems.AddRange(Differences(pos, Load(StartFen)).Select(d => "back at the start: " + d));
                return problems;
            });
            r.Test("5,000 make/unmake pairs leave the position unchanged (the 2,048-entry history counter returns to zero each time)", () =>
            {
                var pos = Load(StartFen);
                for (int i = 0; i < 5000; i++)
                {
                    Make(pos, Sq("e2"), Sq("e4"), Flags.DoublePush);
                    pos.UnmakeMove();
                }
                return Differences(pos, Load(StartFen));
            });
        }

        // =====================================================================
        // Shared test logic
        // =====================================================================

        // Makes the move, checks the result against independently worked-out expectations, unmakes it,
        // and checks everything is back to how `reference` looks. Returns the problems found.
        private static List<string> RoundTrip(Pieces pos, Pieces reference, Move m)
        {
            var problems = new List<string>();
            bool moverWhite = pos.WhiteToMove;
            int from = m.From, to = m.To;
            Flags flag = FlagOf(m);
            PieceType moving = TypeAt(pos, from);
            bool isCapture = TypeAt(pos, to) != PieceType.Empty;
            byte rightsBefore = pos.CastlingRights;
            int halfBefore = pos.HalfMoveClock, fullBefore = pos.FullMoves;
            int ownPawnsBefore = Count(Boards(pos, moverWhite)[(int)PieceType.Pawn]);
            int oppPawnsBefore = Count(Boards(pos, !moverWhite)[(int)PieceType.Pawn]);
            int oppPiecesBefore = Count(moverWhite ? pos.Black : pos.White);

            Make(pos, from, to, flag);

            string? board = BoardProblem(pos);
            if (board != null) problems.Add("after make: " + board);
            if (pos.WhiteToMove == moverWhite) problems.Add("after make: side to move did not change");
            if (TypeAt(pos, from) != PieceType.Empty) problems.Add("after make: the from square is not empty");

            PieceType expectedType = m.IsPromotion ? PromotedType(flag) : moving;
            if (TypeAt(pos, to) != expectedType) problems.Add($"after make: {SquareName(to)} holds {TypeAt(pos, to)}, expected {expectedType}");

            ulong own = moverWhite ? pos.White : pos.Black;
            ulong opp = moverWhite ? pos.Black : pos.White;
            if (!Has(own, to)) problems.Add("after make: the mover's colour is not on the to square");
            if (Has(opp, to)) problems.Add("after make: the opponent's colour is still on the to square");

            int expectedOpp = oppPiecesBefore - (isCapture || flag == Flags.EnPassant ? 1 : 0);
            if (Count(opp) != expectedOpp) problems.Add($"after make: the opponent has {Count(opp)} pieces, expected {expectedOpp}");

            ulong expectedEp = flag == Flags.DoublePush ? 1UL << ((from + to) / 2) : 0UL;
            if (pos.EnPassant != expectedEp) problems.Add($"after make: EnPassant is 0x{pos.EnPassant:X}, expected 0x{expectedEp:X}");
            byte expectedRights = RightsAfter(rightsBefore, from, to);
            if (pos.CastlingRights != expectedRights) problems.Add($"after make: CastlingRights is {pos.CastlingRights}, expected {expectedRights}");
            int expectedHalf = moving == PieceType.Pawn || isCapture ? 0 : halfBefore + 1;
            if (pos.HalfMoveClock != expectedHalf) problems.Add($"after make: HalfMoveClock is {pos.HalfMoveClock}, expected {expectedHalf}");
            int expectedFull = fullBefore + (moverWhite ? 0 : 1);
            if (pos.FullMoves != expectedFull) problems.Add($"after make: FullMoves is {pos.FullMoves}, expected {expectedFull}");

            if (flag == Flags.ShortCastle || flag == Flags.LongCastle)
            {
                // The rook jumps to the other side of the king
                int rookFrom = flag == Flags.ShortCastle ? to + 1 : to - 2;
                int rookTo = flag == Flags.ShortCastle ? to - 1 : to + 1;
                if (TypeAt(pos, rookFrom) != PieceType.Empty) problems.Add($"after make: the rook is still on {SquareName(rookFrom)}");
                if (TypeAt(pos, rookTo) != PieceType.Rook) problems.Add($"after make: there is no rook on {SquareName(rookTo)}");
                else if (!Has(own, rookTo)) problems.Add($"after make: the rook on {SquareName(rookTo)} is the wrong colour");
            }
            if (flag == Flags.EnPassant)
            {
                // The captured pawn is behind the target square, not on it
                int capturedSquare = moverWhite ? to - 8 : to + 8;
                if (TypeAt(pos, capturedSquare) != PieceType.Empty) problems.Add($"after make: the captured pawn is still on {SquareName(capturedSquare)}");
                int oppPawnsAfter = Count(Boards(pos, !moverWhite)[(int)PieceType.Pawn]);
                if (oppPawnsAfter != oppPawnsBefore - 1) problems.Add($"after make: the opponent has {oppPawnsAfter} pawns, expected {oppPawnsBefore - 1}");
            }
            if (m.IsPromotion)
            {
                int ownPawnsAfter = Count(Boards(pos, moverWhite)[(int)PieceType.Pawn]);
                if (ownPawnsAfter != ownPawnsBefore - 1) problems.Add($"after make: the mover has {ownPawnsAfter} pawns, expected {ownPawnsBefore - 1}");
            }

            pos.UnmakeMove();
            problems.AddRange(Differences(pos, reference).Select(d => "after unmake: " + d));
            return problems;
        }

        private static List<string> RoundTripProblems(string fen)
        {
            var problems = new List<string>();
            var pos = Load(fen);
            var reference = Load(fen);
            foreach (var m in Generate(pos).Moves)
                foreach (var p in RoundTrip(pos, reference, m)) problems.Add($"{MoveLabel(m)}: {p}");
            return problems;
        }

        private static List<string> TwoDeepProblems(string fen)
        {
            var problems = new List<string>();
            var pos = Load(fen);
            var root = Load(fen);
            foreach (var m1 in Generate(pos).Moves)
            {
                var mid = Load(fen);
                Make(mid, m1);
                Make(pos, m1);
                foreach (var m2 in Generate(pos).Moves)
                    foreach (var p in RoundTrip(pos, mid, m2)) problems.Add($"{MoveLabel(m1)} then {MoveLabel(m2)}: {p}");
                pos.UnmakeMove();
                foreach (var d in Differences(pos, root)) problems.Add($"after {MoveLabel(m1)} and unmaking it: {d}");
            }
            return problems;
        }

        // Rules every generated list must obey, whatever the position
        private static List<string> ListProblems(Pieces pos, List<Move> moves)
        {
            var problems = new List<string>();
            bool white = pos.WhiteToMove;
            ulong own = white ? pos.White : pos.Black;
            ulong enemy = white ? pos.Black : pos.White;
            ulong king = white ? pos.WhiteKing : pos.BlackKing;
            foreach (var m in moves)
            {
                string n = MoveLabel(m);
                Flags f = FlagOf(m);
                PieceType mover = TypeAt(pos, m.From);
                bool castle = f == Flags.ShortCastle || f == Flags.LongCastle;
                if (!Has(own, m.From)) problems.Add($"{n}: does not start on a piece of the side to move");
                if (Has(own, m.To)) problems.Add($"{n}: lands on its own piece");
                if (m.IsCapture != (Has(enemy, m.To) || f == Flags.EnPassant)) problems.Add($"{n}: capture flag does not match the board");
                if (f == Flags.DoublePush && Math.Abs(m.To - m.From) != 16) problems.Add($"{n}: a double push must move two ranks");
                if (castle && (!Has(king, m.From) || m.To % 8 != (f == Flags.ShortCastle ? 6 : 2))) problems.Add($"{n}: castling must start on the king and end on the g or c file");
                if (mover == PieceType.Pawn && (m.To / 8 == 0 || m.To / 8 == 7) && !m.IsPromotion) problems.Add($"{n}: a pawn reaching the last rank must promote");
                if (mover == PieceType.King && !castle && Math.Max(Math.Abs(m.From % 8 - m.To % 8), Math.Abs(m.From / 8 - m.To / 8)) != 1) problems.Add($"{n}: a king move goes one square");
            }
            foreach (var dup in moves.GroupBy(m => (m.From, m.To, m.Flag)).Where(g => g.Count() > 1))
                problems.Add($"{MoveLabel(dup.First())}: generated {dup.Count()} times");
            return problems;
        }

        // Board consistency: bitboards, PieceList and the incremental key must all agree
        private static string? BoardProblem(Pieces p)
        {
            if (p.All != (p.White | p.Black)) return "All != White | Black";
            if ((p.White & p.Black) != 0UL) return "a square is marked both white and black";
            var white = Boards(p, true);
            var black = Boards(p, false);
            ulong whiteUnion = 0UL, blackUnion = 0UL;
            for (int t = 0; t < 6; t++) { whiteUnion |= white[t]; blackUnion |= black[t]; }
            if (whiteUnion != p.White) return "White does not match the white piece bitboards";
            if (blackUnion != p.Black) return "Black does not match the black piece bitboards";
            for (int sq = 0; sq < 64; sq++)
            {
                int found = (int)PieceType.Empty, count = 0;
                for (int t = 0; t < 6; t++)
                {
                    if (Has(white[t], sq)) { found = t; count++; }
                    if (Has(black[t], sq)) { found = t; count++; }
                }
                if (count > 1) return $"{SquareName(sq)} holds more than one piece";
                if ((int)p.PieceList[sq] != found) return $"PieceList[{SquareName(sq)}] is {p.PieceList[sq]} but the bitboards say {found}";
            }
            ulong computed = p.ComputeKey();
            if (p.Key != computed) return $"incremental Key 0x{p.Key:X16} differs from ComputeKey 0x{computed:X16}";
            return null;
        }

        // The piece placement written back from PieceList must equal the first field of the FEN
        private static List<string> PlacementProblems(Pieces pos, string fen)
        {
            string expected = fen.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            var sb = new StringBuilder();
            for (int rank = 7; rank >= 0; rank--)
            {
                int empty = 0;
                for (int file = 0; file < 8; file++)
                {
                    int sq = rank * 8 + file;
                    var t = TypeAt(pos, sq);
                    if (t == PieceType.Empty) { empty++; continue; }
                    if (empty > 0) { sb.Append(empty); empty = 0; }
                    sb.Append(PieceChar(t, IsWhiteAt(pos, sq)));
                }
                if (empty > 0) sb.Append(empty);
                if (rank > 0) sb.Append('/');
            }
            return sb.ToString() == expected ? new List<string>() : new List<string> { $"board reads {sb}, FEN says {expected}" };
        }

        // Every field the loader and make/unmake touch, compared between two positions
        private static List<string> Differences(Pieces a, Pieces b)
        {
            var d = new List<string>();
            foreach (var ((name, x), (_, y)) in Fields(a).Zip(Fields(b)))
                if (x != y) d.Add($"{name}: 0x{x:X} vs 0x{y:X}");
            for (int sq = 0; sq < 64; sq++)
                if (a.PieceList[sq] != b.PieceList[sq]) d.Add($"PieceList[{SquareName(sq)}]: {a.PieceList[sq]} vs {b.PieceList[sq]}");
            return d;
        }

        private static IEnumerable<(string Name, ulong Value)> Fields(Pieces p)
        {
            yield return (nameof(p.WhitePawns), p.WhitePawns);
            yield return (nameof(p.WhiteKnights), p.WhiteKnights);
            yield return (nameof(p.WhiteBishops), p.WhiteBishops);
            yield return (nameof(p.WhiteRooks), p.WhiteRooks);
            yield return (nameof(p.WhiteQueens), p.WhiteQueens);
            yield return (nameof(p.WhiteKing), p.WhiteKing);
            yield return (nameof(p.BlackPawns), p.BlackPawns);
            yield return (nameof(p.BlackKnights), p.BlackKnights);
            yield return (nameof(p.BlackBishops), p.BlackBishops);
            yield return (nameof(p.BlackRooks), p.BlackRooks);
            yield return (nameof(p.BlackQueens), p.BlackQueens);
            yield return (nameof(p.BlackKing), p.BlackKing);
            yield return (nameof(p.White), p.White);
            yield return (nameof(p.Black), p.Black);
            yield return (nameof(p.All), p.All);
            yield return (nameof(p.WhiteToMove), p.WhiteToMove ? 1UL : 0UL);
            yield return (nameof(p.CastlingRights), p.CastlingRights);
            yield return (nameof(p.EnPassant), p.EnPassant);
            yield return (nameof(p.HalfMoveClock), p.HalfMoveClock);
            yield return (nameof(p.FullMoves), p.FullMoves);
            yield return (nameof(p.Key), p.Key);
        }

        // Castling rights after a move, worked out independently of MakeMove's own table
        private static byte RightsAfter(byte rights, int from, int to)
        {
            foreach (int s in new[] { from, to })
            {
                if (s == E1) rights = ClearRights(rights, WhiteShort | WhiteLong);
                else if (s == A1) rights = ClearRights(rights, WhiteLong);
                else if (s == H1) rights = ClearRights(rights, WhiteShort);
                else if (s == E8) rights = ClearRights(rights, BlackShort | BlackLong);
                else if (s == A8) rights = ClearRights(rights, BlackLong);
                else if (s == H8) rights = ClearRights(rights, BlackShort);
            }
            return rights;
        }

        private static byte ClearRights(byte rights, int bits) => (byte)(rights & ~bits);

        // Compares IsSquareAttacked with an independent reference that uses only the slow CreateAllMoves walkers
        private static List<string> SlowAttackMismatches(Pieces pos)
        {
            var problems = new List<string>();
            foreach (bool kingIsWhite in new[] { true, false })
            {
                foreach (bool minusKing in new[] { false, true })
                {
                    ulong occupancy = pos.All;
                    if (minusKing) occupancy &= ~(kingIsWhite ? pos.WhiteKing : pos.BlackKing);
                    ulong reference = SlowAttacks(pos, !kingIsWhite, occupancy);
                    for (int sq = 0; sq < 64; sq++)
                    {
                        bool expected = Has(reference, sq);
                        bool got = Attacked(pos, kingIsWhite, sq, minusKing);
                        if (got != expected)
                            problems.Add($"{(kingIsWhite ? "black" : "white")} attacks {SquareName(sq)} ({(minusKing ? "moving king removed" : "real occupancy")}): returned {got}, reference says {expected}");
                    }
                }
            }
            return problems;
        }

        private static ulong SlowAttacks(Pieces pos, bool attackerIsWhite, ulong occupancy)
        {
            ulong result = 0UL;
            for (int sq = 0; sq < 64; sq++)
            {
                var t = TypeAt(pos, sq);
                if (t == PieceType.Empty || IsWhiteAt(pos, sq) != attackerIsWhite) continue;
                result |= t switch
                {
                    PieceType.Pawn => attackerIsWhite ? CreateAllMoves.WhitePawn(sq) : CreateAllMoves.BlackPawn(sq),
                    PieceType.Knight => CreateAllMoves.Knight(sq),
                    PieceType.Bishop => CreateAllMoves.Bishop(sq, occupancy),
                    PieceType.Rook => CreateAllMoves.Rook(sq, occupancy),
                    PieceType.Queen => CreateAllMoves.Rook(sq, occupancy) | CreateAllMoves.Bishop(sq, occupancy),
                    PieceType.King => CreateAllMoves.King(sq),
                    _ => 0UL,
                };
            }
            return result;
        }

        // =====================================================================
        // Engine access helpers
        // =====================================================================
        private sealed record Generated(List<Move> Moves, ulong CheckMask, ulong Pins, int KingSquare);

        // Moves come from the engine's own generate-all method, the one Perft uses.
        // The check mask, pins and king square are computed again here only to display them.
        private static Generated Generate(Pieces pos)
        {
            bool white = pos.WhiteToMove;
            var list = new MoveList();
            Legal.CreateNewMoveList(white, pos, list);
            int kingSquare = KingSquare(pos, white);
            var moves = new List<Move>(list.LegalMovesCount);
            for (int i = 0; i < list.LegalMovesCount; i++) moves.Add(list.AllMoves[i]);
            return new Generated(moves, Legal.GenerateCheckMask(white, pos), pos.Pinned(white, kingSquare), kingSquare);
        }

        // kingIsWhite = colour of the king that would stand on the square, so the attackers are the other colour.
        // minusKing removes that king from the occupancy, as king-move generation does.
        private static bool Attacked(Pieces pos, bool kingIsWhite, int square, bool minusKing)
        {
            ulong occupancy = pos.All;
            if (minusKing) occupancy &= ~(kingIsWhite ? pos.WhiteKing : pos.BlackKing);
            return Legal.IsSquareAttacked(kingIsWhite, pos, square, occupancy);
        }

        private static ulong AttackGrid(Pieces pos, bool attackerIsWhite, bool minusKing)
        {
            ulong result = 0UL;
            for (int sq = 0; sq < 64; sq++)
                if (Attacked(pos, !attackerIsWhite, sq, minusKing)) result |= 1UL << sq;
            return result;
        }

        private static Pieces Load(string fen)
        {
            var p = new Pieces();
            p.FENLoader(fen);
            return p;
        }

        private static Pieces? TryLoad(string fen, out string? error)
        {
            try { error = null; return Load(fen); }
            catch (Exception ex) { error = $"{ex.GetType().Name}: {ex.Message}"; return null; }
        }

        private static void Make(Pieces p, int from, int to, Flags flag) => p.MakeMove((byte)from, (byte)to, flag);
        private static void Make(Pieces p, Move m) => Make(p, m.From, m.To, FlagOf(m));

        // =====================================================================
        // Small helpers
        // =====================================================================
        private static int Sq(string name) => (name[1] - '1') * 8 + (name[0] - 'a');
        private static string SquareName(int sq) => $"{(char)('a' + sq % 8)}{sq / 8 + 1}";
        private static string MoveName(Move m) => $"{SquareName(m.From)}{SquareName(m.To)}";
        private static string MoveLabel(Move m) => FlagOf(m) == Flags.Quiet ? MoveName(m) : $"{MoveName(m)}/{FlagOf(m)}";
        private static Flags FlagOf(Move m) => (Flags)m.Flag;
        private static PieceType TypeAt(Pieces p, int sq) => (PieceType)p.PieceList[sq];
        private static bool IsWhiteAt(Pieces p, int sq) => Has(p.White, sq);
        private static bool Has(ulong bitboard, int sq) => ((bitboard >> sq) & 1UL) != 0UL;
        private static int Count(ulong bitboard) => BitOperations.PopCount(bitboard);
        private static int KingSquare(Pieces p, bool white) => BitOperations.TrailingZeroCount(white ? p.WhiteKing : p.BlackKing);
        private static List<string> ProblemList(string? problem) => problem == null ? new List<string>() : new List<string> { problem };

        private static char PieceChar(PieceType t, bool white)
        {
            char c = "pnbrqk"[(int)t]; // same order as Globals.PieceType
            return white ? char.ToUpper(c) : c;
        }

        // Bitboards of one colour in Globals.PieceType order: pawn, knight, bishop, rook, queen, king
        private static ulong[] Boards(Pieces p, bool white) => white
            ? new[] { p.WhitePawns, p.WhiteKnights, p.WhiteBishops, p.WhiteRooks, p.WhiteQueens, p.WhiteKing }
            : new[] { p.BlackPawns, p.BlackKnights, p.BlackBishops, p.BlackRooks, p.BlackQueens, p.BlackKing };

        private static PieceType PromotedType(Flags f) => f switch
        {
            Flags.PromoteQueen or Flags.PromoteQueenCapture => PieceType.Queen,
            Flags.PromoteRook or Flags.PromoteRookCapture => PieceType.Rook,
            Flags.PromoteBishop or Flags.PromoteBishopCapture => PieceType.Bishop,
            Flags.PromoteKnight or Flags.PromoteKnightCapture => PieceType.Knight,
            _ => throw new ArgumentException($"{f} is not a promotion flag"),
        };

        // Draws a bitboard as an 8x8 board with rank 8 at the top. X = bit is on.
        private static void Grid(Report r, string title, ulong bitboard)
        {
            r.Line($"{title}   (0x{bitboard:X16})");
            for (int rank = 7; rank >= 0; rank--)
            {
                var row = new StringBuilder().Append(rank + 1).Append("  ");
                for (int file = 0; file < 8; file++) row.Append(Has(bitboard, rank * 8 + file) ? "X " : ". ");
                r.Line(row.ToString());
            }
            r.Line("   a b c d e f g h");
            r.Line();
        }

        // =====================================================================
        // Report and page
        // =====================================================================
        private sealed class Report
        {
            private readonly StringBuilder text = new();
            public int Total, Passed;

            public void Line(string s = "") => text.AppendLine(s);
            public void Heading(string s) { Line(); Line("== " + s + " =="); }

            // Runs one check. The body returns a list of problems; an empty list means it passed.
            public void Test(string name, Func<List<string>> body)
            {
                List<string> problems;
                try { problems = body(); }
                catch (Exception ex) { problems = new List<string> { $"THREW {ex.GetType().Name}: {ex.Message}" }; }
                Total++;
                if (problems.Count == 0) Passed++;
                Line($"{(problems.Count == 0 ? "PASS" : "FAIL")}  {name}");
                foreach (var p in problems.Take(8)) Line("      " + p);
                if (problems.Count > 8) Line($"      ... and {problems.Count - 8} more. Fix the first one and rerun, the rest are often knock-on failures.");
            }

            public override string ToString() => text.ToString();
        }

        private static ContentResult Page(string entered, string section, string? fenError, Report report)
        {
            var sb = new StringBuilder();
            sb.Append("<!doctype html><html><head><meta charset=\"utf-8\"><title>FishStock debug</title><style>")
              .Append("body{font-family:system-ui,sans-serif;margin:1.5rem;max-width:1100px}")
              .Append("input[type=text]{width:100%;max-width:900px;padding:.4rem;font-family:monospace}")
              .Append(".nav{margin:.6rem 0}button{padding:.4rem .8rem;margin-right:.3rem;cursor:pointer}")
              .Append("button.active{font-weight:bold;outline:2px solid #36c}")
              .Append(".error{color:#b00020;font-weight:bold}.pass{color:#0a7a0a}.fail{color:#b00020;font-weight:bold}")
              .Append("pre{background:#f6f6f6;padding:1rem;overflow-x:auto}")
              .Append("</style></head><body><h1>FishStock debug</h1>");
            sb.Append("<form method=\"get\" action=\"/api/debug\">")
              .Append($"<input type=\"text\" name=\"fen\" value=\"{WebUtility.HtmlEncode(entered)}\" placeholder=\"FEN (empty = standard starting position)\">")
              .Append("<div class=\"nav\">");
            foreach (var (id, label) in Sections)
            {
                string cls = id == section ? " class=\"active\"" : "";
                sb.Append($"<button type=\"submit\" name=\"section\" value=\"{id}\"{cls}>{label}</button>");
            }
            sb.Append("</div></form>");
            if (fenError != null) sb.Append($"<p class=\"error\">Invalid FEN: {WebUtility.HtmlEncode(fenError)}</p>");
            if (report.Total > 0) sb.Append($"<p><b>{report.Passed} of {report.Total} checks passed</b></p>");
            sb.Append("<pre>");
            foreach (var raw in report.ToString().Split('\n'))
            {
                string line = WebUtility.HtmlEncode(raw.TrimEnd('\r'));
                if (line.StartsWith("PASS")) sb.Append("<span class=\"pass\">").Append(line).Append("</span>\n");
                else if (line.StartsWith("FAIL") || line.StartsWith("THREW") || line.StartsWith("      THREW")) sb.Append("<span class=\"fail\">").Append(line).Append("</span>\n");
                else sb.Append(line).Append('\n');
            }
            sb.Append("</pre></body></html>");
            return new ContentResult { Content = sb.ToString(), ContentType = "text/html; charset=utf-8" };
        }
    }
}