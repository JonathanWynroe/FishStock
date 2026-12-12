namespace FishStock.Engine.Move_Generation
{
    public static class InitialiseMoves
    {
        private static MagicEntry[] _rook;
        private static MagicEntry[] _bishop;
        private static UInt64[] _knight;
        private static UInt64[] _king;
        private static UInt64[] _whitePawn;
        private static UInt64[] _blackPawn;
        private static UInt64[,] _between;

        private static bool _initialised;

        public static void Initialise()
        {
            if (_initialised) return;

            _rook = BuildLookupTables.Rook();
            _bishop = BuildLookupTables.Bishop();
            _knight = BuildLookupTables.Knight();
            _king = BuildLookupTables.King();
            _whitePawn = BuildLookupTables.WhitePawn();
            _blackPawn = BuildLookupTables.BlackPawn();
            _between = new UInt64[64, 64];
            for (int a = 0; a < 64; a++)
            {
                for (int b = 0; b < 64; b++)
                {
                    _between[a, b] = BetweenSquares(a, b);
                }
            }
            _initialised = true;
        }

        public static UInt64 Rook(int square, UInt64 occupied)
        {
            MagicEntry entry = _rook[square];
            return entry.Attacks[MagicMethods.PerfectHash(entry, occupied)];
        }

        public static UInt64 Bishop(int square, UInt64 occupied)
        {
            MagicEntry entry = _bishop[square];
            return entry.Attacks[MagicMethods.PerfectHash(entry, occupied)];
        }

        public static UInt64 Queen(int square, UInt64 occupied)
            => Rook(square, occupied) | Bishop(square, occupied);

        public static UInt64 Knight(int square) => _knight[square];

        public static UInt64 King(int square) => _king[square];

        public static UInt64 WhitePawn(int square) => _whitePawn[square];

        public static UInt64 BlackPawn(int square) => _blackPawn[square];

        public static UInt64 Between(int a, int b) => _between[a, b];

        public static UInt64 BetweenSquares(int attacker, int blocker)
        {
            if (attacker == blocker) return 0UL;
            UInt64 attackerBit = 1UL << attacker;
            UInt64 blockerBit = 1UL << blocker;

            //Check for equal rank or file
            if ((Rook(attacker, 0UL) & blockerBit) != 0UL)
                return Rook(attacker, blockerBit) & Rook(blocker, attackerBit);

            //Check for equal rank and file
            if ((Bishop(attacker, 0UL) & blockerBit) != 0UL)
                return Bishop(attacker, blockerBit) & Bishop(blocker, attackerBit);

            return 0UL;
        }
    }
}
