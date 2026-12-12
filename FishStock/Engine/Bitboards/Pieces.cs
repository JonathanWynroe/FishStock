using FishStock.Engine.Board;
using FishStock.Engine.Move_Generation;
using System.Numerics;

namespace FishStock.Engine.Bitboards
{
    public class Pieces
    {
        public bool WhiteToMove = true;
        public ushort halfMoveClock = 0;
        public ushort fullMoves = 1;
        public ulong Key { get; private set; }
        public UInt64 WhiteRooks { get; private set; }
        public UInt64 WhiteKnights { get; private set; }
        public UInt64 WhiteBishops { get; private set; }
        public UInt64 WhiteQueens { get; private set; }
        public UInt64 WhitePawns { get; private set; }
        public UInt64 WhiteKing { get; private set; }
        public UInt64 BlackRooks { get; private set; }
        public UInt64 BlackKnights { get; private set; }
        public UInt64 BlackBishops { get; private set; }
        public UInt64 BlackQueens { get; private set; }
        public UInt64 BlackPawns { get; private set; }
        public UInt64 BlackKing { get; private set; }
        public UInt64 EnPassant { get; private set; }
        public UInt64 White { get; private set; }
        public UInt64 Black { get; private set; }
        public UInt64 All { get; private set; }
        public byte CastlingRights = 15; // bit 0 = white short, bit 1 = white long, bit 2 = black short, bit 3 = black long.
        public byte[] PieceList { get; private set; }
        public Pieces(){
            PieceList = new byte[64];
            Array.Fill(PieceList, value: (byte)6); // Fill with Globals.PieceType "empty" values
        }
        public void PutPiece(bool isWhite, Globals.PieceType type, ulong bit)
        {
            switch (isWhite, type)
            {
                case (true, Globals.PieceType.Pawn):  WhitePawns |= bit; break;
                case (true, Globals.PieceType.Knight): WhiteKnights |= bit; break;
                case (true, Globals.PieceType.Bishop): WhiteBishops |= bit; break;
                case (true, Globals.PieceType.Rook):WhiteRooks |= bit; break;
                case (true, Globals.PieceType.Queen): WhiteQueens |= bit; break;
                case (true, Globals.PieceType.King): WhiteKing |= bit; break;
                case (false, Globals.PieceType.Pawn): BlackPawns |= bit; break;
                case (false, Globals.PieceType.Knight): BlackKnights |= bit; break;
                case (false, Globals.PieceType.Bishop): BlackBishops |= bit; break;
                case (false, Globals.PieceType.Rook):BlackRooks |= bit; break;
                case (false, Globals.PieceType.Queen):BlackQueens |= bit; break;
                case (false, Globals.PieceType.King): BlackKing |= bit; break;
                default: throw new ArgumentException($"Unknown piece {isWhite} {type}");
            }
            if (isWhite) White |= bit;
            else Black |= bit;
            All |= bit;
            PieceList[BitOperations.TrailingZeroCount(bit)] = (byte)type;
            Key ^= ZobristRandoms.PieceKey(isWhite, type, BitOperations.TrailingZeroCount(bit));
        }
        public void RemovePiece(bool isWhite, Globals.PieceType type, ulong bit)
        {
            switch (isWhite, type)
            {
                case (true, Globals.PieceType.Pawn): WhitePawns &= ~bit; White &= ~bit; break;
                case (true, Globals.PieceType.Rook): WhiteRooks &= ~bit; White &= ~bit; break;
                case (true, Globals.PieceType.Knight): WhiteKnights &= ~bit; White &= ~bit; break;
                case (true, Globals.PieceType.Bishop): WhiteBishops &= ~bit; White &= ~bit; break;
                case (true, Globals.PieceType.Queen): WhiteQueens &= ~bit; White &= ~bit; break;
                case (true, Globals.PieceType.King): WhiteKing &= ~bit; White &= ~bit; break;
                case (false, Globals.PieceType.Pawn): BlackPawns &= ~bit; Black &= ~bit; break;
                case (false, Globals.PieceType.Rook): BlackRooks &= ~bit; Black &= ~bit; break;
                case (false, Globals.PieceType.Knight): BlackKnights &= ~bit; Black &= ~bit; break;
                case (false, Globals.PieceType.Bishop): BlackBishops &= ~bit; Black &= ~bit; break;
                case (false, Globals.PieceType.Queen): BlackQueens &= ~bit; Black &= ~bit; break;
                case (false, Globals.PieceType.King): BlackKing &= ~bit; Black &= ~bit; break;
                default: throw new ArgumentException($"Unknown piece {isWhite} {type}");
            }
            PieceList[BitOperations.TrailingZeroCount(bit)] = 6;
            All &= ~bit;
            Key ^= ZobristRandoms.PieceKey(isWhite, type, BitOperations.TrailingZeroCount(bit));
        }
        public UInt64[] Pinned(bool whiteToMove, int kingSquare)
        {
            UInt64[] pinnedPieces = new UInt64[64];
            UInt64 potentialPinners = 0UL;
            //Find potential pinners utilising reverse lookups
            if (whiteToMove)
            {
                potentialPinners = (InitialiseMoves.Rook(kingSquare, 0UL) & (BlackRooks | BlackQueens)) |
                                    InitialiseMoves.Bishop(kingSquare, 0UL) & (BlackBishops | BlackQueens);
            }
            else
            {
                potentialPinners = (InitialiseMoves.Rook(kingSquare, 0UL) & (WhiteRooks | WhiteQueens)) |
                                    InitialiseMoves.Bishop(kingSquare, 0UL) & (WhiteBishops | WhiteQueens);
            }
            //Cycle through all pinners and pop the bit of the previous pinner until none left
            while (potentialPinners != 0UL)
            {
                int pinnerSquare = BitOperations.TrailingZeroCount(potentialPinners);
                UInt64 potentialPinnedPiece = InitialiseMoves.Between(kingSquare, pinnerSquare) & All;
                //if there's only 1 piece and the piece is of opposing colour, add it to the pinned pieces list
                if (BitOperations.PopCount(potentialPinnedPiece) == 1 && (potentialPinnedPiece & (whiteToMove ? White : Black)) != 0UL)
                {
                    pinnedPieces[pinnerSquare] = potentialPinnedPiece;
                }
                potentialPinners &= potentialPinners - 1;
            }
            return pinnedPieces;
        }
        public void CreateEnPassant(UInt64 vulnerablePawnSquare, bool pawnIsWhite)
        {
            //EnPassant field stores the attacked square during an en passant capture
            if (pawnIsWhite) EnPassant = vulnerablePawnSquare >> 8;
            else EnPassant = vulnerablePawnSquare << 8;
        }
        public void FENLoader(string FEN)
        {
            ResetBoardState();
            int file = 0;
            int rank = 7;
            int square = (rank * 8) + file;
            var parts = FEN.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) throw new InvalidDataException("Empty FEN string");
            foreach (char c in parts[0])
            {
                if (c == '/')
                {
                    if (file != 8) throw new InvalidDataException("Wrong amount of squares");
                    rank--;
                    if (rank < 0) throw new InvalidDataException("Too many ranks");
                    file = 0;
                }
                else if (char.IsDigit(c))
                {
                    file += int.Parse(c.ToString());
                }
                else if (char.ToUpper(c) == c)
                {
                    switch (c)
                    {
                        case 'P': WhitePawns |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Pawn; file++; break;
                        case 'N': WhiteKnights |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Knight; file++; break;
                        case 'B': WhiteBishops |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Bishop; file++; break;
                        case 'R': WhiteRooks |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Rook; file++; break;
                        case 'Q': WhiteQueens |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Queen; file++; break;
                        case 'K': WhiteKing |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.King; file++; break;
                        default: throw new InvalidDataException($"Unrecognised FEN character '{c}'");
                    }
                    White |= 1UL << square;
                    All |= 1UL << square;
                }
                else
                {
                    switch (c)
                    {
                        case 'p': BlackPawns |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Pawn; file++; break;
                        case 'n': BlackKnights |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Knight; file++; break;
                        case 'b': BlackBishops |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Bishop; file++; break;
                        case 'r': BlackRooks |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Rook; file++; break;
                        case 'q': BlackQueens |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.Queen; file++; break;
                        case 'k': BlackKing |= 1UL << square; PieceList[square] = (byte)Globals.PieceType.King; file++; break;
                        default: throw new InvalidDataException($"Unrecognised FEN character '{c}'");
                    }
                    Black |= 1UL << square;
                    All |= 1UL << square;
                }
                square = (rank * 8) + file;
            }
            if (file != 8 ) throw new InvalidDataException("Wrong amount of squares");
            if (rank != 0) throw new InvalidDataException("Too little ranks");
            if (BitOperations.PopCount(WhiteKing) != 1 || BitOperations.PopCount(BlackKing) != 1)
            {
                throw new InvalidDataException("Incorrect number of kings");
            }

            if (((parts.Length >= 2) && parts[1] == "w") || parts.Length < 2) WhiteToMove = true;
            else if (parts.Length >= 2 && parts[1] == "b") WhiteToMove = false;
            else throw new InvalidDataException("No side specified");

            if (parts.Length >= 3)
            {
                if (parts[2].Contains('K')) CastlingRights |= 1;   // white short
                if (parts[2].Contains('Q')) CastlingRights |= 2;   // white long
                if (parts[2].Contains('k')) CastlingRights |= 4;   // black short
                if (parts[2].Contains('q')) CastlingRights |= 8;   // black long
            }
            // En passant square: the "ep" query parameter wins, otherwise the 4th FEN field

            if (parts.Length >= 4 && parts[3] != "-")
            {
                if (parts[3].Length != 2 || parts[3][0] < 'a' || parts[3][0] > 'h' || parts[3][1] != (WhiteToMove ? '6' : '3'))
                    throw new InvalidDataException("Enpassant square is non-valid");
                EnPassant = 1UL << ((byte)(((parts[3][1]) - '1') * 8) + (parts[3][0] - 'a'));
            }
            if (parts.Length >= 5 && parts[4] != "-") halfMoveClock = ushort.Parse(parts[4]);
            if (parts.Length >= 6 && parts[4] != "-") fullMoves = ushort.Parse(parts[5]);
            Key = ComputeKey();
        }
        public void ResetBoardState()
        {
            All = 0UL;
            halfMoveClock = 0;
            fullMoves = 1;
            White = 0UL;
            WhiteBishops = 0UL;
            WhiteKing = 0UL;
            WhiteKnights = 0UL;
            WhitePawns = 0UL;
            WhiteQueens = 0UL;
            WhiteRooks = 0UL;
            Black = 0UL;
            BlackBishops = 0UL;
            BlackKing = 0UL;
            BlackKnights = 0UL;
            BlackPawns = 0UL;
            BlackQueens = 0UL;
            BlackRooks = 0UL;
            CastlingRights = 0;
            EnPassant = 0UL;
            Key = 0UL;
            Array.Fill(PieceList, value: (byte)6);
        }
        
        public ulong ComputeKey()
        {
            ulong computedKey = 0UL;
            for (int square = 0; square < 64; square++)
            {
                if (PieceList[square] != 6) 
                    computedKey ^= ZobristRandoms.PieceKey((White & 1UL << square) != 0UL, (Globals.PieceType)PieceList[square], square);
            }
            computedKey ^= ZobristRandoms.CastlingKey(CastlingRights);
            computedKey ^= ZobristRandoms.EnPassantKey(EnPassant);
            if(!WhiteToMove) computedKey ^= ZobristRandoms.BlackToMove;
            return computedKey;
        }
    }
}
