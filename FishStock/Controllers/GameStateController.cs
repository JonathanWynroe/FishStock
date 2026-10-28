using Microsoft.AspNetCore.Mvc;
using FishStock.Engine.Bitboards;
using FishStock.Engine.Board;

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
            List<PieceDTO> Pieces
            );

        [HttpPost]
        public IActionResult Post([FromBody] GameStateDTO state)
        {
            if (state.Pieces == null || state.SideToMove == null) return BadRequest("No payload");

            var position = new Pieces();
            var attackedSquares = new Attackers();
            bool inCheck;
            bool doubleCheck;
            bool areKingsTouching;
            foreach (var p in state.Pieces)
            {
                position.AddPiece(p.Colour, p.Type, p.CurrentRow, p.CurrentCol);
            }
            foreach (var p in state.Pieces)
            {
                if (p.Colour == "white")
                {
                    attackedSquares.CreateWhite(p.CurrentRow, p.CurrentCol, p.Type, position.AllPieces);
                    attackedSquares.DoubleCheck(p.CurrentRow, p.CurrentCol, p.Type, position.AllPieces, position.BlackKing, "white");
                }
                else
                {
                    attackedSquares.CreateBlack(p.CurrentRow, p.CurrentCol, p.Type, position.AllPieces);
                    attackedSquares.DoubleCheck(p.CurrentRow, p.CurrentCol, p.Type, position.AllPieces, position.WhiteKing, "black");
                }
            }
            position.ChangeSideToMove(state.SideToMove);

            inCheck = state.SideToMove == "white" ? 
                (attackedSquares.Black & position.WhiteKing) != 0UL : 
                (attackedSquares.White & position.BlackKing) != 0UL;

            doubleCheck = inCheck && (state.SideToMove == "white" ?
                (position.WhiteKing & attackedSquares.Overlapping) == 0UL :
                (position.BlackKing & attackedSquares.Overlapping) == 0UL);

            areKingsTouching = (attackedSquares.BlackKing & position.WhiteKing) != 0UL;

            return Ok(new { success = true , inCheck, doubleCheck, areKingsTouching});
        }
    }
}
