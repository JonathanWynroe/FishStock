using Microsoft.AspNetCore.Mvc;
using FishStock.Engine.Bitboards;

namespace FishStock.wwwroot.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class GameStateController : ControllerBase
    {
        public record PieceDTO(
            string Type,
            string Colour,
            int CurrentRow,
            int CurrentCol,
            bool IsFirstMove,
            bool EnPassantVulnerable
        );
        public record GameStateDTO(
            string SideToMove,
            List<PieceDTO> pieces
            );

        [HttpPost]
        public IActionResult Post([FromBody] GameStateDTO state)
        {
            if (state.pieces == null || state.SideToMove == null) return BadRequest("No payload");

            var position = new Pieces();
            var attackedSquares = new Attackers();
            bool inCheck = false;
            foreach (var p in state.pieces)
            {
                position.AddPiece(p.Colour, p.Type, p.CurrentRow, p.CurrentCol);
            }
            foreach (var p in state.pieces)
            {
                if (p.Colour == "white")
                {
                    attackedSquares.CreateWhite(p.CurrentRow, p.CurrentCol, p.Type, position.AllPieces);
                }
                else
                {
                    attackedSquares.CreateBlack(p.CurrentRow, p.CurrentCol, p.Type, position.AllPieces);
                }
            }
            position.ChangeSideToMove(state.SideToMove);
            inCheck = state.SideToMove == "white" ? 
                (attackedSquares.BlackAttackers & position.WhiteKing) != 0UL : 
                (attackedSquares.WhiteAttackers & position.BlackKing) != 0UL;

            return Ok(new { success = true , inCheck});
        }
    }
}
