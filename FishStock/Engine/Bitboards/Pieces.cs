using FishStock.Engine.Board;
using FishStock.Engine.Move_Generation;
using System.Numerics;

namespace FishStock.Engine.Bitboards
{
    public class Pieces
    {
        public bool WhiteToMove = true;
        public ushort halfMoveClock = 0;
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
        public byte[] CastlingRights { get; private set; }
        public byte[] PieceList { get; private set; }
        public Pieces(){
            PieceList = new byte[64];
            Array.Fill(PieceList, value: (byte)6); // Fill with Globals.PieceType "empty" values
            CastlingRights = new byte[64];
            Array.Fill(PieceList,value: (byte)15);   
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
        public void CreateEnPassent(UInt64 vulnerablePawnSquare, bool pawnIsWhite)
        {
            //EnPassant field stores the attacked square during an en passant capture
            if (pawnIsWhite) EnPassant = vulnerablePawnSquare >> 8;
            else EnPassant = vulnerablePawnSquare << 8;
        }
        public void SetCastleFlag(bool whiteToMove, bool shortCastle){
            {
                Key &= CastlingRights
            }
        
        public ulong ComputeKey()
        {
            ulong computedKey = 0UL;
            for (int square = 0; square < 64; square++)
            {
                if (PieceList[square] != 6) 
                    computedKey ^= ZobristRandoms.PieceKey((White & (ulong)Math.Pow(2, square)) != 0UL, (Globals.PieceType)PieceList[square], square);
            }
            computedKey ^= ZobristRandoms.CastlingKey(CastlingRights);
            computedKey ^= ZobristRandoms.EnPassantKey(EnPassant);
            computedKey ^= ZobristRandoms.Sides;
            return computedKey;
        }
    }
}
