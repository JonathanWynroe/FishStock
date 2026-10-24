class Pawn extends Piece {
    constructor(element, row, col) {
        super(element, row, col);
        this.isFirstMove = true;
    }

    pawnMove(destRow, destCol, boardModel) {
        const dRow = (destRow - this.currentRow) * (this.colour === 'white' ? 1 : -1);
        const dCol = Math.abs(destCol - this.currentCol);
        const target = boardModel[destRow][destCol];

        if (dCol === 0 && target === null) {
            if (dRow === 1) return true;
            return dRow === 2 && this.isFirstMove && this.isPathClear(destRow, destCol, boardModel);
        }
        return dCol === 1 && dRow === 1 && target !== null;
    }

    enPassent(destRow, destCol, boardModel) {
        const dRow = (destRow - this.currentRow) * (this.colour === 'white' ? 1 : -1);
        const dCol = Math.abs(destCol - this.currentCol);
        if (dRow !== 1 || dCol !== 1 || boardModel[destRow][destCol] !== null) return false;

        const target = boardModel[this.currentRow][destCol];
        return target !== null && target === enPassantPawn;
    }
}