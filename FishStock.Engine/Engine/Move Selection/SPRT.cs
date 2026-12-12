using System;
using System.Collections.Generic;
using System.Text;

namespace FishStock.Engine.Engine.Move_Selection
{
    internal class SPRT
    {
        public int Elo_0 { get; set; }
        public int Elo_1 { get; set; }
        private double Alpha { get; set; }
        private double Beta { get; set; }
    }
}
