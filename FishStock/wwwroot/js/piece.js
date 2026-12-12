class Piece {
    constructor(element, row, col) {
        this.element = element;
        this.type = element.dataset.typeofpiece;
        this.colour = element.dataset.color;
        this.originalRow = row;
        this.originalCol = col;
        this.currentRow = row;
        this.currentCol = col;
    }

    setPosition(row, col) {
        this.currentRow = row;
        this.currentCol = col;
    }

    isPathClear(destRow, destCol, boardModel) {
        const changeInRow = destRow - this.currentRow;
        const changeInCol = destCol - this.currentCol;
        const stepR = Math.sign(changeInRow);
        const stepC = Math.sign(changeInCol);

        if (stepR === 0 && stepC === 0) return true;

        let r = this.currentRow + stepR;
        let c = this.currentCol + stepC;

        while (r !== destRow || c !== destCol) {
            if (r < 0 || r > 7 || c < 0 || c > 7) return false;
            if (boardModel[r] && boardModel[r][c]) {
                return false;
            }
            r += stepR;
            c += stepC;
        }
        return true;
    }

    bishopMove(destRow, destCol, boardModel) {
        const dRow = Math.abs(destRow - this.currentRow);
        const dCol = Math.abs(destCol - this.currentCol);
        if (dRow === 0 && dCol === 0) return false; 
        if (dRow !== dCol) return false; 
        return this.isPathClear(destRow, destCol, boardModel);
    }

    knightMove(destRow, destCol) {
        const dRow = Math.abs(destRow - this.currentRow);
        const dCol = Math.abs(destCol - this.currentCol);
        if (dRow === 2 && dCol === 1 || dRow === 1 && dCol === 2) return true;
        return false;
    }

    queenMove(destRow, destCol, boardModel) {
        const dRow = Math.abs(destRow - this.currentRow);
        const dCol = Math.abs(destCol - this.currentCol);
        if (dRow === 0 && dCol === 0) return false;
        return this.isPathClear(destRow, destCol, boardModel);
    }
}