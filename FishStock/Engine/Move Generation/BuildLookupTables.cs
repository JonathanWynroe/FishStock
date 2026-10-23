using FishStock.Engine.Bitboards;

namespace FishStock.Engine.Move_Generation
{
    public class BuildLookupTables
    {
        public static MagicEntry[] Rook()
        {
            MagicEntry[] entries = new MagicEntry[64];
            for (int square = 0; square < 64; square++)
            {
                MagicEntry entry = new();
                entry.Mask = MagicMethods.RookMask(square);
                UInt64[] allBlockerBitboards = MagicMethods.CreateAllBlockerBitboards(entry.Mask);
                entry.Attacks = new UInt64[1 << MagicMethods.RBits[square]];
                entry.Magic = MagicNumbers.RookMagic[square];
                entry.Shift = 64 - MagicMethods.RBits[square];
                for (int i = 0; i < allBlockerBitboards.Length; i++)
                {
                    entry.Attacks[MagicMethods.PerfectHash(entry, allBlockerBitboards[i])] = CreateAllMoves.Rook(square, allBlockerBitboards[i]);
                }
                entries[square] = entry;
            }
            return entries;
        }
        public static MagicEntry[] Bishop()
        {
            MagicEntry[] entries = new MagicEntry[64];
            for (int square = 0; square < 64; square++)
            {
                MagicEntry entry = new();
                entry.Mask = MagicMethods.BishopMask(square);
                UInt64[] allBlockerBitboards = MagicMethods.CreateAllBlockerBitboards(entry.Mask);
                entry.Attacks = new UInt64[1 << MagicMethods.BBits[square]];
                entry.Magic = MagicNumbers.BishopMagic[square];
                entry.Shift = 64 - MagicMethods.BBits[square];
                for (int i = 0; i < allBlockerBitboards.Length; i++)
                {
                    entry.Attacks[MagicMethods.PerfectHash(entry, allBlockerBitboards[i])] = CreateAllMoves.Bishop(square, allBlockerBitboards[i]);
                }
                entries[square] = entry;
            }
            return entries;
        }

        public static UInt64[] Knight()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreateAllMoves.Knight(square, 0UL);
            }
            return entries;
        }
        public static UInt64[] King()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreateAllMoves.King(square, 0UL);
            }
            return entries;
        }
        public static UInt64[] WhitePawn()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreateAllMoves.WhitePawn(square);
            }
            return entries;
        }
        public static UInt64[] BlackPawn()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreateAllMoves.BlackPawn(square);
            }
            return entries;
        }
    }
}
