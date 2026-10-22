using FishStock.Engine.Bitboards;
using FishStock.Engine.Move_Generation;
using System.Collections;
using System.Collections.Specialized;

namespace FishStock.Models
{
    public class MoveGen
    {
        public readonly int[] RBits = {
            12, 11, 11, 11, 11, 11, 11, 12,
            11, 10, 10, 10, 10, 10, 10, 11,
            11, 10, 10, 10, 10, 10, 10, 11,
            11, 10, 10, 10, 10, 10, 10, 11,
            11, 10, 10, 10, 10, 10, 10, 11,
            11, 10, 10, 10, 10, 10, 10, 11,
            11, 10, 10, 10, 10, 10, 10, 11,
            12, 11, 11, 11, 11, 11, 11, 12
        };

        public readonly int[] BBits = {
            6, 5, 5, 5, 5, 5, 5, 6,
            5, 5, 5, 5, 5, 5, 5, 5,
            5, 5, 7, 7, 7, 7, 5, 5,
            5, 5, 7, 9, 9, 7, 5, 5,
            5, 5, 7, 9, 9, 7, 5, 5,
            5, 5, 7, 7, 7, 7, 5, 5,
            5, 5, 5, 5, 5, 5, 5, 5,
            6, 5, 5, 5, 5, 5, 5, 6
        };
        private MagicEntry[] _rookEntries;
        private MagicEntry[] _bishopEntries;
        private UInt64[] _knightEntries;
        private UInt64[] _kingEntries;
        private UInt64[] _whitePawnEntries;
        private UInt64[] _blackPawnEntries;
        private MagicEntry[] _queenEntries;
        private const UInt64 aFile = 0x0101010101010101;
        private const UInt64 bFile = 0x0202020202020202;
        private const UInt64 gFile = 0x4040404040404040;
        private const UInt64 hFile = 0x8080808080808080;
        public object GetBoardState(OrderedDictionary board)
        {
            return new { ok = true, pieceCount = board?.Count ?? 0 };
        }
        public void IntialiseMoves()
        {
            _rookEntries = BuildRookEntries();
            _bishopEntries = BuildBishopEntries();
            _knightEntries = BuildKnightEntries();
            _kingEntries = BuildKingEntries();
            _whitePawnEntries = BuildWhitePawnEntries();
            _blackPawnEntries = BuildBlackPawnEntries();
        }
        int PerfectHash(MagicEntry piece, UInt64 occupiedSquaresBitboard)
        {
            UInt64 blockers = occupiedSquaresBitboard & piece.Mask;
            int localIndex = (int)((blockers * piece.Magic) >> piece.Shift);
            return localIndex;
        }
        public UInt64 GetRookMoves(int square, UInt64 occupied)
        {
            MagicEntry entry = _rookEntries[square];
            int index = PerfectHash(entry, occupied);
            return entry.Attacks[index];
        }
        public UInt64 GetBishopMoves(int square, UInt64 occupied)
        {
            MagicEntry entry = _bishopEntries[square];
            int index = PerfectHash(entry, occupied);
            return entry.Attacks[index];
        }
        MagicEntry[] BuildRookEntries()
        {
            MagicEntry[] entries = new MagicEntry[64];
            for (int square = 0; square < 64; square++)
            {
                MagicEntry entry = new();
                entry.Mask = RookMask(square);
                UInt64[] allBlockerBitboards = CreateAllBlockerBitboards(entry.Mask);
                entry.Attacks = new UInt64[1 << RBits[square]];
                entry.Magic = MagicNumbers.RookMagic[square];
                entry.Shift = 64 - RBits[square];
                for (int i = 0; i < allBlockerBitboards.Length; i++)
                {
                    entry.Attacks[PerfectHash(entry, allBlockerBitboards[i])] = CreateRookLegalMoves(square, allBlockerBitboards[i]);
                }  
                entries[square] = entry;
            }
            return entries;
        }
        MagicEntry[] BuildBishopEntries()
        {
            MagicEntry[] entries = new MagicEntry[64];
            for (int square = 0; square < 64; square++)
            {
                MagicEntry entry = new();
                entry.Mask = BishopMask(square);
                UInt64[] allBlockerBitboards = CreateAllBlockerBitboards(entry.Mask);
                entry.Attacks = new UInt64[1 << BBits[square]];
                entry.Magic = MagicNumbers.BishopMagic[square];
                entry.Shift = 64 - BBits[square];
                for (int i = 0; i < allBlockerBitboards.Length; i++)
                {
                    entry.Attacks[PerfectHash(entry, allBlockerBitboards[i])] = CreateBishopLegalMoves(square, allBlockerBitboards[i]);
                }
                entries[square] = entry;
            }
            return entries;
        }
        
        UInt64 BuildQueenEntries(int square, UInt64 occupied)
        {
            return GetRookMoves(square, occupied) | GetBishopMoves(square, occupied);
        }
        
        UInt64[] BuildKnightEntries()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreateKnightLegalMoves(square);
            }
            return entries;
        }
        UInt64[] BuildKingEntries()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreateKingLegalMoves(square);
            }
            return entries;
        }
        UInt64[] BuildWhitePawnEntries()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreatePawnLegalMoves_White(square);
            }
            return entries;
        }
        UInt64[] BuildBlackPawnEntries()
        {
            UInt64[] entries = new UInt64[64];
            for (int square = 0; square < 64; square++)
            {
                entries[square] = CreatePawnLegalMoves_Black(square);
            }
            return entries;
        }

        UInt64 RookMask(int square)
        {
            UInt64 result = 0UL;
            int rank = square / 8, file = square % 8, r, f;
            for (r = rank + 1; r <= 6; r++) result |= (1UL << (file + r * 8)); // scan upward, same file
            for (r = rank - 1; r >= 1; r--) result |= (1UL << (file + r * 8)); // scan downward, same file
            for (f = file + 1; f <= 6; f++) result |= (1UL << (f + rank * 8)); // scan right, same rank
            for (f = file - 1; f >= 1; f--) result |= (1UL << (f + rank * 8)); // scan left, same rank
            return result;
        }
        UInt64[] CreateAllBlockerBitboards(UInt64 movementMask)
        {
            List<int> moveSquareIndicies = new();
            for (int i = 0; i < 64; i++)
            {
                if(((movementMask >> i) & 1) == 1)
                {
                    moveSquareIndicies.Add(i);
                }
            }
            int numberOfPatterns = 1 << moveSquareIndicies.Count;
            UInt64[] blockerBitboards = new UInt64[numberOfPatterns];
            for (int patternIndex = 0; patternIndex < numberOfPatterns; patternIndex++)
            {
                for (int bitIndex = 0; bitIndex < moveSquareIndicies.Count; bitIndex++)
                {
                    int bit = (patternIndex >> bitIndex) & 1;
                    blockerBitboards[patternIndex] |= (UInt64)bit << moveSquareIndicies[bitIndex];
                }
            }
            return blockerBitboards;
        }

        UInt64 BishopMask(int square)
        {
            UInt64 result = 0UL;
            int rank = square / 8, file = square % 8, r, f;
            for (r = rank + 1, f = file + 1; f <= 6 && r <= 6; r++, f++) result |= (1UL << (f + r * 8));
            for (r = rank - 1, f = file + 1; f <= 6 && r >= 1; r--, f++) result |= (1UL << (f + r * 8));
            for (r = rank + 1, f = file - 1; f >= 1 && r <= 6; r++, f--) result |= (1UL << (f + r * 8));
            for (r = rank - 1, f = file - 1; f >= 1 && r >= 1; r--, f--) result |= (1UL << (f + r * 8));
            return result;
        }

        UInt64 CreateRookLegalMoves(int square, UInt64 block)
        {
            UInt64 result = 0UL;
            int rank = square / 8, file = square % 8, r, f;
            for (r = rank + 1; r <= 7; r++)
            {
                result |= (1UL << (file + r * 8));
                if ((block & (1UL << (file + r * 8))) != 0) break;
            }
            for (r = rank - 1; r >= 0; r--)
            {
                result |= (1UL << (file + r * 8));
                if ((block & (1UL << (file + r * 8))) != 0) break;
            }
            for (f = file + 1; f <= 7; f++)
            {
                result |= (1UL << (f + rank * 8));
                if ((block & (1UL << (f + rank * 8))) != 0) break;
            }
            for (f = file - 1; f >= 0; f--)
            {
                result |= (1UL << (f + rank * 8));
                if ((block & (1UL << (f + rank * 8))) != 0) break;
            }
            return result;
        }

        UInt64 CreateBishopLegalMoves(int square, UInt64 block)
        {
            UInt64 result = 0UL;
            int rank = square / 8, file = square % 8, r, f;
            for (r = rank + 1, f = file + 1; r <= 7 && f <= 7; r++, f++)
            {
                result |= (1UL << (f + r * 8));
                if ((block & (1UL << (f + r * 8))) != 0) break;
            }
            for (r = rank - 1, f = file + 1; r >= 0 && f <= 7; r--, f++)
            {
                result |= (1UL << (f + r * 8));
                if ((block & (1UL << (f + r * 8))) != 0) break;
            }
            for (r = rank + 1, f = file - 1; r <= 7 && f >= 0; r++, f--)
            {
                result |= (1UL << (f + r * 8));
                if ((block & (1UL << (f + r * 8))) != 0) break;
            }
            for (r = rank - 1, f = file - 1; r >= 0 && f >= 0; r--, f--)
            {
                result |= (1UL << (f + r * 8));
                if ((block & (1UL << (f + r * 8))) != 0) break;
            }
            return result;
        }
        UInt64 CreateKnightLegalMoves(int square)
        {
            UInt64 result = 0UL;
            UInt64 knight = 1UL << square;
            if ((knight & hFile) == 0UL) result |= knight << 17;
            if ((knight & aFile) == 0UL) result |= knight >> 17;
            if ((knight & aFile) == 0UL) result |= knight << 15;
            if ((knight & hFile) == 0UL) result |= knight >> 15;
            if ((knight & (gFile | hFile)) == 0UL) result |= knight << 10;
            if ((knight & (aFile | bFile)) == 0UL) result |= knight >> 10;
            if ((knight & (aFile | bFile)) == 0UL) result |= knight << 6;
            if ((knight & (gFile | hFile)) == 0UL) result |= knight >> 6;
            return result;
        }
        UInt64 CreateKingLegalMoves(int square)
        {
            UInt64 result = 0UL;
            UInt64 king = 1UL << square;
            result |= king << 8;
            result |= king >> 8;
            if ((king & hFile) == 0UL) result |= king << 9;
            if ((king & aFile) == 0UL) result |= king >> 9;
            if ((king & aFile) == 0UL) result |= king << 7;
            if ((king & hFile) == 0UL) result |= king >> 7;
            if ((king & hFile) == 0UL) result |= king << 1;
            if ((king & aFile) == 0UL) result |= king >> 1;
            return result;
        }
        UInt64 CreatePawnLegalMoves_White(int square)
        {
            UInt64 result = 0UL;
            int rank = square / 8;
            UInt64 pawn = 1UL << square;
            result |= pawn << 8;
            if ((pawn & hFile) == 0UL) result |= pawn << 9;
            if ((pawn & aFile) == 0UL) result |= pawn << 7;
            if (rank == 1) result |= pawn << 16;
            return result;
        }
        UInt64 CreatePawnLegalMoves_Black(int square)
        {
            UInt64 result = 0UL;
            int rank = square / 8;
            UInt64 pawn = 1UL << square;
            result |= pawn >> 8;
            if ((pawn & hFile) == 0UL) result |= pawn >> 9;
            if ((pawn & aFile) == 0UL) result |= pawn >> 7;
            if (rank == 6) result |= pawn >> 16;
            return result;
        }
    }
}
