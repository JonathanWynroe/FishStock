class Rook extends Piece {
    constructor(element, row, col) {
        super(element, row, col);

        this.isFirstMove = true;
    }
    rookMove(destRow, destCol, boardModel) {
        const dRow = Math.abs(destRow - this.currentRow);
        const dCol = Math.abs(destCol - this.currentCol);
        if (!(dRow === 0 || dCol === 0)) return false;
        return this.isPathClear(destRow, destCol, boardModel);
    }
}