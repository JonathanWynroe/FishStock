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

        
        public object GetBoardState(OrderedDictionary board)
        {
            return new { ok = true, pieceCount = board?.Count ?? 0 };
        }
        public void IntialiseMoves()
        {
            _rookEntries = BuildRookEntries();
            _bishopEntries = BuildBishopEntries();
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
            int rank = square / 8, file = square % 8, newRank, newFile;
            for (int i = 0; i < 8; i++)
            {

            }
            return result;
        }
        /*
        void BitboardVisual(UInt64 bitboard)
        {
            bool[,] board = new bool[8, 8];
            for (int rank = 0; rank < 8; rank++)
            {
                for (int file = 0; file < 8; file++)
                {
                    int bitIndex = rank * 8 + file;
                    board[rank, file] = (bitboard & (1UL << bitIndex)) != 0;
                }
            }
            for (int rank = 7; rank >= 0; rank--)
            {
                Console.Write($"{rank + 1} ");
                for (int file = 0; file < 8; file++)
                {
                    Console.Write(board[rank, file] ? "X " : ". ");
                }
                Console.WriteLine();
            }
            Console.WriteLine("  a b c d e f g h");
        }
        */
    }
}
