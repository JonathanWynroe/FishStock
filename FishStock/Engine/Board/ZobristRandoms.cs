
using System.Numerics;

namespace FishStock.Engine.Board
{

    public static class ZobristRandoms
    {
        static ZobristRandoms()
        {
            foreach (var piece in RandomPieces) RandomPieces[piece] = Next();
            foreach (var combination in Castling) Castling[combination] = Next();
            Sides = Next();
            foreach (var vulnerableSquare in EnPassant) EnPassant[vulnerableSquare] = Next();
        }

        public static ulong[] RandomPieces = new ulong[768]; // No. Squares, pieces, sides
        public static ulong[] Castling = new ulong[16]; // No. Castling permissions combinations 0000 -> 1111
        public static ulong Sides; // No. Sides
        public static ulong[] EnPassant = new ulong[65]; // No of squares + a key for all empty
        private static ulong state = 125UL; // any fixed constant

        private static ulong Next() // Splitmix64 algorithm (Simple PRNG)
        {
            unchecked
            {
                ulong z = (state += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
        public static ulong PieceKey(bool isWhite, Board.Globals.PieceType type, int square)
            => RandomPieces[((isWhite ? 0 : 1) * 6 + (int)type) * 64 + square];
        public static ulong CastlingKey(byte castlingRights)
            => Castling[castlingRights];
        public static ulong EnPassantKey(ulong enPassantBit)
            => EnPassant[BitOperations.TrailingZeroCount(enPassantBit)];
    }
}
