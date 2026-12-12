using Microsoft.AspNetCore.Mvc;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;
using System.Numerics;
using FishStock.Pages.Shared;

namespace FishStock.wwwroot.Controllers
{
    
    [Route("api/[controller]")]
    [ApiController]
    public class GameStateController : ControllerBase
    {
        public record PieceDTO(
            Globals.PieceType Type,
            bool isWhite,
            int CurrentRow,
            int CurrentCol,
            bool IsFirstMove,
            bool EnPassantVulnerable
        );
        public record GameStateDTO(
            string SideToMove,
            List<PieceDTO> Pieces
            );

        [HttpPost]
        public IActionResult Post([FromBody] GameStateDTO state)
        {
            if (state.Pieces == null || state.SideToMove == null) return BadRequest("No payload");

            var position = new Pieces();
            var legalMoves = new LegalMoves();
            var legalKingMoves = new LegalMoves();
            UInt64 legalWhiteMoves = 0UL;
            UInt64[] pinnedWhitePiecesMoves = new UInt64[64];
            bool whiteInCheck = false;
            bool whiteInDoubleCheck = false;
            bool whiteInCheckmate = false;
            bool whiteInStalemate = false;
            UInt64 legalBlackMoves = 0UL;
            UInt64[] pinnedBlackPiecesMoves = new UInt64[64];
            bool BlackInCheck = false;
            bool BlackInDoubleCheck = false;
            bool BlackInCheckmate = false;
            bool BlackInStalemate = false;
            foreach (var p in state.Pieces)
            {
                position.PutPiece(p.isWhite, p.Type, (ulong)(p.CurrentRow * 8 + p.CurrentCol));
            }
            /*
            foreach (var p in state.Pieces)
            {
                if (p.isWhite)
                {
                    if (p.EnPassantVulnerable) position.CreateEnPassant(1UL << (p.CurrentRow * 8 + p.CurrentCol), true);
                    legalKingMoves.CreateWhite(p.CurrentRow, p.CurrentCol, p.Type, position.All & ~position.BlackKing);
                    legalMoves.CreateWhite(p.CurrentRow, p.CurrentCol, p.Type, position.All);
                }
                else
                {
                    if (p.EnPassantVulnerable) position.CreateEnPassant(1UL << (p.CurrentRow * 8 + p.CurrentCol), false);
                    legalKingMoves.CreateBlack(p.CurrentRow, p.CurrentCol, p.Type, position.All & ~position.WhiteKing);
                    legalMoves.CreateBlack(p.CurrentRow, p.CurrentCol, p.Type, position.All);
                }
            }
            if (position.WhiteToMove)
            {
                legalWhiteMoves = legalMoves.GenerateCheckMask(true, position);
                //Moves for double check
                if (legalWhiteMoves == 0UL)
                {
                    //legalWhiteMoves = legalKingMoves.King(true, position.White);
                    whiteInDoubleCheck = true;
                    whiteInCheck = false;
                }
                //Moves for no check
                else if (legalWhiteMoves == 0xFFFFFFFFFFFFFFFF)
                {
                    legalWhiteMoves = legalMoves.White;
                    pinnedWhitePiecesMoves = legalMoves.Pinned(true, position);
                    whiteInCheck = false;
                    whiteInDoubleCheck = false;
                }
                //Moves for single check
                else
                {
                    //legalWhiteMoves = legalKingMoves.King(true, position.White) | legalMoves.GenerateCheckMask(true, position);
                    pinnedWhitePiecesMoves = legalMoves.Pinned(true, position);
                    whiteInCheck = true;
                    whiteInDoubleCheck = false;
                }
            }
            else
            {
                legalBlackMoves = legalMoves.GenerateCheckMask(false, position);
                //Moves for double check
                if (legalBlackMoves == 0UL)
                {
                    //legalBlackMoves = legalKingMoves.King(false, position.Black);
                    BlackInDoubleCheck = true;
                    BlackInCheck = false;
                }
                //Moves for no check
                else if (legalBlackMoves == 0xFFFFFFFFFFFFFFFF)
                {
                    legalBlackMoves = legalMoves.Black;
                    pinnedBlackPiecesMoves = legalMoves.Pinned(false, position);
                    BlackInCheck = false;
                    BlackInDoubleCheck = false;
                }
                //Moves for single check
                else
                {
                    //legalBlackMoves |= legalKingMoves.King(false, position.Black);
                    pinnedBlackPiecesMoves = legalMoves.Pinned(false, position);
                    BlackInCheck = true;
                    BlackInDoubleCheck = false;
                }
            }*/

            /* Temporary comment out while the rest of the logic is being sorted
            if (legalWhiteMoves == 0UL && (whiteInCheck | whiteInDoubleCheck)) whiteInCheckmate = true;
            if (legalWhiteMoves == 0UL && !(whiteInCheck | whiteInDoubleCheck) && position.SideToMove == Constants.Colours.white)
            {
                whiteInStalemate = true;
            }
            if (legalBlackMoves == 0UL && (BlackInCheck | BlackInDoubleCheck)) BlackInCheckmate = true;
            if (legalBlackMoves == 0UL && !(BlackInCheck | BlackInDoubleCheck) && position.SideToMove == Constants.Colours.black)
            {
                BlackInCheckmate = true;
            }
            */
            position.WhiteToMove = !position.WhiteToMove;

            if (!whiteInCheckmate && !BlackInCheckmate && !BlackInStalemate && !whiteInStalemate)
            {
                return Ok(new { success = true, legalWhiteMoves, legalBlackMoves });
            }
            else
            {
                return BadRequest();
            }
            
        }
    }
}

