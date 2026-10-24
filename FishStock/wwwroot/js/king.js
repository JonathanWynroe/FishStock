class King extends Piece {
    constructor(element, row, col) {
        super(element, row, col);
        this.isFirstMove = true;
    }

    kingMove(destRow, destCol) {
        return Math.abs(destRow - this.currentRow) <= 1 && Math.abs(destCol - this.currentCol) <= 1;
    }

    canCastle(destRow, destCol, boardModel) {
        const homeRow = this.colour === 'white' ? 0 : 7;
        if (!this.isFirstMove || destRow !== homeRow) return false;

        const rookCol = destCol === 6 ? 7 : destCol === 2 ? 0 : -1;
        if (rookCol === -1) return false;

        const rook = boardModel[homeRow][rookCol];
        return rook?.type === 'rook' && rook.colour === this.colour &&
            rook.isFirstMove && this.isPathClear(homeRow, rookCol, boardModel);
    }
}