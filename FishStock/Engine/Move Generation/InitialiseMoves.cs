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
    }
}
