class King extends Piece {
    constructor(element, row, col) {
        super(element, row, col);

        this.isFirstMove = true;
        this.inCheck = false;
        this.shortCastled = false;
        this.longCastled = false;
    }

    kingMove(destRow, destCol) {
        const dRow = Math.abs(destRow - this.currentRow);
        const dCol = Math.abs(destCol - this.currentCol);
        if (dRow > 1 || dCol > 1) return false;
        return true;
    }

    castleShort(destRow, destCol, boardModel, rookInstance) {
        if (this.shortCastled || this.longCastled) return false;
        if (!rookInstance || !rookInstance.isFirstMove) return false;
        if (!this.isFirstMove) return false;
        if (this.colour === 'black') {
            if (!(destCol === 6 && destRow === 7)) return false;
        }
        if (this.colour === 'white') {
            if (!(destCol === 6 && destRow === 0)) return false;
        }
        if (this.isPathClear(destRow, destCol, boardModel)) {
            this.shortCastled = true;
            this.isFirstMove = false;
            return true;
        }
    }
    castleLong(destRow, destCol, boardModel, rookInstance) {
        if (this.shortCastled || this.longCastled) return false;
        if (!rookInstance || !rookInstance.isFirstMove) return false;
        if (!this.isFirstMove) return false;
        if (this.colour === 'black') {
            if (!(destCol === 2 && destRow === 7)) return false;
        }
        if (this.colour === 'white') {
            if (!(destCol === 2 && destRow === 0)) return false;
        }
        if (this.isPathClear(destRow, destCol, boardModel)) {
            this.longCastled = true;
            this.isFirstMove = false;
            return true;
        }
    }
}