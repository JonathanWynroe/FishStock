using FishStock.Engine.Bitboards;
using FishStock.Engine.Move_Generation;
using System.Collections;
using System.Collections.Specialized;

namespace FishStock.Models
{
    public class MoveGen
    {
        public object GetBoardState(OrderedDictionary board)
        {
            return new { ok = true, pieceCount = board?.Count ?? 0 };
        }
    }
}
