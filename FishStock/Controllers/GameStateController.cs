using Microsoft.AspNetCore.Mvc;
using System.Collections.Specialized;
using FishStock.Models;

namespace FishStock.wwwroot.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class GameStateController : ControllerBase
    {
        private readonly MoveGen _moveGen;

        public record PieceDTO(
            string Type,
            string Colour,
            int OriginalRow,
            int OriginalCol,
            int CurrentRow,
            int CurrentCol,
            bool IsFirstMove,
            bool EnPassantVulnerable,
            bool ShortCastled,
            bool LongCastled
        );

        public GameStateController(MoveGen moveGen)
        {
            _moveGen = moveGen;
        }

        [HttpPost]
        public IActionResult Post([FromBody] List<PieceDTO> pieces)
        {
            if (pieces == null) return BadRequest("No payload");

            var dict = new OrderedDictionary();
            foreach (var p in pieces)
            {
                var key = $"{(char)(p.CurrentCol + 97)}{p.CurrentRow + 1}";
                dict[key] = p;
            }

            // Hand the board to MoveGen
            var engineResult = _moveGen.GetBoardState(dict);

            return Ok(new { success = true, count = dict.Count, engine = engineResult });
        }
    }
}
