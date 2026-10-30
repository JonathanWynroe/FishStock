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
            var kingDanger = new Attackers();
            bool whiteInCheck;
            bool blackInCheck;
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
                    kingDanger.CreateWhite(p.CurrentRow, p.CurrentCol, p.Type, position.All & ~position.BlackKing);
                    attackedSquares.CreateWhite(p.CurrentRow, p.CurrentCol, p.Type, position.All);
                    attackedSquares.DoubleCheck(p.CurrentRow, p.CurrentCol, p.Type, position.All, position.BlackKing, "white");
                }
                else
                {
                    kingDanger.CreateBlack(p.CurrentRow, p.CurrentCol, p.Type, position.All & ~position.WhiteKing);
                    attackedSquares.CreateBlack(p.CurrentRow, p.CurrentCol, p.Type, position.All);
                    attackedSquares.DoubleCheck(p.CurrentRow, p.CurrentCol, p.Type, position.All, position.WhiteKing, "black");
                }
            }
            position.ChangeSideToMove(state.SideToMove);

            whiteInCheck = (attackedSquares.Black & position.WhiteKing) != 0UL;
            blackInCheck = (attackedSquares.White & position.BlackKing) != 0UL;
            //This logic works as max checking pieces are two so an empty XOR board of
            //all possible attackers and an inCheck king will always be in double check
            doubleCheck = state.SideToMove == "white" ?
                ((position.WhiteKing & attackedSquares.Overlapping) == 0UL) && whiteInCheck:
                ((position.BlackKing & attackedSquares.Overlapping) == 0UL) && blackInCheck;

            areKingsTouching = (attackedSquares.BlackKing & position.WhiteKing) != 0UL;

            return Ok(new { success = true , whiteInCheck, blackInCheck, doubleCheck, areKingsTouching});
        }
    }
}
