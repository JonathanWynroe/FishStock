class Pawn extends Piece{
    constructor(element, row, col) {
        super(element, row, col);

        this.isFirstMove = true;
        this.enPassentCurrent = false;
        this.doubleStep = false;
    }

    resetPawnAttributes() {
        this.isFirstMove = false;
        this.enPassentCurrent = false;
        this.doubleStep = false;
    }

    pawnMove(destRow, destCol, boardModel) {
        let dRow;
        let dCol = Math.abs(destCol - this.currentCol);

        if (this.colour === 'black') {
            dRow = -(destRow - this.currentRow);
        }
        if (this.colour === 'white') {
            dRow = destRow - this.currentRow;
        }
        if (this.isFirstMove && dCol === 0 && (dRow === 2 || dRow === 1)) {
            this.isFirstMove = false;
            if (dRow === 2) {
                this.enPassentCurrent = true;
                this.doubleStep = true;
            }
            return true;
        }
        else if (!this.isFirstMove && dCol === 0 && dRow === 1 && boardModel[destRow][destCol] === null) {
            this.resetPawnAttributes();
            return true;
        }
        else if (dCol === 1 && dRow === 1 && boardModel[destRow][destCol] !== null) {
            this.resetPawnAttributes();
            return true;
        }
        else return false;
        return this.isPathClear(destRow, destCol, boardModel);
    }

    enPassent(destRow, destCol, boardModel) {
        const targetInstance = boardModel[destRow - 1][destCol];
        if (targetInstance?.type === "pawn" && targetInstance?.enPassentCurrent === true) {
            capturePiece(targetInstance, destRow - 1, destCol);
            return true; 
        }
        return false;
    }
}