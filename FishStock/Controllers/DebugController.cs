using Microsoft.AspNetCore.Mvc;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Move_Generation;
using System.Text;
using FishStock.Engine.Board;

namespace FishStock.wwwroot.Controllers
{
    // TEMPORARY test page. Delete this file before publishing the site.
    // Usage: run the project, then visit
    //   /api/debug?fen=4r1k1/8/8/8/8/8/4R3/4K3 w
    // The fen is the standard chess position text: ranks 8 down to 1 separated by "/",
    // digits are empty squares, capital letters are white, lowercase are black,
    // then "w" or "b" for the side to move. With no fen it shows the starting position.
    [Route("api/[controller]")]
    [ApiController]
    public class DebugController : ControllerBase
    {
        [HttpGet]
        public IActionResult Get([FromQuery] string fen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w", [FromQuery] string ep = "")
        {
            InitialiseMoves.Initialise(); // safe to call again, it only runs once

            // ---------- Read the position ----------
            var parts = fen.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool whiteToMove = parts.Length < 2 || parts[1] != "b";
            var ranks = parts[0].Split('/');
            if (ranks.Length != 8) return BadRequest("The position needs 8 ranks separated by '/'");

            var pieces = new List<(bool whiteToMove, Globals.PieceType type, int row, int col)>();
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
                    if (type == (Globals.PieceType)7 || col > 7) return BadRequest($"Problem with '{ch}' in rank {8 - i}");
                    pieces.Add((char.IsUpper(ch), type, row, col));
                    col++;
                }
            }
            if (pieces.Count(p => p.whiteToMove && p.type == Globals.PieceType.King) != 1 ||
                pieces.Count(p => !p.whiteToMove && p.type == Globals.PieceType.King) != 1)
                return BadRequest("Each side needs exactly one king");

            // ---------- Build the same objects the real controller builds ----------
            var position = new Pieces();
            var real = new LegalMoves();          // true attacks
            var kingDanger = new LegalMoves();   // enemy king removed from blockers
            foreach (var p in pieces) position.PutPiece(p.whiteToMove, p.type, (ulong)(p.row * 8 + p.col));
            foreach (var p in pieces)
            {
                if (p.whiteToMove)
                {
                    real.CreateWhite(p.row, p.col, p.type, position.All);
                    kingDanger.CreateWhite(p.row, p.col, p.type, position.All & ~position.BlackKing);
                }
                else
                {
                    real.CreateBlack(p.row, p.col, p.type, position.All);
                    kingDanger.CreateBlack(p.row, p.col, p.type, position.All & ~position.WhiteKing);
                }
            }
            if (ep.Length == 2)
            {
                int epSq = (ep[1] - '1') * 8 + (ep[0] - 'a');
                if (whiteToMove) position.CreateEnPassent(1UL << (epSq - 8), false);
                else position.CreateEnPassent(1UL << (epSq + 8), true);
            }
            UInt64 sameColour = whiteToMove ? position.White : position.Black;

            // ---------- Print results ----------
            var sb = new StringBuilder();
            sb.AppendLine($"Side to move: {(whiteToMove ? "white" : "black")}");
            sb.AppendLine();

            // The position itself
            var letters = new char[8, 8];
            for (int r = 0; r < 8; r++) for (int c = 0; c < 8; c++) letters[r, c] = '.';
            foreach (var p in pieces)
            {
                char ch = p.type == Globals.PieceType.Knight ? 'n' : char.ToLower(p.type.ToString()[0]);
                letters[p.row, p.col] = p.whiteToMove ? char.ToUpper(ch) : ch;
            }
            sb.AppendLine("Position");
            for (int r = 7; r >= 0; r--)
            {
                sb.Append(r + 1).Append("  ");
                for (int c = 0; c < 8; c++) sb.Append(letters[r, c]).Append(' ');
                sb.AppendLine();
            }
            sb.AppendLine("   a b c d e f g h");
            sb.AppendLine();

            bool whiteInCheck = (real.Black & position.WhiteKing) != 0UL;
            bool blackInCheck = (real.White & position.BlackKing) != 0UL;
            sb.AppendLine($"White in check: {whiteInCheck}    Black in check: {blackInCheck}");
            sb.AppendLine();

            // Your methods
            Run(sb, "Check(): squares non-king pieces may land on (0 for  'double check', all X for no check)",
                () => real.Piece(whiteToMove, position));
            Run(sb, "kingMoves(): squares the king may go to",
                () => kingDanger.King(whiteToMove, sameColour));

            try
            {
                var lines = real.Pinned(whiteToMove, position);
                bool any = false;
                for (int i = 0; i < 64; i++)
                {
                    if (lines[i] == 0UL) continue;
                    any = true;
                    Grid(sb, $"Pinned(): the piece on {SquareName(i)} may only move along", lines[i]);
                }
                if (!any) sb.AppendLine("Pinned(): no pinned pieces\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"Pinned(): THREW {ex.GetType().Name}: {ex.Message}\n");
            }
            UInt64 checkMask = real.Piece(whiteToMove, position);
            UInt64[] pins = real.Pinned(whiteToMove, position);
            PerPiece(sb, "Knight", () => real.Knight(whiteToMove, position, checkMask, pins));
            PerPiece(sb, "Rook", () => real.Rook(whiteToMove, position, checkMask, pins));
            PerPiece(sb, "Bishop", () => real.Bishop(whiteToMove, position, checkMask, pins));
            PerPiece(sb, "Queen", () => real.Queen(whiteToMove, position, checkMask, pins));
            PerPiece(sb, "Pawn", () => real.Pawn(whiteToMove, position, checkMask, pins));
            // The raw attack sets
            Grid(sb, "Real attacks - white", real.White);
            Grid(sb, "Real attacks - black", real.Black);
            Grid(sb, "King-danger attacks - white (black king removed from blockers)", kingDanger.White);
            Grid(sb, "King-danger attacks - black (white king removed from blockers)", kingDanger.Black);
            Grid(sb, "EnPassant attack", position.EnPassant);

            return Content(sb.ToString(), "text/plain");
        }

        // Runs one method, and shows the error instead of crashing the page if it throws.
        private static void Run(StringBuilder sb, string title, Func<UInt64> method)
        {
            try { Grid(sb, title, method()); }
            catch (Exception ex) { sb.AppendLine($"{title}\n  THREW {ex.GetType().Name}: {ex.Message}\n"); }
        }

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
        private static void PerPiece(StringBuilder sb, string name, Func<UInt64[]> method)
        {
            try
            {
                UInt64[] moves = method();
                bool any = false;
                for (int i = 0; i < 64; i++)
                {
                    if (moves[i] == 0UL) continue;
                    any = true;
                    Grid(sb, $"{name} on {SquareName(i)} can move to", moves[i]);
                }
                if (!any) sb.AppendLine($"{name}: no moves\n");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"{name}: THREW {ex.GetType().Name}: {ex.Message}\n");
            }
        }

        private static string SquareName(int square) => $"{(char)('a' + square % 8)}{square / 8 + 1}";
    }
}